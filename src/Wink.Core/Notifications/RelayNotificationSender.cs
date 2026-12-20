namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Settings;
    using RelayClient = Wink.Relay.Sdk.RelayClient;
    using RelayData = Wink.Relay.Sdk.NotificationData;
    using RelayEventType = Wink.Relay.Sdk.NotificationEventTypeEnum;
    using RelayException = Wink.Relay.Sdk.RelayException;
    using RelayOutcome = Wink.Relay.Sdk.NotificationOutcomeEnum;
    using RelayRequest = Wink.Relay.Sdk.NotificationRequest;
    using RelayResponse = Wink.Relay.Sdk.NotificationResponse;
    using RelayResult = Wink.Relay.Sdk.NotificationResult;

    /// <summary>
    /// Sends alerts to the Wink app through the Wink notification relay. The service asks for one phone at a time and
    /// asks for every phone of an alert at once, so calls for the same alert that arrive within
    /// <see cref="BatchWindowMs"/> are gathered: the phones are grouped by language, each group gets its title and body
    /// from <see cref="AlertText"/>, and each relay request carries up to <see cref="MaxBatch"/> phones. A phone the relay
    /// does not know yet is registered first. The alert text is never logged.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class RelayNotificationSender : INotificationSender
    {
        #region Public-Members

        /// <summary>
        /// Most characters in a title the relay accepts.
        /// </summary>
        public const int MaxTitleLength = 64;

        /// <summary>
        /// Most characters in a body the relay accepts.
        /// </summary>
        public const int MaxBodyLength = 178;

        /// <inheritdoc />
        public NotificationSenderTypeEnum Sender
        {
            get
            {
                return NotificationSenderTypeEnum.Relay;
            }
        }

        /// <summary>
        /// Phones in one relay request. Default 50, the most the relay accepts; minimum 1, maximum 50.
        /// </summary>
        public int MaxBatch
        {
            get
            {
                return _MaxBatch;
            }
            set
            {
                _MaxBatch = Math.Clamp(value, 1, 50);
            }
        }

        /// <summary>
        /// Milliseconds to wait for the other phones of an alert before sending. Default 20, minimum 0, maximum 1000.
        /// </summary>
        public int BatchWindowMs
        {
            get
            {
                return _BatchWindowMs;
            }
            set
            {
                _BatchWindowMs = Math.Clamp(value, 0, 1000);
            }
        }

        /// <summary>
        /// Seconds Expo keeps trying to deliver an alert to a phone that is off. Default 600, minimum 0, maximum 3600.
        /// </summary>
        public int TimeToLiveSeconds
        {
            get
            {
                return _TimeToLiveSeconds;
            }
            set
            {
                _TimeToLiveSeconds = Math.Clamp(value, 0, 3600);
            }
        }

        #endregion

        #region Private-Members

        private const string _Header = "[Relay] ";
        private static readonly Regex _IdPattern = new Regex("^[A-Za-z0-9_\\-]{1,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly RelayConnector _Connector;
        private readonly DatabaseDriverBase _Database;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly object _Lock = new object();
        private readonly Dictionary<NotificationMessage, List<RelayPendingSend>> _Pending = new Dictionary<NotificationMessage, List<RelayPendingSend>>(ReferenceEqualityComparer.Instance);
        private int _MaxBatch = 50;
        private int _BatchWindowMs = 20;
        private int _TimeToLiveSeconds = 600;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="connector">The link to the relay.</param>
        /// <param name="database">Database, for phones the relay does not know.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public RelayNotificationSender(RelayConnector connector, DatabaseDriverBase database, Func<WinkSettings> settings, LoggingModule logging)
        {
            _Connector = connector ?? throw new ArgumentNullException(nameof(connector));
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (target.Device == null || String.IsNullOrEmpty(target.PushToken))
                return NotificationSendResult.Failed(NotificationReasonEnum.TokenUnreadable, "The phone's push token cannot be read. Open the Wink app on the phone to register it again.", null, false);
            if (!_Connector.Ready)
                return new NotificationSendResult { Outcome = NotificationOutcomeEnum.Skipped, Reason = NotificationReasonEnum.RelayNotRegistered, Error = "This server is not registered with the relay. Register it in Settings, Alerts." };

            RelayPendingSend item = new RelayPendingSend(target);
            bool first = false;
            lock (_Lock)
            {
                List<RelayPendingSend>? batch;
                if (!_Pending.TryGetValue(message, out batch))
                {
                    batch = new List<RelayPendingSend>();
                    _Pending[message] = batch;
                    first = true;
                }

                batch.Add(item);
            }

            if (first) _ = Task.Run(() => FlushAsync(message));
            return await item.Completion.Task.WaitAsync(token).ConfigureAwait(false);
        }

        /// <summary>
        /// Shorten text to a length without cutting a character in two.
        /// </summary>
        /// <param name="value">Text.</param>
        /// <param name="max">Most characters.</param>
        /// <returns>Text of at most max characters.</returns>
        public static string Limit(string value, int max)
        {
            if (String.IsNullOrEmpty(value) || value.Length <= max) return value ?? String.Empty;
            int length = max;
            if (Char.IsHighSurrogate(value[length - 1])) length--;
            return value.Substring(0, length).TrimEnd();
        }

        #endregion

        #region Private-Methods

        private async Task FlushAsync(NotificationMessage message)
        {
            List<RelayPendingSend>? items = null;
            try
            {
                if (_BatchWindowMs > 0) await Task.Delay(_BatchWindowMs).ConfigureAwait(false);
                lock (_Lock)
                {
                    _Pending.Remove(message, out items);
                }

                if (items == null || items.Count < 1) return;
                using (CancellationTokenSource timeout = new CancellationTokenSource(_Settings().Notifications.SendTimeoutMs))
                {
                    try
                    {
                        await SendBatchAsync(message, items, timeout.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        Complete(items, NotificationSendResult.Failed(NotificationReasonEnum.Timeout, "The relay did not answer in time.", null, true));
                    }
                }
            }
            catch (Exception ex)
            {
                _Logging.Warn(_Header + "could not send a batch of alerts: " + ex.Message);
                if (items != null) Complete(items, NotificationSendResult.Failed(NotificationReasonEnum.Unexpected, "Could not send through the relay: " + ex.Message, null, false));
            }
            finally
            {
                if (items != null) Complete(items, NotificationSendResult.Failed(NotificationReasonEnum.NotSent, "Not sent.", null, true));
            }
        }

        private async Task SendBatchAsync(NotificationMessage message, List<RelayPendingSend> items, CancellationToken token)
        {
            List<RelayPendingSend> ready = new List<RelayPendingSend>();
            foreach (RelayPendingSend item in items)
            {
                if (!String.IsNullOrEmpty(item.Target.Device!.RelayDeviceId))
                {
                    ready.Add(item);
                    continue;
                }

                // A phone registered while the relay was off, or before this server registered, joins the relay now.
                try
                {
                    await _Connector.RegisterDeviceAsync(item.Target.Device, item.Target.PushToken!, token).ConfigureAwait(false);
                    ready.Add(item);
                }
                catch (RelayException ex)
                {
                    item.Complete(FromException(ex, "The relay could not register this phone", NotificationReasonEnum.RelayRegistrationFailed));
                }
                catch (InvalidOperationException ex)
                {
                    item.Complete(NotificationSendResult.Failed(NotificationReasonEnum.RelayNotRegistered, ex.Message, null, false));
                }
            }

            List<Task> sends = new List<Task>();
            foreach (IGrouping<string, RelayPendingSend> group in ready.GroupBy(i => AlertText.Resolve(i.Target.Locale), StringComparer.Ordinal))
            {
                string title = Limit(AlertText.Title(group.Key, message.EventType, message.CameraName, message.IncludeCameraNames), MaxTitleLength);
                string body = Limit(AlertText.AppBody(group.Key, message.EventType, message.CameraName, message.IncludeCameraNames), MaxBodyLength);
                List<RelayPendingSend> members = group.ToList();
                for (int i = 0; i < members.Count; i += _MaxBatch)
                {
                    sends.Add(SendChunkAsync(message, title, body, members.Skip(i).Take(_MaxBatch).ToList(), token));
                }
            }

            await Task.WhenAll(sends).ConfigureAwait(false);
        }

        private async Task SendChunkAsync(NotificationMessage message, string title, string body, List<RelayPendingSend> chunk, CancellationToken token)
        {
            Dictionary<string, List<RelayPendingSend>> byDevice = new Dictionary<string, List<RelayPendingSend>>(StringComparer.Ordinal);
            foreach (RelayPendingSend item in chunk)
            {
                string id = item.Target.Device!.RelayDeviceId!;
                List<RelayPendingSend>? same;
                if (!byDevice.TryGetValue(id, out same))
                {
                    same = new List<RelayPendingSend>();
                    byDevice[id] = same;
                }

                same.Add(item);
            }

            RelayRequest request = new RelayRequest
            {
                DeviceIds = byDevice.Keys.ToList(),
                Title = title,
                Body = body,
                TimeToLiveSeconds = _TimeToLiveSeconds,
                Data = new RelayData
                {
                    EventId = Identifier(message.EventId),
                    CameraId = Identifier(message.CameraId),
                    EventType = Map(message.EventType)
                }
            };

            RelayResponse response;
            try
            {
                using (RelayClient client = _Connector.CreateClient())
                {
                    response = await _Connector.CallAsync(() => client.SendAsync(request, token)).ConfigureAwait(false);
                }
            }
            catch (RelayException ex)
            {
                Complete(chunk, FromException(ex, "The alert did not go through the relay", NotificationReasonEnum.RelayRefused));
                return;
            }

            foreach (RelayResult result in response.Results)
            {
                List<RelayPendingSend>? targets;
                if (String.IsNullOrEmpty(result.DeviceId) || !byDevice.TryGetValue(result.DeviceId, out targets)) continue;
                NotificationSendResult mapped = Map(result);
                foreach (RelayPendingSend item in targets) item.Complete(mapped);

                if (result.Outcome == RelayOutcome.NotFound)
                {
                    // The relay does not know the phone any more. It is registered again when the app opens.
                    foreach (RelayPendingSend item in targets)
                    {
                        item.Target.Device!.RelayDeviceId = null;
                        await _Database.NotificationDevices.SetRelayDeviceIdAsync(item.Target.Id, null, token).ConfigureAwait(false);
                    }
                }
            }

            Complete(chunk, NotificationSendResult.Failed(NotificationReasonEnum.RelayNoAnswer, "The relay did not answer for this phone.", 200, false));
        }

        private static NotificationSendResult Map(RelayResult result)
        {
            string reason = String.IsNullOrWhiteSpace(result.Reason) ? String.Empty : " (" + result.Reason.Trim() + ")";
            switch (result.Outcome)
            {
                case RelayOutcome.Accepted:
                    return NotificationSendResult.Delivered(200);
                case RelayOutcome.Gone:
                    return new NotificationSendResult { Outcome = NotificationOutcomeEnum.Gone, Reason = NotificationReasonEnum.TokenExpired, StatusCode = 200, Error = "The phone's push token is no longer valid" + reason + ". The app registers again when it opens." };
                case RelayOutcome.NotFound:
                    return new NotificationSendResult { Outcome = NotificationOutcomeEnum.Gone, Reason = NotificationReasonEnum.RelayUnknownPhone, StatusCode = 200, Error = "The relay does not know this phone. The app registers again when it opens." };
                case RelayOutcome.RateLimited:
                    return new NotificationSendResult { Outcome = NotificationOutcomeEnum.RateLimited, Reason = NotificationReasonEnum.RateLimited, StatusCode = 200, Error = "The relay limited alerts to this phone for now" + reason + ".", Temporary = true };
                default:
                    return NotificationSendResult.Failed(NotificationReasonEnum.RelayRefused, "The relay could not send the alert" + reason + ".", 200, false);
            }
        }

        private static NotificationSendResult FromException(RelayException ex, string what, NotificationReasonEnum reason)
        {
            int? status = ex.StatusCode == 0 ? null : ex.StatusCode;
            string error = what + ": " + RelayConnector.Describe(ex);
            if (ex.StatusCode == 429) return new NotificationSendResult { Outcome = NotificationOutcomeEnum.RateLimited, Reason = NotificationReasonEnum.RateLimited, StatusCode = 429, Error = error, Temporary = true };
            return NotificationSendResult.Failed(RelayConnector.Reason(ex, reason), error, status, RelayConnector.IsTemporary(ex));
        }

        private static RelayEventType Map(NotificationEventTypeEnum type)
        {
            switch (type)
            {
                case NotificationEventTypeEnum.Motion:
                    return RelayEventType.Motion;
                case NotificationEventTypeEnum.CameraOffline:
                    return RelayEventType.Offline;
                case NotificationEventTypeEnum.CameraOnline:
                    return RelayEventType.Online;
                default:
                    return RelayEventType.Test;
            }
        }

        private static string? Identifier(string? value)
        {
            return !String.IsNullOrEmpty(value) && _IdPattern.IsMatch(value) ? value : null;
        }

        private static void Complete(List<RelayPendingSend> items, NotificationSendResult result)
        {
            foreach (RelayPendingSend item in items) item.Complete(result);
        }

        #endregion
    }
}
