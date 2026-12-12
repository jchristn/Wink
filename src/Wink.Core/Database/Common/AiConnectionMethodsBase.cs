namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Serialization;

    /// <summary>
    /// Storage methods for AI connections, shared by every provider.
    /// </summary>
    public abstract class AiConnectionMethodsBase : EntityMethodsBase<AiConnection, AiConnectionQuery>, IAiConnectionMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "name", "kind", "provider", "model", "active", "fields", "secretsencrypted",
            "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "model" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected AiConnectionMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "aiconnections";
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
        protected override string GetId(AiConnection record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(AiConnection record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, AiConnection record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@name", record.Name);
            spec.Add("@kind", record.Kind.ToString());
            spec.Add("@provider", record.Provider.ToString());
            spec.Add("@model", record.Model);
            spec.Add("@active", record.Active);
            spec.Add("@fields", WinkSerializer.Serialize(record.Fields, false));
            spec.Add("@secretsencrypted", record.SecretsEncrypted);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override AiConnection FromRow(DataRow row)
        {
            return new AiConnection
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? String.Empty,
                Kind = RowReader.GetEnum<AiConnectionKindEnum>(row, "kind", AiConnectionKindEnum.Endpoint),
                Provider = RowReader.GetEnum<AiProviderEnum>(row, "provider", AiProviderEnum.Ollama),
                Model = RowReader.GetString(row, "model"),
                Active = RowReader.GetBoolean(row, "active"),
                Fields = Parse(RowReader.GetString(row, "fields")),
                SecretsEncrypted = RowReader.GetString(row, "secretsencrypted"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, AiConnectionQuery query)
        {
            if (query.Kind != null) where.Add("kind = @f_kind", "@f_kind", query.Kind.Value.ToString());
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
        }

        #endregion

        #region Private-Methods

        private static Dictionary<string, string> Parse(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) return new Dictionary<string, string>(StringComparer.Ordinal);
            return WinkSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }

        #endregion
    }
}
