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
    /// Storage methods for clips, shared by every provider.
    /// </summary>
    public abstract class ClipMethodsBase : EntityMethodsBase<Clip, ClipQuery>, IClipMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "cameraid", "cameraname", "name", "startutc", "endutc", "durationms", "sizebytes",
            "status", "statusmessage", "filepath", "createdby", "sharetoken", "sharedutc", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "cameraname" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected ClipMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task RenameAsync(string id, string name, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE clips SET name = @name, lastupdateutc = @now WHERE id = @id",
                new Dictionary<string, object?> { { "@id", id }, { "@name", name }, { "@now", Driver.ToDbDate(DateTime.UtcNow) } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task ShareAsync(string id, string? shareToken, CancellationToken token = default)
        {
            DateTime now = DateTime.UtcNow;
            await Driver.ExecuteNonQueryAsync("UPDATE clips SET sharetoken = @sharetoken, sharedutc = @sharedutc, lastupdateutc = @now WHERE id = @id",
                new Dictionary<string, object?>
                {
                    { "@id", id },
                    { "@sharetoken", shareToken },
                    { "@sharedutc", shareToken == null ? null : Driver.ToDbDate(now) },
                    { "@now", Driver.ToDbDate(now) }
                }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<Clip?> ReadByShareTokenAsync(string shareToken, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(shareToken)) return null;
            SqlWhere where = new SqlWhere();
            where.Add("sharetoken = @sharetoken", "@sharetoken", shareToken);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<long> TotalBytesAsync(CancellationToken token = default)
        {
            object? total = await Driver.ExecuteScalarAsync("SELECT SUM(sizebytes) FROM clips", null, token).ConfigureAwait(false);
            return total == null || total is DBNull ? 0 : Convert.ToInt64(total);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "clips";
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
        protected override string GetId(Clip record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(Clip record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, Clip record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@cameraid", record.CameraId);
            spec.Add("@cameraname", record.CameraName);
            spec.Add("@name", record.Name);
            spec.Add("@startutc", Driver.ToDbDate(record.StartUtc));
            spec.Add("@endutc", Driver.ToDbDate(record.EndUtc));
            spec.Add("@durationms", record.DurationMs);
            spec.Add("@sizebytes", record.SizeBytes);
            spec.Add("@status", record.Status.ToString());
            spec.Add("@statusmessage", record.StatusMessage);
            spec.Add("@filepath", record.FilePath);
            spec.Add("@createdby", record.CreatedBy);
            spec.Add("@sharetoken", record.ShareToken);
            spec.Add("@sharedutc", record.SharedUtc == null ? null : Driver.ToDbDate(record.SharedUtc.Value));
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override Clip FromRow(DataRow row)
        {
            return new Clip
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                CameraId = RowReader.GetString(row, "cameraid") ?? String.Empty,
                CameraName = RowReader.GetString(row, "cameraname") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? String.Empty,
                StartUtc = RowReader.GetDate(row, "startutc") ?? DateTime.UtcNow,
                EndUtc = RowReader.GetDate(row, "endutc") ?? DateTime.UtcNow,
                DurationMs = RowReader.GetInt64(row, "durationms"),
                SizeBytes = RowReader.GetInt64(row, "sizebytes"),
                Status = RowReader.GetEnum<ClipStatusEnum>(row, "status", ClipStatusEnum.Failed),
                StatusMessage = RowReader.GetString(row, "statusmessage"),
                FilePath = RowReader.GetString(row, "filepath"),
                CreatedBy = RowReader.GetString(row, "createdby"),
                ShareToken = RowReader.GetString(row, "sharetoken"),
                SharedUtc = RowReader.GetDate(row, "sharedutc"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, ClipQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.CameraId)) where.Add("cameraid = @f_cameraid", "@f_cameraid", query.CameraId);
            if (query.Status != null) where.Add("status = @f_status", "@f_status", query.Status.Value.ToString());
        }

        #endregion
    }
}
