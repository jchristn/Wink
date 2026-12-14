namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for devices.
    /// </summary>
    public abstract class RelayDeviceMethodsBase : EntityMethodsBase<RelayDevice, DeviceQuery>, IRelayDeviceMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "serverid", "platform", "tokenencrypted", "tokenhash", "lastpushutc", "lastfailureutc", "lastfailure", "active", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "id" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected RelayDeviceMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<RelayDevice?> ReadForServerAsync(string serverId, string id, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(serverId) || String.IsNullOrWhiteSpace(id)) return null;
            SqlWhere where = new SqlWhere();
            where.Add("id = @id", "@id", id);
            where.Add("serverid = @serverid", "@serverid", serverId);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RelayDevice?> ReadByTokenHashAsync(string serverId, string tokenHash, CancellationToken token = default)
        {
            SqlWhere where = new SqlWhere();
            where.Add("serverid = @serverid", "@serverid", serverId);
            where.Add("tokenhash = @tokenhash", "@tokenhash", tokenHash);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<long> CountForServerAsync(string serverId, bool? active, CancellationToken token = default)
        {
            DeviceQuery query = new DeviceQuery { ServerId = serverId, Active = active };
            return await CountAsync(query, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RelayDevice?> ReadOldestInactiveAsync(string serverId, CancellationToken token = default)
        {
            DataTable table = await Driver.ExecuteQueryAsync(
                "SELECT " + String.Join(", ", _Columns) + " FROM devices WHERE serverid = @serverid AND active = @active ORDER BY lastupdateutc ASC, id ASC" + Driver.PageClause("@skip", "@take"),
                new Dictionary<string, object?> { { "@serverid", serverId }, { "@active", false }, { "@skip", 0 }, { "@take", 1 } }, token).ConfigureAwait(false);
            return table.Rows.Count < 1 ? null : FromRow(table.Rows[0]);
        }

        /// <inheritdoc />
        public async Task<Dictionary<string, long>> CountActiveByPlatformAsync(CancellationToken token = default)
        {
            Dictionary<string, long> counts = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (string name in Enum.GetNames(typeof(PlatformEnum))) counts[name] = 0;
            DataTable table = await Driver.ExecuteQueryAsync("SELECT platform, COUNT(*) AS total FROM devices WHERE active = @active GROUP BY platform",
                new Dictionary<string, object?> { { "@active", true } }, token).ConfigureAwait(false);
            foreach (DataRow row in table.Rows)
            {
                string platform = RowReader.GetString(row, "platform") ?? String.Empty;
                counts[platform] = Convert.ToInt64(row["total"], CultureInfo.InvariantCulture);
            }

            return counts;
        }

        /// <inheritdoc />
        public async Task<bool> SetInactiveAsync(string id, string reason, DateTime whenUtc, CancellationToken token = default)
        {
            int changed = await Driver.ExecuteNonQueryAsync(
                "UPDATE devices SET active = @active, lastfailure = @reason, lastfailureutc = @when, lastupdateutc = @when WHERE id = @id",
                new Dictionary<string, object?> { { "@active", false }, { "@reason", reason }, { "@when", Driver.ToDbDate(whenUtc) }, { "@id", id } }, token).ConfigureAwait(false);
            return changed > 0;
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "devices";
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
        protected override string GetId(RelayDevice record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(RelayDevice record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, RelayDevice record)
        {
            spec.Add("@id", record.Id)
                .Add("@serverid", record.ServerId)
                .Add("@platform", record.Platform.ToString())
                .Add("@tokenencrypted", record.TokenEncrypted)
                .Add("@tokenhash", record.TokenHash)
                .Add("@lastpushutc", Driver.ToDbDate(record.LastPushUtc))
                .Add("@lastfailureutc", Driver.ToDbDate(record.LastFailureUtc))
                .Add("@lastfailure", record.LastFailure)
                .Add("@active", record.Active)
                .Add("@createdutc", Driver.ToDbDate(record.CreatedUtc))
                .Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override RelayDevice FromRow(DataRow row)
        {
            return new RelayDevice
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                ServerId = RowReader.GetString(row, "serverid") ?? String.Empty,
                Platform = RowReader.GetEnum<PlatformEnum>(row, "platform", PlatformEnum.Ios),
                TokenEncrypted = RowReader.GetString(row, "tokenencrypted") ?? String.Empty,
                TokenHash = RowReader.GetString(row, "tokenhash") ?? String.Empty,
                LastPushUtc = RowReader.GetDate(row, "lastpushutc"),
                LastFailureUtc = RowReader.GetDate(row, "lastfailureutc"),
                LastFailure = RowReader.GetString(row, "lastfailure"),
                Active = RowReader.GetBoolean(row, "active"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, DeviceQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.ServerId)) where.Add("serverid = @f_serverid", "@f_serverid", query.ServerId);
            if (query.Platform != null) where.Add("platform = @f_platform", "@f_platform", query.Platform.Value.ToString());
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
        }

        #endregion
    }
}
