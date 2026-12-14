namespace Wink.Server.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Settings;

    /// <summary>
    /// Runs cleanup: recordings every five minutes, and everything else every hour.
    /// </summary>
    public class MaintenanceService : IDisposable
    {
        #region Private-Members

        private const string _Header = "[Maintenance] ";

        private readonly DatabaseDriverBase _Database;
        private readonly RetentionService _Retention;
        private readonly AuthenticationService _Authentication;
        private readonly MediaTicketService _Tickets;
        private readonly Func<WinkSettings> _Settings;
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
        /// <param name="retention">Recording cleanup.</param>
        /// <param name="authentication">Failed sign-in tracking.</param>
        /// <param name="tickets">Media link checks.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        public MaintenanceService(DatabaseDriverBase database, RetentionService retention, AuthenticationService authentication, MediaTicketService tickets, Func<WinkSettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Retention = retention ?? throw new ArgumentNullException(nameof(retention));
            _Authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
            _Tickets = tickets ?? throw new ArgumentNullException(nameof(tickets));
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
        /// Prune the database tables that grow without limit.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Rows removed.</returns>
        public async Task<int> PruneAsync(CancellationToken token = default)
        {
            WinkSettings settings = _Settings();
            DateTime now = DateTime.UtcNow;
            int requests = await _Database.RequestHistory.PruneAsync(now.AddDays(-settings.RequestHistory.RetentionDays), token).ConfigureAwait(false);
            int sessions = await _Database.Sessions.PruneAsync(now.AddDays(-7), token).ConfigureAwait(false);
            int audits = await _Database.AuditRecords.PruneAsync(now.AddDays(-settings.Security.AuditRetentionDays), token).ConfigureAwait(false);
            int alerts = await _Database.NotificationDeliveries.PruneAsync(now.AddDays(-settings.Notifications.DeliveryRetentionDays), token).ConfigureAwait(false);
            if (requests + sessions + audits + alerts > 0)
                _Logging.Info(_Header + "removed " + requests + " request(s), " + sessions + " session(s), " + audits + " audit record(s), and " + alerts + " alert delivery record(s)");
            return requests + sessions + audits + alerts;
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
                    await Task.Delay(TimeSpan.FromMinutes(lastPrune == DateTime.MinValue ? 1 : 5), token).ConfigureAwait(false);
                    _Authentication.Sweep();
                    _Tickets.Sweep();
                    await _Retention.RunAsync(token).ConfigureAwait(false);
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
