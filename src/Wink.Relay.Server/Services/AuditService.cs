namespace Wink.Relay.Server.Services
{
    using System;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Server.Classes;

    /// <summary>
    /// Writes the audit trail in the background, so that a slow database does not slow down requests.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class AuditService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly LoggingModule _Logging;
        private readonly Channel<AuditRecord> _Queue = Channel.CreateBounded<AuditRecord>(new BoundedChannelOptions(10000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        private Task? _Writer = null;
        private int _Writing = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public AuditService(DatabaseDriverBase database, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start writing.
        /// </summary>
        public void Start()
        {
            _Writer ??= Task.Run(WriteLoopAsync);
        }

        /// <summary>
        /// Write what is queued, then stop.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Queue.Writer.TryComplete();
            if (_Writer != null) await _Writer.ConfigureAwait(false);
        }

        /// <summary>
        /// Wait until queued records are written. For tests.
        /// </summary>
        /// <param name="timeoutMs">Most milliseconds to wait.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the queue drained.</returns>
        public async Task<bool> FlushAsync(int timeoutMs, CancellationToken token = default)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (_Queue.Reader.Count == 0 && Interlocked.CompareExchange(ref _Writing, 0, 0) == 0) return true;
                await Task.Delay(20, token).ConfigureAwait(false);
            }

            return false;
        }

        /// <summary>
        /// Queue a record.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="eventType">Kind of event.</param>
        /// <param name="result">Outcome.</param>
        /// <param name="detail">Explanation. Never alert text.</param>
        /// <param name="resourceId">Record the event is about.</param>
        /// <param name="principal">Who acted, when it is not the authenticated caller (for example a refused access key).</param>
        /// <exception cref="ArgumentNullException">Thrown when context is null.</exception>
        public void Record(RequestContext context, AuditEventTypeEnum eventType, AuditResultEnum result, string? detail, string? resourceId = null, string? principal = null)
        {
            ArgumentNullException.ThrowIfNull(context);
            AuditRecord record = new AuditRecord
            {
                EventType = eventType,
                Result = result,
                Principal = Clip(principal ?? context.PrincipalId ?? "anonymous", 256),
                SourceIp = Clip(context.SourceIp, 64),
                RequestId = Clip(context.RequestId, 64),
                ResourceId = Clip(resourceId, 64),
                Detail = Clip(detail, 512)
            };

            if (!_Queue.Writer.TryWrite(record)) _Logging.Error("[Audit] queue is full or closed, dropped " + eventType);
        }

        #endregion

        #region Private-Methods

        private async Task WriteLoopAsync()
        {
            await foreach (AuditRecord record in _Queue.Reader.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
            {
                Interlocked.Exchange(ref _Writing, 1);
                try
                {
                    await _Database.AuditRecords.CreateAsync(record, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _Logging.Error("[Audit] could not store " + record.EventType + ": " + ex.Message);
                }
                finally
                {
                    Interlocked.Exchange(ref _Writing, 0);
                }
            }
        }

        private static string? Clip(string? value, int max)
        {
            return value != null && value.Length > max ? value.Substring(0, max) : value;
        }

        #endregion
    }
}
