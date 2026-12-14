namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for push records.
    /// </summary>
    public abstract class PushRecordMethodsBase : EntityMethodsBase<PushRecord, PushQuery>, IPushRecordMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "serverid", "deviceid", "platform", "outcome", "providerstatus", "providerreason", "ticketid", "receiptcheckedutc", "durationms",
            "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "providerreason" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected PushRecordMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task CreateManyAsync(IEnumerable<PushRecord> records, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(records);
            List<DbCommandSpec> specs = new List<DbCommandSpec>();
            string sql = "INSERT INTO pushes (" + String.Join(", ", _Columns) + ") VALUES (" + String.Join(", ", _Columns.Select(c => "@" + c)) + ")";
            foreach (PushRecord record in records)
            {
                DbCommandSpec spec = new DbCommandSpec(sql);
                Bind(spec, record);
                specs.Add(spec);
            }

            if (specs.Count > 0) await Driver.ExecuteTransactionAsync(specs, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<List<PushRecord>> ReadAwaitingReceiptAsync(DateTime createdBeforeUtc, int maxResults, CancellationToken token = default)
        {
            DataTable table = await Driver.ExecuteQueryAsync(
                "SELECT " + String.Join(", ", _Columns) + " FROM pushes WHERE ticketid IS NOT NULL AND receiptcheckedutc IS NULL AND outcome = @outcome AND createdutc < @before ORDER BY createdutc ASC, id ASC" + Driver.PageClause("@skip", "@take"),
                new Dictionary<string, object?>
                {
                    { "@outcome", PushOutcomeEnum.Accepted.ToString() }, { "@before", Driver.ToDbDate(createdBeforeUtc) }, { "@skip", 0 }, { "@take", Math.Max(1, maxResults) }
                }, token).ConfigureAwait(false);
            return Rows(table);
        }

        /// <inheritdoc />
        public async Task SetReceiptAsync(string id, PushOutcomeEnum outcome, string? reason, DateTime checkedUtc, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync(
                "UPDATE pushes SET outcome = @outcome, providerreason = COALESCE(@reason, providerreason), receiptcheckedutc = @checked, lastupdateutc = @checked WHERE id = @id",
                new Dictionary<string, object?> { { "@outcome", outcome.ToString() }, { "@reason", reason }, { "@checked", Driver.ToDbDate(checkedUtc) }, { "@id", id } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<List<PushRecord>> ReadSinceAsync(DateTime sinceUtc, CancellationToken token = default)
        {
            DataTable table = await Driver.ExecuteQueryAsync("SELECT " + String.Join(", ", _Columns) + " FROM pushes WHERE createdutc >= @since ORDER BY createdutc ASC",
                new Dictionary<string, object?> { { "@since", Driver.ToDbDate(sinceUtc) } }, token).ConfigureAwait(false);
            return Rows(table);
        }

        /// <inheritdoc />
        public async Task<long> CountForServerSinceAsync(string serverId, DateTime sinceUtc, CancellationToken token = default)
        {
            object? count = await Driver.ExecuteScalarAsync("SELECT COUNT(*) FROM pushes WHERE serverid = @serverid AND createdutc >= @since",
                new Dictionary<string, object?> { { "@serverid", serverId }, { "@since", Driver.ToDbDate(sinceUtc) } }, token).ConfigureAwait(false);
            return count == null ? 0 : Convert.ToInt64(count, CultureInfo.InvariantCulture);
        }

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("DELETE FROM pushes WHERE createdutc < @cutoff",
                new Dictionary<string, object?> { { "@cutoff", Driver.ToDbDate(createdBeforeUtc) } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "pushes";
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
        protected override string GetId(PushRecord record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(PushRecord record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, PushRecord record)
        {
            spec.Add("@id", record.Id)
                .Add("@serverid", record.ServerId)
                .Add("@deviceid", record.DeviceId)
                .Add("@platform", record.Platform.ToString())
                .Add("@outcome", record.Outcome.ToString())
                .Add("@providerstatus", record.ProviderStatus)
                .Add("@providerreason", record.ProviderReason)
                .Add("@ticketid", record.TicketId)
                .Add("@receiptcheckedutc", Driver.ToDbDate(record.ReceiptCheckedUtc))
                .Add("@durationms", record.DurationMs)
                .Add("@createdutc", Driver.ToDbDate(record.CreatedUtc))
                .Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override PushRecord FromRow(DataRow row)
        {
            return new PushRecord
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                ServerId = RowReader.GetString(row, "serverid") ?? String.Empty,
                DeviceId = RowReader.GetString(row, "deviceid") ?? String.Empty,
                Platform = RowReader.GetEnum<PlatformEnum>(row, "platform", PlatformEnum.Ios),
                Outcome = RowReader.GetEnum<PushOutcomeEnum>(row, "outcome", PushOutcomeEnum.Failed),
                ProviderStatus = RowReader.GetString(row, "providerstatus"),
                ProviderReason = RowReader.GetString(row, "providerreason"),
                TicketId = RowReader.GetString(row, "ticketid"),
                ReceiptCheckedUtc = RowReader.GetDate(row, "receiptcheckedutc"),
                DurationMs = RowReader.GetDouble(row, "durationms"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, PushQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.ServerId)) where.Add("serverid = @f_serverid", "@f_serverid", query.ServerId);
            if (!String.IsNullOrWhiteSpace(query.DeviceId)) where.Add("deviceid = @f_deviceid", "@f_deviceid", query.DeviceId);
            if (query.Outcome != null) where.Add("outcome = @f_outcome", "@f_outcome", query.Outcome.Value.ToString());
        }

        #endregion

        #region Private-Methods

        private List<PushRecord> Rows(DataTable table)
        {
            List<PushRecord> records = new List<PushRecord>();
            foreach (DataRow row in table.Rows) records.Add(FromRow(row));
            return records;
        }

        #endregion
    }
}
