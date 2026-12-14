namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Delivers one alert to a server's devices: checks the devices and the limits, sends through the push sender, stores one
    /// push record per device, and marks devices whose token is gone. The title and body are passed to the sender and dropped:
    /// they are never stored, logged, or put on a span. Limits are counted in memory and seeded from the pushes table at start.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NotificationService
    {
        #region Private-Members

        private const string _Header = "[Notifications] ";
        private static readonly Regex _IdPattern = new Regex("^[A-Za-z0-9_\\-]{1,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly DatabaseDriverBase _Database;
        private readonly DeviceService _Devices;
        private readonly IPushSender _Sender;
        private readonly Func<RelaySettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly SlidingWindowCounter _ServerPushes = new SlidingWindowCounter(TimeSpan.FromHours(1));
        private readonly SlidingWindowCounter _DevicePushes = new SlidingWindowCounter(TimeSpan.FromHours(1));

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="devices">Device service, which reads push tokens.</param>
        /// <param name="sender">Push sender.</param>
        /// <param name="settings">Live settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public NotificationService(DatabaseDriverBase database, DeviceService devices, IPushSender sender, Func<RelaySettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Devices = devices ?? throw new ArgumentNullException(nameof(devices));
            _Sender = sender ?? throw new ArgumentNullException(nameof(sender));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Count the pushes of the last hour that reached Expo, so that the limits survive a restart.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pushes counted.</returns>
        public async Task<int> SeedLimitsAsync(CancellationToken token = default)
        {
            _ServerPushes.Clear();
            _DevicePushes.Clear();
            List<PushRecord> recent = await _Database.Pushes.ReadSinceAsync(DateTime.UtcNow.AddHours(-1), token).ConfigureAwait(false);
            int counted = 0;
            foreach (PushRecord push in recent.Where(p => p.ProviderStatus != null))
            {
                _ServerPushes.Add(push.ServerId, push.CreatedUtc);
                _DevicePushes.Add(push.DeviceId, push.CreatedUtc);
                counted++;
            }

            return counted;
        }

        /// <summary>
        /// Send one alert to some of a server's devices.
        /// </summary>
        /// <param name="server">Calling server.</param>
        /// <param name="request">Alert.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One result per distinct device, in the order sent.</returns>
        /// <exception cref="RequestValidationException">Thrown when the request is not valid.</exception>
        /// <exception cref="RelayRequestException">Thrown with 429 past Limits.PushesPerServerPerHour.</exception>
        public async Task<NotificationResponse> SendAsync(RegisteredServer server, NotificationRequest request, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(request);
            RelaySettings settings = _Settings();
            List<string> deviceIds = Validate(request, settings.Limits.MaxBatch);
            DateTime now = DateTime.UtcNow;

            Dictionary<string, NotificationResult> results = new Dictionary<string, NotificationResult>(StringComparer.Ordinal);
            List<PushRecord> records = new List<PushRecord>();
            List<RelayDevice> candidates = new List<RelayDevice>();
            Dictionary<string, string> tokens = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string deviceId in deviceIds)
            {
                RelayDevice? device = await _Database.Devices.ReadForServerAsync(server.Id, deviceId, token).ConfigureAwait(false);
                if (device == null)
                {
                    results[deviceId] = new NotificationResult { DeviceId = deviceId, Outcome = NotificationOutcomeEnum.NotFound, Reason = "No such device for this server." };
                    continue;
                }

                string? pushToken = device.Active ? _Devices.ReadToken(device) : null;
                if (!device.Active || pushToken == null)
                {
                    string reason = device.Active ? "TokenUnreadable" : "DeviceNotRegistered";
                    PushRecord gone = Record(server, device, PushOutcomeEnum.Gone, null, reason, now);
                    records.Add(gone);
                    results[deviceId] = new NotificationResult { DeviceId = deviceId, Outcome = NotificationOutcomeEnum.Gone, Reason = reason, PushId = gone.Id };
                    continue;
                }

                candidates.Add(device);
                tokens[device.Id] = pushToken;
            }

            if (candidates.Count > 0)
            {
                int retryAfter;
                if (!_ServerPushes.TryAdd(server.Id, candidates.Count, settings.Limits.PushesPerServerPerHour, now, out retryAfter))
                {
                    RelayMetrics.RecordRateLimited("server");
                    throw RelayRequestException.TooMany("This server sent more than " + settings.Limits.PushesPerServerPerHour + " pushes in the last hour.", retryAfter);
                }
            }

            List<RelayDevice> sendable = new List<RelayDevice>();
            foreach (RelayDevice device in candidates)
            {
                int retryAfter;
                if (_DevicePushes.TryAdd(device.Id, 1, settings.Limits.PushesPerDevicePerHour, now, out retryAfter))
                {
                    sendable.Add(device);
                    continue;
                }

                _ServerPushes.Release(server.Id, 1);
                RelayMetrics.RecordRateLimited("device");
                PushRecord limited = Record(server, device, PushOutcomeEnum.RateLimited, null, "DeviceLimit", now);
                records.Add(limited);
                results[device.Id] = new NotificationResult { DeviceId = device.Id, Outcome = NotificationOutcomeEnum.RateLimited, Reason = "DeviceLimit", PushId = limited.Id };
            }

            if (sendable.Count > 0)
            {
                List<PushMessage> messages = sendable.Select(d => Message(tokens[d.Id], request)).ToList();
                PushSendResult sent = await _Sender.SendAsync(messages, server.Id, token).ConfigureAwait(false);
                for (int i = 0; i < sendable.Count; i++)
                {
                    RelayDevice device = sendable[i];
                    PushTicket? ticket = sent.Success && i < sent.Tickets.Count ? sent.Tickets[i] : null;
                    PushRecord record = Outcome(server, device, sent, ticket, now);
                    records.Add(record);
                    results[device.Id] = new NotificationResult { DeviceId = device.Id, Outcome = ToNotificationOutcome(record.Outcome), Reason = record.Outcome == PushOutcomeEnum.Accepted ? null : record.ProviderReason, PushId = record.Id };
                    await UpdateDeviceAsync(device, record, now, token).ConfigureAwait(false);
                }
            }

            await _Database.Pushes.CreateManyAsync(records, token).ConfigureAwait(false);

            NotificationResponse response = new NotificationResponse();
            foreach (string deviceId in deviceIds)
            {
                NotificationResult result = results[deviceId];
                response.Results.Add(result);
                RelayMetrics.RecordPush(PlatformOf(records, result.PushId), result.Outcome.ToString());
            }

            response.AcceptedCount = response.Results.Count(r => r.Outcome == NotificationOutcomeEnum.Accepted);
            return response;
        }

        /// <summary>
        /// Forget limit counters with nothing in the last hour.
        /// </summary>
        public void Sweep()
        {
            DateTime now = DateTime.UtcNow;
            _ServerPushes.Sweep(now);
            _DevicePushes.Sweep(now);
        }

        #endregion

        #region Private-Methods

        private static List<string> Validate(NotificationRequest request, int maxBatch)
        {
            List<string> errors = new List<string>();
            List<string> deviceIds = new List<string>();
            foreach (string? id in request.DeviceIds)
            {
                string trimmed = (id ?? String.Empty).Trim();
                if (trimmed.Length < 1 || trimmed.Length > 64)
                {
                    errors.Add("Every entry in DeviceIds must be a device identifier.");
                    break;
                }

                if (!deviceIds.Contains(trimmed, StringComparer.Ordinal)) deviceIds.Add(trimmed);
            }

            if (deviceIds.Count < 1) errors.Add("DeviceIds must name at least one device.");
            if (deviceIds.Count > maxBatch) errors.Add("DeviceIds may name at most " + maxBatch + " devices.");
            if (String.IsNullOrWhiteSpace(request.Title) || request.Title.Length > Constants.MaxTitleLength) errors.Add("Title must be 1 to " + Constants.MaxTitleLength + " characters.");
            if (request.Body != null && request.Body.Length > Constants.MaxBodyLength) errors.Add("Body must be at most " + Constants.MaxBodyLength + " characters.");
            if (request.TimeToLiveSeconds < 0 || request.TimeToLiveSeconds > Constants.MaxTimeToLiveSeconds) errors.Add("TimeToLiveSeconds must be 0 to " + Constants.MaxTimeToLiveSeconds + ".");
            if (request.Data.EventId != null && !_IdPattern.IsMatch(request.Data.EventId)) errors.Add("Data.EventId must be an identifier of letters, digits, and underscores, at most 64 characters.");
            if (request.Data.CameraId != null && !_IdPattern.IsMatch(request.Data.CameraId)) errors.Add("Data.CameraId must be an identifier of letters, digits, and underscores, at most 64 characters.");
            if (!Enum.IsDefined(request.Data.EventType)) errors.Add("Data.EventType is not valid.");
            if (errors.Count > 0) throw new RequestValidationException(errors);
            return deviceIds;
        }

        private static PushMessage Message(string pushToken, NotificationRequest request)
        {
            PushMessage message = new PushMessage
            {
                To = pushToken,
                Title = request.Title,
                Body = request.Body,
                TimeToLiveSeconds = request.TimeToLiveSeconds
            };

            message.Data["EventId"] = request.Data.EventId;
            message.Data["CameraId"] = request.Data.CameraId;
            message.Data["EventType"] = request.Data.EventType.ToString();
            return message;
        }

        private PushRecord Outcome(RegisteredServer server, RelayDevice device, PushSendResult sent, PushTicket? ticket, DateTime now)
        {
            string status = sent.StatusCode == 0 ? "unreachable" : sent.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (sent.RateLimited) return Record(server, device, PushOutcomeEnum.RateLimited, status, "MessageRateExceeded", now, sent.DurationMs);
            if (ticket == null) return Record(server, device, PushOutcomeEnum.Failed, status, sent.Error ?? "NoTicket", now, sent.DurationMs);
            if (ticket.IsOk)
            {
                PushRecord accepted = Record(server, device, PushOutcomeEnum.Accepted, "ok", null, now, sent.DurationMs);
                accepted.TicketId = ticket.Id;
                return accepted;
            }

            string reason = ticket.Error ?? Clip(ticket.Message) ?? "Error";
            if (ticket.Error == "DeviceNotRegistered") return Record(server, device, PushOutcomeEnum.Gone, "error", reason, now, sent.DurationMs);
            if (ticket.Error == "MessageRateExceeded") return Record(server, device, PushOutcomeEnum.RateLimited, "error", reason, now, sent.DurationMs);
            return Record(server, device, PushOutcomeEnum.Failed, "error", reason, now, sent.DurationMs);
        }

        private async Task UpdateDeviceAsync(RelayDevice device, PushRecord record, DateTime now, CancellationToken token)
        {
            switch (record.Outcome)
            {
                case PushOutcomeEnum.Accepted:
                    device.LastPushUtc = now;
                    await _Database.Devices.UpdateAsync(device, token).ConfigureAwait(false);
                    break;
                case PushOutcomeEnum.Gone:
                    await _Database.Devices.SetInactiveAsync(device.Id, "DeviceNotRegistered", now, token).ConfigureAwait(false);
                    _Logging.Info(_Header + "device " + device.Id + " of server " + device.ServerId + " is gone");
                    break;
                default:
                    device.LastFailureUtc = now;
                    device.LastFailure = record.ProviderReason;
                    await _Database.Devices.UpdateAsync(device, token).ConfigureAwait(false);
                    break;
            }
        }

        private static PushRecord Record(RegisteredServer server, RelayDevice device, PushOutcomeEnum outcome, string? status, string? reason, DateTime now, double durationMs = 0)
        {
            return new PushRecord
            {
                ServerId = server.Id,
                DeviceId = device.Id,
                Platform = device.Platform,
                Outcome = outcome,
                ProviderStatus = status,
                ProviderReason = Clip(reason),
                DurationMs = durationMs,
                CreatedUtc = now,
                LastUpdateUtc = now
            };
        }

        private static NotificationOutcomeEnum ToNotificationOutcome(PushOutcomeEnum outcome)
        {
            switch (outcome)
            {
                case PushOutcomeEnum.Accepted:
                case PushOutcomeEnum.Delivered:
                    return NotificationOutcomeEnum.Accepted;
                case PushOutcomeEnum.Gone:
                    return NotificationOutcomeEnum.Gone;
                case PushOutcomeEnum.RateLimited:
                    return NotificationOutcomeEnum.RateLimited;
                default:
                    return NotificationOutcomeEnum.Failed;
            }
        }

        private static string PlatformOf(List<PushRecord> records, string? pushId)
        {
            PushRecord? record = pushId == null ? null : records.FirstOrDefault(r => r.Id == pushId);
            return record == null ? "Unknown" : record.Platform.ToString();
        }

        private static string? Clip(string? value)
        {
            return value != null && value.Length > 256 ? value.Substring(0, 256) : value;
        }

        #endregion
    }
}
