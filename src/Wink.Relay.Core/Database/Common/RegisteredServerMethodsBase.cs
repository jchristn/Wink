namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for registered servers.
    /// </summary>
    public abstract class RegisteredServerMethodsBase : EntityMethodsBase<RegisteredServer, ServerQuery>, IRegisteredServerMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "accesskey", "secretencrypted", "secretlastfour", "previoussecretencrypted", "previoussecretexpiresutc", "name", "version",
            "sourceip", "lastusedutc", "lastsourceip", "active", "disabledreason", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name" };
        private static readonly string[] _Cascade = new string[] { "DELETE FROM devices WHERE serverid = @id" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected RegisteredServerMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<RegisteredServer?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(accessKey)) return null;
            SqlWhere where = new SqlWhere();
            where.Add("accesskey = @accesskey", "@accesskey", accessKey);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetLastUsedAsync(string id, DateTime usedUtc, string? sourceIp, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE servers SET lastusedutc = @used, lastsourceip = @ip WHERE id = @id",
                new Dictionary<string, object?> { { "@used", Driver.ToDbDate(usedUtc) }, { "@ip", sourceIp }, { "@id", id } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "servers";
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
        protected override string? NameColumn
        {
            get
            {
                return "name";
            }
        }

        /// <inheritdoc />
        protected override string[] CascadeStatements
        {
            get
            {
                return _Cascade;
            }
        }

        /// <inheritdoc />
        protected override string GetId(RegisteredServer record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(RegisteredServer record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, RegisteredServer record)
        {
            spec.Add("@id", record.Id)
                .Add("@accesskey", record.AccessKey)
                .Add("@secretencrypted", record.SecretEncrypted)
                .Add("@secretlastfour", record.SecretLastFour)
                .Add("@previoussecretencrypted", record.PreviousSecretEncrypted)
                .Add("@previoussecretexpiresutc", Driver.ToDbDate(record.PreviousSecretExpiresUtc))
                .Add("@name", record.Name)
                .Add("@version", record.Version)
                .Add("@sourceip", record.SourceIp)
                .Add("@lastusedutc", Driver.ToDbDate(record.LastUsedUtc))
                .Add("@lastsourceip", record.LastSourceIp)
                .Add("@active", record.Active)
                .Add("@disabledreason", record.DisabledReason)
                .Add("@createdutc", Driver.ToDbDate(record.CreatedUtc))
                .Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override RegisteredServer FromRow(DataRow row)
        {
            return new RegisteredServer
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                AccessKey = RowReader.GetString(row, "accesskey") ?? String.Empty,
                SecretEncrypted = RowReader.GetString(row, "secretencrypted"),
                SecretLastFour = RowReader.GetString(row, "secretlastfour"),
                PreviousSecretEncrypted = RowReader.GetString(row, "previoussecretencrypted"),
                PreviousSecretExpiresUtc = RowReader.GetDate(row, "previoussecretexpiresutc"),
                Name = RowReader.GetString(row, "name") ?? String.Empty,
                Version = RowReader.GetString(row, "version"),
                SourceIp = RowReader.GetString(row, "sourceip"),
                LastUsedUtc = RowReader.GetDate(row, "lastusedutc"),
                LastSourceIp = RowReader.GetString(row, "lastsourceip"),
                Active = RowReader.GetBoolean(row, "active"),
                DisabledReason = RowReader.GetString(row, "disabledreason"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, ServerQuery query)
        {
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
        }

        #endregion
    }
}
