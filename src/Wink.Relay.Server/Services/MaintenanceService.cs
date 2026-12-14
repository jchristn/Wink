namespace Wink.Relay.Server.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Background housekeeping. Every minute: forget used nonces that expired, forget idle limit counters, and refresh the
    /// server and device gauges. Every hour: delete push records, audit records, and captured requests past retention.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class MaintenanceService : IDisposable
    {
        #region Private-Members

        private const string _Header = "[Maintenance] ";

        private readonly DatabaseDriverBase _Database;
        private readonly AuthenticationService _Authentication;
        private readonly ServerService _Servers;
        private readonly NotificationService _Notifications;
        private readonly Func<RelaySettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private Task? _Loop = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="authentication">Signature failure tracking.</param>
        /// <param name="servers">Registration limit.</param>
        /// <param name="notifications">Push limits.</param>
        /// <param name="settings">Live settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public MaintenanceService(DatabaseDriverBase database, AuthenticationService authentication, ServerService servers, NotificationService notifications, Func<RelaySettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _Servers = servers ?? throw new ArgumentNullException(nameof(servers));
            _Notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start.
        /// </summary>
        public void Start()
        {
            _Loop ??= Task.Run(() => LoopAsync(_Stopping.Token));
        }

        /// <summary>
        /// Stop.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            if (_Loop != null) await _Loop.ConfigureAwait(false);
        }

        /// <summary>
        /// Forget expired nonces and idle counters, and refresh the gauges.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Nonces removed.</returns>
        public async Task<int> SweepAsync(CancellationToken token = default)
        {
            _Authentication.Sweep();
            _Servers.Sweep();
            _Notifications.Sweep();
            int nonces = await _Database.Nonces.PruneAsync(DateTime.UtcNow, token).ConfigureAwait(false);
            await RefreshGaugesAsync(token).ConfigureAwait(false);
            return nonces;
        }

        /// <summary>
        /// Refresh the server and device gauges.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RefreshGaugesAsync(CancellationToken token = default)
        {
            long servers = await _Database.Servers.CountAsync(new ServerQuery { Active = true }, token).ConfigureAwait(false);
            Dictionary<string, long> devices = await _Database.Devices.CountActiveByPlatformAsync(token).ConfigureAwait(false);
            RelayMetrics.SetCounts(servers, devices);
        }

        /// <summary>
        /// Delete records past retention.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Rows removed.</returns>
        public async Task<int> PruneAsync(CancellationToken token = default)
        {
            RelaySettings settings = _Settings();
            DateTime now = DateTime.UtcNow;
            int pushes = await _Database.Pushes.PruneAsync(now.AddDays(-settings.Retention.PushRetentionDays), token).ConfigureAwait(false);
            int audits = await _Database.AuditRecords.PruneAsync(now.AddDays(-settings.Retention.AuditRetentionDays), token).ConfigureAwait(false);
            int requests = await _Database.RequestHistory.PruneAsync(now.AddDays(-settings.RequestHistory.RetentionDays), token).ConfigureAwait(false);
            if (pushes + audits + requests > 0) _Logging.Info(_Header + "removed " + pushes + " push(es), " + audits + " audit record(s), and " + requests + " request(s)");
            return pushes + audits + requests;
        }

        /// <summary>
        /// Release resources.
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
            if (disposing)
            {
                _Stopping.Cancel();
                _Stopping.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private async Task LoopAsync(CancellationToken token)
        {
            DateTime lastPrune = DateTime.MinValue;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), token).ConfigureAwait(false);
                    await SweepAsync(token).ConfigureAwait(false);
                    if (DateTime.UtcNow - lastPrune < TimeSpan.FromHours(1)) continue;
                    lastPrune = DateTime.UtcNow;
                    await PruneAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _Logging.Warn(_Header + "pass failed: " + ex.Message);
                }
            }
        }

        #endregion
    }
}
