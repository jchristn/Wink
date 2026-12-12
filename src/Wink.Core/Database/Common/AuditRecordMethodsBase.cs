namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for auditrecords, shared by every provider.
    /// </summary>
    public abstract class AuditRecordMethodsBase : EntityMethodsBase<AuditRecord, AuditRecordQuery>, IAuditRecordMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "eventtype", "outcome", "principaltype", "principalid", "principalname", "resourcetype",
            "operation", "resourceid", "reason", "sourceip", "requestid", "method", "path", "createdutc",
            "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "principalname", "reason", "path" };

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
            spec.Add("@id", record.Id);
            spec.Add("@eventtype", record.EventType.ToString());
            spec.Add("@outcome", record.Outcome.ToString());
            spec.Add("@principaltype", record.PrincipalType.ToString());
            spec.Add("@principalid", record.PrincipalId);
            spec.Add("@principalname", record.PrincipalName);
            spec.Add("@resourcetype", record.ResourceType.ToString());
            spec.Add("@operation", record.Operation.ToString());
            spec.Add("@resourceid", record.ResourceId);
            spec.Add("@reason", record.Reason);
            spec.Add("@sourceip", record.SourceIp);
            spec.Add("@requestid", record.RequestId);
            spec.Add("@method", record.Method);
            spec.Add("@path", record.Path);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override AuditRecord FromRow(DataRow row)
        {
            return new AuditRecord
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                EventType = RowReader.GetEnum<AuditEventTypeEnum>(row, "eventtype", AuditEventTypeEnum.LoginSuccess),
                Outcome = RowReader.GetEnum<AuditOutcomeEnum>(row, "outcome", AuditOutcomeEnum.Success),
                PrincipalType = RowReader.GetEnum<PrincipalTypeEnum>(row, "principaltype", PrincipalTypeEnum.User),
                PrincipalId = RowReader.GetString(row, "principalid"),
                PrincipalName = RowReader.GetString(row, "principalname"),
                ResourceType = RowReader.GetEnum<ResourceTypeEnum>(row, "resourcetype", ResourceTypeEnum.All),
                Operation = RowReader.GetEnum<OperationTypeEnum>(row, "operation", OperationTypeEnum.Read),
                ResourceId = RowReader.GetString(row, "resourceid"),
                Reason = RowReader.GetString(row, "reason"),
                SourceIp = RowReader.GetString(row, "sourceip"),
                RequestId = RowReader.GetString(row, "requestid"),
                Method = RowReader.GetString(row, "method"),
                Path = RowReader.GetString(row, "path"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, AuditRecordQuery query)
        {
            if (query.EventType != null) where.Add("eventtype = @f_eventtype", "@f_eventtype", query.EventType.Value.ToString());
            if (query.Outcome != null) where.Add("outcome = @f_outcome", "@f_outcome", query.Outcome.Value.ToString());
            if (!String.IsNullOrWhiteSpace(query.PrincipalId)) where.Add("principalid = @f_principalid", "@f_principalid", query.PrincipalId);
        }

        #endregion
    }
}
