namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;
    using DeviceRegistration = Wink.Relay.Sdk.DeviceRegistration;
    using PlatformEnum = Wink.Relay.Sdk.PlatformEnum;
    using RegisterServerResponse = Wink.Relay.Sdk.RegisterServerResponse;
    using RelayClient = Wink.Relay.Sdk.RelayClient;
    using RelayException = Wink.Relay.Sdk.RelayException;
    using ServerSelf = Wink.Relay.Sdk.ServerSelf;

    /// <summary>
    /// This server's link to the Wink notification relay. It builds relay clients from the settings as they are now (the
    /// address and keys can change while the server runs), shares one HTTP client among them, registers and forgets
    /// phones at the relay, and remembers when the relay last answered and what went wrong last.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class RelayConnector : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// How long the relay's record of this server is reused for the status, in milliseconds. Default 30000, minimum 0
        /// (always ask), maximum 3600000.
        /// </summary>
        public int StatusCacheMs
        {
            get
            {
                return _StatusCacheMs;
            }
            set
            {
                _StatusCacheMs = Math.Clamp(value, 0, 3600000);
            }
        }

        /// <summary>
        /// Most milliseconds a call to the relay from a route may take. Default 15000, minimum 1000, maximum 120000.
        /// </summary>
        public int CallTimeoutMs
        {
            get
            {
                return _CallTimeoutMs;
            }
            set
            {
                _CallTimeoutMs = Math.Clamp(value, 1000, 120000);
            }
        }

        /// <summary>
        /// True when the relay is on in the settings and this server has keys for it.
        /// </summary>
        public bool Ready
        {
            get
            {
                NotificationRelaySettings relay = _Settings().Notifications.Relay;
                return relay.Enable && HasCredential(relay);
            }
        }

        /// <summary>
        /// True when this server has keys for the relay, whether or not the relay is on.
        /// </summary>
        public bool Registered
        {
            get
            {
                return HasCredential(_Settings().Notifications.Relay);
            }
        }

        /// <summary>
        /// True when a status now would use the cached record of this server instead of asking the relay.
        /// </summary>
        public bool StatusCached
        {
            get
            {
                NotificationRelaySettings relay = _Settings().Notifications.Relay;
                if (!relay.Enable || !HasCredential(relay)) return true;
                string key = relay.Url + "|" + relay.AccessKey;
                lock (_Lock)
                {
                    return _Self != null && _SelfKey == key && (DateTime.UtcNow - _SelfUtc).TotalMilliseconds < _StatusCacheMs;
                }
            }
        }

        /// <summary>
        /// When the relay last answered, or null.
        /// </summary>
        public DateTime? LastContactUtc
        {
            get
            {
                lock (_Lock)
                {
                    return _LastContactUtc;
                }
            }
        }

        /// <summary>
        /// The last error from the relay, or null when the last call worked.
        /// </summary>
        public string? LastError
        {
            get
            {
                lock (_Lock)
                {
                    return _LastError;
                }
            }
        }

        #endregion

        #region Private-Members

        private const string _Header = "[Relay] ";

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly HttpClient _Http;
        private readonly object _Lock = new object();
        private int _StatusCacheMs = 30000;
        private int _CallTimeoutMs = 15000;
        private DateTime? _LastContactUtc = null;
        private string? _LastError = null;
        private ServerSelf? _Self = null;
        private string? _SelfKey = null;
        private DateTime _SelfUtc = DateTime.MinValue;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Decrypts push tokens.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public RelayConnector(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));

            // One HTTP client for the process. Each call has its own timeout through its cancellation token.
            SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
            _Http = new HttpClient(handler, true) { Timeout = Timeout.InfiniteTimeSpan };
            _Http.DefaultRequestHeaders.UserAgent.ParseAdd(Constants.ProductName + "/1.0");
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A client for the relay in the settings, with this server's keys when it has them. Dispose it when done; the
        /// shared HTTP client stays open.
        /// </summary>
        /// <returns>Client.</returns>
        public RelayClient CreateClient()
        {
            NotificationRelaySettings relay = _Settings().Notifications.Relay;
            if (HasCredential(relay)) return new RelayClient(relay.Url, relay.AccessKey!, relay.SecretKey!, _Http);
            return new RelayClient(relay.Url, _Http);
        }

        /// <summary>
        /// A cancellation token source that ends after <see cref="CallTimeoutMs"/> or when the given token is cancelled.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Token source; dispose it.</returns>
        public CancellationTokenSource CallTimeout(CancellationToken token)
        {
            CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(token);
            source.CancelAfter(_CallTimeoutMs);
            return source;
        }

        /// <summary>
        /// Note that the relay answered.
        /// </summary>
        public void RecordContact()
        {
            lock (_Lock)
            {
                _LastContactUtc = DateTime.UtcNow;
                _LastError = null;
            }
        }

        /// <summary>
        /// Note an error from the relay. A relay that answered with an error was still reached.
        /// </summary>
        /// <param name="error">What went wrong.</param>
        /// <param name="reached">True when the relay answered.</param>
        public void RecordError(string error, bool reached)
        {
            lock (_Lock)
            {
                if (reached) _LastContactUtc = DateTime.UtcNow;
                _LastError = error;
            }
        }

        /// <summary>
        /// Forget the cached record of this server, so the next status asks the relay.
        /// </summary>
        public void ResetStatus()
        {
            lock (_Lock)
            {
                _Self = null;
                _SelfKey = null;
                _SelfUtc = DateTime.MinValue;
            }
        }

        /// <summary>
        /// Forget everything about the relay: the cached record, the last contact, and the last error.
        /// </summary>
        public void Reset()
        {
            lock (_Lock)
            {
                _Self = null;
                _SelfKey = null;
                _SelfUtc = DateTime.MinValue;
                _LastContactUtc = null;
                _LastError = null;
            }
        }

        /// <summary>
        /// The relay status: the settings, plus the relay's record of this server when the relay is on and this server is
        /// registered. The record is reused for <see cref="StatusCacheMs"/>. An error from the relay does not throw: it is
        /// in LastError.
        /// </summary>
        /// <param name="refresh">True to ask the relay even when the cached record is fresh.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Status.</returns>
        public async Task<RelayStatus> GetStatusAsync(bool refresh, CancellationToken token = default)
        {
            NotificationRelaySettings relay = _Settings().Notifications.Relay;
            RelayStatus status = new RelayStatus
            {
                Enabled = relay.Enable,
                Url = relay.Url,
                Registered = HasCredential(relay)
            };

            ServerSelf? self = null;
            if (status.Enabled && status.Registered) self = await GetSelfAsync(relay, refresh, token).ConfigureAwait(false);

            if (self != null)
            {
                status.ServerId = self.Id;
                status.DeviceCount = self.DeviceCount;
            }
            else
            {
                status.DeviceCount = status.Registered
                    ? await _Database.NotificationDevices.CountAsync(new NotificationDeviceQuery { RelayRegistered = true }, token).ConfigureAwait(false)
                    : 0;
            }

            lock (_Lock)
            {
                status.LastContactUtc = _LastContactUtc;
                status.LastError = status.Registered ? _LastError : null;
            }

            return status;
        }

        /// <summary>
        /// Register a phone's push token at the relay, or refresh it (which makes an inactive device at the relay active
        /// again), and store the relay's device identifier on the phone.
        /// </summary>
        /// <param name="device">Phone; its RelayDeviceId is set here.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The relay's device identifier.</returns>
        /// <exception cref="ArgumentNullException">Thrown when device is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the phone's push token cannot be read or this server has no keys.</exception>
        /// <exception cref="RelayException">Thrown when the relay refuses or cannot be reached.</exception>
        public async Task<string> RegisterDeviceAsync(NotificationDevice device, CancellationToken token = default)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            string? pushToken = _Protector.Unprotect(NotificationService.PushTokenPurpose, device.PushTokenEncrypted);
            if (String.IsNullOrEmpty(pushToken)) throw new InvalidOperationException("The push token of phone " + device.Id + " cannot be read.");
            return await RegisterDeviceAsync(device, pushToken, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Register a phone's push token at the relay and store the relay's device identifier on the phone.
        /// </summary>
        /// <param name="device">Phone; its RelayDeviceId is set here.</param>
        /// <param name="pushToken">The phone's push token, decrypted.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The relay's device identifier.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when this server has no keys.</exception>
        /// <exception cref="RelayException">Thrown when the relay refuses or cannot be reached.</exception>
        public async Task<string> RegisterDeviceAsync(NotificationDevice device, string pushToken, CancellationToken token = default)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            if (String.IsNullOrEmpty(pushToken)) throw new ArgumentNullException(nameof(pushToken));
            if (!HasCredential(_Settings().Notifications.Relay)) throw new InvalidOperationException("This server is not registered with the relay.");

            PlatformEnum platform = device.Platform == NotificationPlatformEnum.Android ? PlatformEnum.Android : PlatformEnum.Ios;
            DeviceRegistration registration;
            using (RelayClient client = CreateClient())
            {
                registration = await CallAsync(() => client.RegisterDeviceAsync(platform, pushToken, token)).ConfigureAwait(false);
            }

            device.RelayDeviceId = registration.Device.Id;
            await _Database.NotificationDevices.SetRelayDeviceIdAsync(device.Id, registration.Device.Id, token).ConfigureAwait(false);
            ResetStatus();
            return registration.Device.Id;
        }

        /// <summary>
        /// Register at the relay every active phone that it does not know yet. A phone that fails keeps going without a
        /// relay identifier, gets the error as its last failure, and is tried again when it is next needed.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Phones registered.</returns>
        public async Task<int> RegisterPendingDevicesAsync(CancellationToken token = default)
        {
            int registered = 0;
            List<NotificationDevice> pending = new List<NotificationDevice>();
            NotificationDeviceQuery query = new NotificationDeviceQuery { Active = true, RelayRegistered = false, MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<NotificationDevice> page;
            do
            {
                page = await _Database.NotificationDevices.EnumerateAsync(query, token).ConfigureAwait(false);
                pending.AddRange(page.Objects);
                query.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            foreach (NotificationDevice device in pending)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    await RegisterDeviceAsync(device, token).ConfigureAwait(false);
                    registered++;
                }
                catch (Exception ex) when (ex is RelayException || ex is InvalidOperationException)
                {
                    await RecordDeviceFailureAsync(device.Id, ex, token).ConfigureAwait(false);
                }
            }

            return registered;
        }

        /// <summary>
        /// Tell the relay to forget a phone. A phone the relay does not know is not an error.
        /// </summary>
        /// <param name="relayDeviceId">The phone's identifier at the relay.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">Thrown when relayDeviceId is null or empty.</exception>
        /// <exception cref="RelayException">Thrown when the relay refuses or cannot be reached.</exception>
        public async Task DeleteDeviceAsync(string relayDeviceId, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(relayDeviceId)) throw new ArgumentNullException(nameof(relayDeviceId));
            using (RelayClient client = CreateClient())
            {
                try
                {
                    await CallAsync<bool>(async () =>
                    {
                        await client.DeleteDeviceAsync(relayDeviceId, token).ConfigureAwait(false);
                        return true;
                    }).ConfigureAwait(false);
                }
                catch (RelayException ex) when (ex.StatusCode == 404)
                {
                    RecordContact();
                }
            }

            ResetStatus();
        }

        /// <summary>
        /// Register this server with the relay. The caller stores the keys.
        /// </summary>
        /// <param name="name">Name shown to the relay's publisher.</param>
        /// <param name="version">Wink version, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The keys. The secret key is given only once.</returns>
        /// <exception cref="RelayException">Thrown when the relay refuses or cannot be reached.</exception>
        public async Task<RegisterServerResponse> RegisterServerAsync(string name, string? version, CancellationToken token = default)
        {
            NotificationRelaySettings relay = _Settings().Notifications.Relay;
            using (RelayClient client = new RelayClient(relay.Url, _Http))
            {
                RegisterServerResponse keys = await CallAsync(() => client.RegisterAsync(name, version, token)).ConfigureAwait(false);
                Reset();
                RecordContact();
                return keys;
            }
        }

        /// <summary>
        /// Tell the relay to forget this server and its phones, then clear every phone's relay identifier here. Keys the
        /// relay no longer accepts (401) and a server it no longer knows (404) are not errors. Without keys, only the
        /// phones are cleared.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Phones whose relay identifier was cleared.</returns>
        /// <exception cref="RelayException">Thrown when the relay refuses for another reason or cannot be reached.</exception>
        public async Task<int> ForgetServerAsync(CancellationToken token = default)
        {
            NotificationRelaySettings relay = _Settings().Notifications.Relay;
            if (HasCredential(relay))
            {
                using (RelayClient client = CreateClient())
                {
                    try
                    {
                        await CallAsync<bool>(async () =>
                        {
                            await client.DeleteSelfAsync(token).ConfigureAwait(false);
                            return true;
                        }).ConfigureAwait(false);
                    }
                    catch (RelayException ex) when (ex.StatusCode == 401 || ex.StatusCode == 404)
                    {
                        _Logging.Info(_Header + "the relay already forgot this server (" + ex.StatusCode + ")");
                    }
                }
            }

            int cleared = await _Database.NotificationDevices.ClearRelayDeviceIdsAsync(token).ConfigureAwait(false);
            Reset();
            return cleared;
        }

        /// <summary>
        /// Store a relay error as a phone's last failure.
        /// </summary>
        /// <param name="deviceId">Phone identifier.</param>
        /// <param name="error">The error.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RecordDeviceFailureAsync(string deviceId, Exception error, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(deviceId) || error == null) return;
            string message = "The relay could not register this phone: " + Describe(error);
            NotificationReasonEnum reason = Reason(error, NotificationReasonEnum.RelayRegistrationFailed);
            _Logging.Warn(_Header + "could not register phone " + deviceId + ": " + Describe(error));
            try
            {
                await _Database.NotificationDevices.SetResultAsync(deviceId, false, message, reason, DateTime.UtcNow, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && token.IsCancellationRequested))
            {
                _Logging.Warn(_Header + "could not store the failure of phone " + deviceId + ": " + ex.Message);
            }
        }

        /// <summary>
        /// The reason to show for a relay error: RateLimited for HTTP 429, RelayUnreachable when the relay did not answer,
        /// Timeout for a timeout, and otherwise the fallback.
        /// </summary>
        /// <param name="error">Error.</param>
        /// <param name="fallback">Reason for any other error.</param>
        /// <returns>Reason.</returns>
        public static NotificationReasonEnum Reason(Exception error, NotificationReasonEnum fallback)
        {
            if (error is TimeoutException) return NotificationReasonEnum.Timeout;
            RelayException? relay = error as RelayException;
            if (relay == null) return fallback;
            if (relay.StatusCode == 429) return NotificationReasonEnum.RateLimited;
            if (relay.StatusCode == 0) return NotificationReasonEnum.RelayUnreachable;
            return fallback;
        }

        /// <summary>
        /// A short description of a relay error, with the status and the relay's reason when there are any.
        /// </summary>
        /// <param name="error">Error.</param>
        /// <returns>Text.</returns>
        public static string Describe(Exception error)
        {
            if (error == null) return String.Empty;
            RelayException? relay = error as RelayException;
            if (relay == null) return error.Message;
            if (relay.StatusCode == 0) return relay.Message;
            string text = "HTTP " + relay.StatusCode + (String.IsNullOrEmpty(relay.Reason) ? String.Empty : " " + relay.Reason) + ": " + relay.Message;
            if (relay.Details.Count > 0) text += " (" + String.Join("; ", relay.Details) + ")";
            if (relay.RetryAfterSeconds != null) text += " Retry after " + relay.RetryAfterSeconds.Value + " seconds.";
            return text;
        }

        /// <summary>
        /// True when an error from the relay may pass: the relay could not be reached, timed out, was busy (429), or
        /// failed on its side (5xx).
        /// </summary>
        /// <param name="error">Error.</param>
        /// <returns>True when another attempt may work.</returns>
        public static bool IsTemporary(RelayException error)
        {
            if (error == null) return false;
            return error.StatusCode == 0 || error.StatusCode == 408 || error.StatusCode == 429 || error.StatusCode >= 500;
        }

        /// <summary>
        /// Run a call to the relay and note whether it answered. Errors are rethrown.
        /// </summary>
        /// <typeparam name="T">Result type.</typeparam>
        /// <param name="call">The call.</param>
        /// <returns>The call's result.</returns>
        /// <exception cref="RelayException">Thrown when the relay refuses or cannot be reached.</exception>
        public async Task<T> CallAsync<T>(Func<Task<T>> call)
        {
            if (call == null) throw new ArgumentNullException(nameof(call));
            try
            {
                T result = await call().ConfigureAwait(false);
                RecordContact();
                return result;
            }
            catch (RelayException ex) when (ex.StatusCode != 404)
            {
                RecordError(Describe(ex), ex.StatusCode != 0);
                throw;
            }
        }

        /// <summary>
        /// Release the HTTP client.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing) _Http.Dispose();
            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private static bool HasCredential(NotificationRelaySettings relay)
        {
            return !String.IsNullOrEmpty(relay.AccessKey) && !String.IsNullOrEmpty(relay.SecretKey);
        }

        private async Task<ServerSelf?> GetSelfAsync(NotificationRelaySettings relay, bool refresh, CancellationToken token)
        {
            string key = relay.Url + "|" + relay.AccessKey;
            lock (_Lock)
            {
                if (!refresh && _Self != null && _SelfKey == key && (DateTime.UtcNow - _SelfUtc).TotalMilliseconds < _StatusCacheMs) return _Self;
            }

            try
            {
                using (CancellationTokenSource timeout = CallTimeout(token))
                using (RelayClient client = CreateClient())
                {
                    ServerSelf self = await CallAsync(() => client.GetSelfAsync(timeout.Token)).ConfigureAwait(false);
                    lock (_Lock)
                    {
                        _Self = self;
                        _SelfKey = key;
                        _SelfUtc = DateTime.UtcNow;
                    }

                    return self;
                }
            }
            catch (RelayException ex)
            {
                if (ex.StatusCode == 404) RecordError(Describe(ex), true);
                _Logging.Debug(_Header + "could not read this server's record: " + Describe(ex));
                return null;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                RecordError("The relay did not answer within " + _CallTimeoutMs + " ms.", false);
                return null;
            }
        }

        #endregion
    }
}
