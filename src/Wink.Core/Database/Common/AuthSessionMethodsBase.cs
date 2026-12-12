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
    /// Storage methods for sessions, shared by every provider.
    /// </summary>
    public abstract class AuthSessionMethodsBase : EntityMethodsBase<AuthSession, AuthSessionQuery>, IAuthSessionMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "userid", "credentialid", "principaltype", "scheme", "sourceip", "useragent",
            "expiresutc", "lastusedutc", "revokedutc", "revocationreason", "active", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "sourceip", "useragent" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected AuthSessionMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task SetLastUsedAsync(string id, DateTime lastUsedUtc, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE authsessions SET lastusedutc = @at WHERE id = @id",
                new Dictionary<string, object?> { { "@id", id }, { "@at", Driver.ToDbDate(lastUsedUtc) } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task RevokeAsync(string id, string reason, CancellationToken token = default)
        {
            await RevokeWhereAsync("id = @key", id, reason, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task RevokeForUserAsync(string userId, string reason, CancellationToken token = default)
        {
            await RevokeWhereAsync("userid = @key", userId, reason, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime expiredBeforeUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("DELETE FROM authsessions WHERE expiresutc < @cutoff",
                new Dictionary<string, object?> { { "@cutoff", Driver.ToDbDate(expiredBeforeUtc) } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "authsessions";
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
        protected override string GetId(AuthSession record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(AuthSession record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, AuthSession record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@userid", record.UserId);
            spec.Add("@credentialid", record.CredentialId);
            spec.Add("@principaltype", record.PrincipalType.ToString());
            spec.Add("@scheme", record.Scheme.ToString());
            spec.Add("@sourceip", record.SourceIp);
            spec.Add("@useragent", record.UserAgent);
            spec.Add("@expiresutc", Driver.ToDbDate(record.ExpiresUtc));
            spec.Add("@lastusedutc", Driver.ToDbDate(record.LastUsedUtc));
            spec.Add("@revokedutc", Driver.ToDbDate(record.RevokedUtc));
            spec.Add("@revocationreason", record.RevocationReason);
            spec.Add("@active", record.Active);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override AuthSession FromRow(DataRow row)
        {
            return new AuthSession
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                UserId = RowReader.GetString(row, "userid") ?? String.Empty,
                CredentialId = RowReader.GetString(row, "credentialid"),
                PrincipalType = RowReader.GetEnum<PrincipalTypeEnum>(row, "principaltype", PrincipalTypeEnum.User),
                Scheme = RowReader.GetEnum<AuthSchemeEnum>(row, "scheme", AuthSchemeEnum.Password),
                SourceIp = RowReader.GetString(row, "sourceip"),
                UserAgent = RowReader.GetString(row, "useragent"),
                ExpiresUtc = RowReader.GetDate(row, "expiresutc") ?? DateTime.UtcNow,
                LastUsedUtc = RowReader.GetDate(row, "lastusedutc"),
                RevokedUtc = RowReader.GetDate(row, "revokedutc"),
                RevocationReason = RowReader.GetString(row, "revocationreason"),
                Active = RowReader.GetBoolean(row, "active"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, AuthSessionQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.UserId)) where.Add("userid = @f_userid", "@f_userid", query.UserId);
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
        }

        #endregion

        #region Private-Methods

        private async Task RevokeWhereAsync(string condition, string key, string reason, CancellationToken token)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE authsessions SET active = @inactive, revokedutc = @now, lastupdateutc = @now, revocationreason = @reason WHERE revokedutc IS NULL AND " + condition,
                new Dictionary<string, object?> { { "@key", key }, { "@inactive", false }, { "@now", Driver.ToDbDate(DateTime.UtcNow) }, { "@reason", reason } }, token).ConfigureAwait(false);
        }

        #endregion
    }
}
