namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Reads Expo's receipts. Apple and Google answer Expo after the ticket, so the final word on a push comes from its receipt.
    /// Every Expo.ReceiptIntervalSeconds, the service takes accepted pushes older than Expo.ReceiptDelaySeconds with a ticket and
    /// no receipt, asks Expo in batches of Expo.ReceiptBatchSize, and records Delivered, Gone (and marks the device inactive),
    /// or Failed. A push whose receipt Expo no longer has after Expo.ReceiptExpirySeconds is recorded as Unknown.
    /// Thread safety: safe for concurrent use; passes do not overlap.
    /// </summary>
    public class ReceiptService : IDisposable
    {
        #region Private-Members

        private const string _Header = "[Receipts] ";
        private const int _BatchesPerPass = 10;

        private readonly DatabaseDriverBase _Database;
        private readonly IPushSender _Sender;
        private readonly Func<RelaySettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly SemaphoreSlim _Pass = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private Task? _Loop = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="sender">Push sender.</param>
        /// <param name="settings">Live settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public ReceiptService(DatabaseDriverBase database, IPushSender sender, Func<RelaySettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Sender = sender ?? throw new ArgumentNullException(nameof(sender));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start the background loop.
        /// </summary>
        public void Start()
        {
            _Loop ??= Task.Run(() => LoopAsync(_Stopping.Token));
        }

        /// <summary>
        /// Stop the background loop.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            if (_Loop != null) await _Loop.ConfigureAwait(false);
        }

        /// <summary>
        /// Read the receipts that are due now.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pushes whose outcome was settled.</returns>
        public async Task<int> RunOnceAsync(CancellationToken token = default)
        {
            await _Pass.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ExpoSettings settings = _Settings().Expo;
                DateTime now = DateTime.UtcNow;
                List<PushRecord> due = await _Database.Pushes.ReadAwaitingReceiptAsync(now.AddSeconds(-settings.ReceiptDelaySeconds), settings.ReceiptBatchSize * _BatchesPerPass, token).ConfigureAwait(false);
                int settled = 0;
                for (int start = 0; start < due.Count; start += settings.ReceiptBatchSize)
                {
                    token.ThrowIfCancellationRequested();
                    List<PushRecord> batch = due.Skip(start).Take(settings.ReceiptBatchSize).ToList();
                    ReceiptResult result = await _Sender.GetReceiptsAsync(batch.Select(p => p.TicketId!).ToList(), token).ConfigureAwait(false);
                    if (!result.Success) break;
                    settled += await SettleAsync(batch, result, settings, DateTime.UtcNow, token).ConfigureAwait(false);
                }

                if (settled > 0) _Logging.Debug(_Header + "settled " + settled + " push(es)");
                return settled;
            }
            finally
            {
                _Pass.Release();
            }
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
                _Pass.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private async Task<int> SettleAsync(List<PushRecord> batch, ReceiptResult result, ExpoSettings settings, DateTime now, CancellationToken token)
        {
            int settled = 0;
            foreach (PushRecord push in batch)
            {
                PushReceipt? receipt;
                if (!result.Receipts.TryGetValue(push.TicketId!, out receipt))
                {
                    if (now - push.CreatedUtc < TimeSpan.FromSeconds(settings.ReceiptExpirySeconds)) continue;
                    await _Database.Pushes.SetReceiptAsync(push.Id, PushOutcomeEnum.Unknown, "ReceiptMissing", now, token).ConfigureAwait(false);
                    RelayMetrics.RecordReceipt(PushOutcomeEnum.Unknown.ToString());
                    settled++;
                    continue;
                }

                PushOutcomeEnum outcome;
                string? reason = null;
                if (receipt.Status == "ok") outcome = PushOutcomeEnum.Delivered;
                else if (receipt.Error == "DeviceNotRegistered")
                {
                    outcome = PushOutcomeEnum.Gone;
                    reason = receipt.Error;
                    if (await _Database.Devices.SetInactiveAsync(push.DeviceId, receipt.Error, now, token).ConfigureAwait(false))
                        _Logging.Info(_Header + "device " + push.DeviceId + " of server " + push.ServerId + " is gone");
                }
                else
                {
                    outcome = PushOutcomeEnum.Failed;
                    reason = receipt.Error ?? receipt.Message ?? "Error";
                    if (reason.Length > 256) reason = reason.Substring(0, 256);
                }

                await _Database.Pushes.SetReceiptAsync(push.Id, outcome, reason, now, token).ConfigureAwait(false);
                RelayMetrics.RecordReceipt(outcome.ToString());
                settled++;
            }

            return settled;
        }

        private async Task LoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(_Settings().Expo.ReceiptIntervalSeconds), token).ConfigureAwait(false);
                    await RunOnceAsync(token).ConfigureAwait(false);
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
