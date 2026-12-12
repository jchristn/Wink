namespace Wink.Server.Services
{
    using System;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Server.Classes;

    /// <summary>
    /// Writes the audit trail in the background, so that a slow database does not slow down requests.
    /// </summary>
    public class AuditService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly LoggingModule _Logging;
        private readonly Channel<AuditRecord> _Queue = Channel.CreateBounded<AuditRecord>(new BoundedChannelOptions(10000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        private Task? _Writer = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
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
        /// Queue a record.
        /// </summary>
        /// <param name="context">Request context.</param>
        /// <param name="eventType">Kind of event.</param>
        /// <param name="outcome">Outcome.</param>
        /// <param name="reason">Explanation.</param>
        /// <param name="resourceType">Kind of resource.</param>
        /// <param name="operation">Operation.</param>
        /// <param name="resourceId">Resource identifier.</param>
        public void Record(RequestContext context, AuditEventTypeEnum eventType, AuditOutcomeEnum outcome, string? reason,
            ResourceTypeEnum resourceType = ResourceTypeEnum.Session, OperationTypeEnum operation = OperationTypeEnum.Create, string? resourceId = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            AuditRecord record = new AuditRecord
            {
                EventType = eventType,
                Outcome = outcome,
                PrincipalType = context.PrincipalType,
                PrincipalId = context.PrincipalId,
                PrincipalName = Clip(context.PrincipalName, 256),
                ResourceType = resourceType,
                Operation = operation,
                ResourceId = Clip(resourceId, 64),
                Reason = Clip(reason, 512),
                SourceIp = Clip(context.SourceIp, 64),
                RequestId = context.RequestId,
                Method = context.Method,
                Path = Clip(context.Path, 1024)
            };
            if (!_Queue.Writer.TryWrite(record)) _Logging.Error("[Audit] queue is full or closed, dropped " + eventType + " by " + context.PrincipalName);
        }

        #endregion

        #region Private-Methods

        private async Task WriteLoopAsync()
        {
            await foreach (AuditRecord record in _Queue.Reader.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
            {
                try
                {
                    await _Database.AuditRecords.CreateAsync(record, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _Logging.Error("[Audit] could not store " + record.EventType + " by " + record.PrincipalName + ": " + ex.Message);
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
