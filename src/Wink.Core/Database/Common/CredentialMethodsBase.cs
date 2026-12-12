namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for credentials, shared by every provider.
    /// </summary>
    public abstract class CredentialMethodsBase : EntityMethodsBase<Credential, CredentialQuery>, ICredentialMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "userid", "name", "accesskey", "secrethash", "secretlastfour", "expiresutc",
            "lastusedutc", "active", "isprotected", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "accesskey" };

        private static readonly string[] _CascadeStatements = new string[]
        {
            "DELETE FROM authsessions WHERE credentialid = @id"
        };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected CredentialMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(accessKey)) throw new ArgumentNullException(nameof(accessKey));
            SqlWhere where = new SqlWhere();
            where.Add("accesskey = @accesskey", "@accesskey", accessKey);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetLastUsedAsync(string id, DateTime lastUsedUtc, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE credentials SET lastusedutc = @at WHERE id = @id",
                new Dictionary<string, object?> { { "@id", id }, { "@at", Driver.ToDbDate(lastUsedUtc) } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "credentials";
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
                return _CascadeStatements;
            }
        }

        /// <inheritdoc />
        protected override string GetId(Credential record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(Credential record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, Credential record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@userid", record.UserId);
            spec.Add("@name", record.Name);
            spec.Add("@accesskey", record.AccessKey);
            spec.Add("@secrethash", record.SecretHash);
            spec.Add("@secretlastfour", record.SecretLastFour);
            spec.Add("@expiresutc", Driver.ToDbDate(record.ExpiresUtc));
            spec.Add("@lastusedutc", Driver.ToDbDate(record.LastUsedUtc));
            spec.Add("@active", record.Active);
            spec.Add("@isprotected", record.IsProtected);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override Credential FromRow(DataRow row)
        {
            return new Credential
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                UserId = RowReader.GetString(row, "userid") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? String.Empty,
                AccessKey = RowReader.GetString(row, "accesskey") ?? String.Empty,
                SecretHash = RowReader.GetString(row, "secrethash"),
                SecretLastFour = RowReader.GetString(row, "secretlastfour"),
                ExpiresUtc = RowReader.GetDate(row, "expiresutc"),
                LastUsedUtc = RowReader.GetDate(row, "lastusedutc"),
                Active = RowReader.GetBoolean(row, "active"),
                IsProtected = RowReader.GetBoolean(row, "isprotected"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, CredentialQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.UserId)) where.Add("userid = @f_userid", "@f_userid", query.UserId);
        }

        #endregion
    }
}
