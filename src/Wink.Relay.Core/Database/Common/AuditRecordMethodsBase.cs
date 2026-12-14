namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for audit records.
    /// </summary>
    public abstract class AuditRecordMethodsBase : EntityMethodsBase<AuditRecord, AuditRecordQuery>, IAuditRecordMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "eventtype", "principal", "sourceip", "requestid", "resourceid", "result", "detail", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "principal", "detail" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected AuditRecordMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("DELETE FROM auditrecords WHERE createdutc < @cutoff",
                new Dictionary<string, object?> { { "@cutoff", Driver.ToDbDate(createdBeforeUtc) } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "auditrecords";
            }
        }

        /// <inheritdoc />
        protected override string[] Columns
        {
            get
            {
                return _Columns;
            }
        }

        /// <inheritdoc />
        protected override string[] SearchColumns
        {
            get
            {
                return _SearchColumns;
            }
        }

        /// <inheritdoc />
        protected override string GetId(AuditRecord record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(AuditRecord record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, AuditRecord record)
        {
            spec.Add("@id", record.Id)
                .Add("@eventtype", record.EventType.ToString())
                .Add("@principal", record.Principal)
                .Add("@sourceip", record.SourceIp)
                .Add("@requestid", record.RequestId)
                .Add("@resourceid", record.ResourceId)
                .Add("@result", record.Result.ToString())
                .Add("@detail", record.Detail)
                .Add("@createdutc", Driver.ToDbDate(record.CreatedUtc))
                .Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override AuditRecord FromRow(DataRow row)
        {
            return new AuditRecord
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                EventType = RowReader.GetEnum<AuditEventTypeEnum>(row, "eventtype", AuditEventTypeEnum.AdminAccess),
                Principal = RowReader.GetString(row, "principal"),
                SourceIp = RowReader.GetString(row, "sourceip"),
                RequestId = RowReader.GetString(row, "requestid"),
                ResourceId = RowReader.GetString(row, "resourceid"),
                Result = RowReader.GetEnum<AuditResultEnum>(row, "result", AuditResultEnum.Success),
                Detail = RowReader.GetString(row, "detail"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, AuditRecordQuery query)
        {
            if (query.EventType != null) where.Add("eventtype = @f_eventtype", "@f_eventtype", query.EventType.Value.ToString());
            if (query.Result != null) where.Add("result = @f_result", "@f_result", query.Result.Value.ToString());
            if (!String.IsNullOrWhiteSpace(query.ResourceId)) where.Add("resourceid = @f_resourceid", "@f_resourceid", query.ResourceId);
        }

        #endregion
    }
}
