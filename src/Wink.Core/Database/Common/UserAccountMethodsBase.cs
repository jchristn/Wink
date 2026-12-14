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
    /// Storage methods for users, shared by every provider.
    /// </summary>
    public abstract class UserAccountMethodsBase : EntityMethodsBase<UserAccount, UserAccountQuery>, IUserAccountMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "email", "firstname", "lastname", "passwordhash", "passwordisdefault",
            "active", "isprotected", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "email", "firstname", "lastname" };

        private static readonly string[] _CascadeStatements = new string[]
        {
            "DELETE FROM authsessions WHERE userid = @id",
            "DELETE FROM credentials WHERE userid = @id",
            "DELETE FROM notificationdevicecameras WHERE deviceid IN (SELECT id FROM notificationdevices WHERE userid = @id)",
            "DELETE FROM notificationdevices WHERE userid = @id"
        };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected UserAccountMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<UserAccount?> ReadByEmailAsync(string email, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(email)) throw new ArgumentNullException(nameof(email));
            SqlWhere where = new SqlWhere();
            where.Add("email = @email", "@email", email.Trim().ToLowerInvariant());
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "users";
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
                return "email";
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
        protected override string GetId(UserAccount record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(UserAccount record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, UserAccount record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@email", record.Email);
            spec.Add("@firstname", record.FirstName);
            spec.Add("@lastname", record.LastName);
            spec.Add("@passwordhash", record.PasswordHash);
            spec.Add("@passwordisdefault", record.PasswordIsDefault);
            spec.Add("@active", record.Active);
            spec.Add("@isprotected", record.IsProtected);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override UserAccount FromRow(DataRow row)
        {
            return new UserAccount
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                Email = RowReader.GetString(row, "email") ?? String.Empty,
                FirstName = RowReader.GetString(row, "firstname"),
                LastName = RowReader.GetString(row, "lastname"),
                PasswordHash = RowReader.GetString(row, "passwordhash"),
                PasswordIsDefault = RowReader.GetBoolean(row, "passwordisdefault"),
                Active = RowReader.GetBoolean(row, "active"),
                IsProtected = RowReader.GetBoolean(row, "isprotected"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, UserAccountQuery query)
        {
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
        }

        #endregion
    }
}
