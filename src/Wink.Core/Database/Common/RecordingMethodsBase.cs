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
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for recordings, shared by every provider.
    /// </summary>
    public abstract class RecordingMethodsBase : EntityMethodsBase<Recording, RecordingQuery>, IRecordingMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "cameraid", "startutc", "endutc", "durationms", "sizebytes", "filepath",
            "hasmotion", "motionwatched", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "cameraid" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected RecordingMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<long> TotalBytesAsync(CancellationToken token = default)
        {
            SqlWhere where = new SqlWhere();
            object? total = await Driver.ExecuteScalarAsync("SELECT SUM(sizebytes) FROM recordings" + where.ToSql(), where.Parameters, token).ConfigureAwait(false);
            return total == null || total is DBNull ? 0 : Convert.ToInt64(total);
        }

        /// <inheritdoc />
        public async Task<RecordingIntake> IntakeAsync(DateTime fromUtc, CancellationToken token = default)
        {
            DataTable table = await Driver.ExecuteQueryAsync("SELECT SUM(sizebytes) AS total, MIN(startutc) AS oldest, MAX(endutc) AS newest FROM recordings WHERE startutc >= @from",
                new Dictionary<string, object?> { { "@from", Driver.ToDbDate(fromUtc) } }, token).ConfigureAwait(false);
            RecordingIntake intake = new RecordingIntake();
            if (table.Rows.Count < 1) return intake;
            intake.Bytes = RowReader.GetNullableInt64(table.Rows[0], "total") ?? 0;
            intake.FirstStartUtc = RowReader.GetDate(table.Rows[0], "oldest");
            intake.LastEndUtc = RowReader.GetDate(table.Rows[0], "newest");
            return intake;
        }

        /// <inheritdoc />
        public async Task<List<CameraIntake>> IntakeByCameraAsync(DateTime fromUtc, CancellationToken token = default)
        {
            DataTable table = await Driver.ExecuteQueryAsync(
                "SELECT cameraid, SUM(sizebytes) AS total, SUM(CASE WHEN hasmotion = @motion THEN sizebytes ELSE 0 END) AS motionbytes, MIN(startutc) AS oldest, "
                + "MAX(endutc) AS newest FROM recordings WHERE startutc >= @from GROUP BY cameraid",
                new Dictionary<string, object?> { { "@from", Driver.ToDbDate(fromUtc) }, { "@motion", true } }, token).ConfigureAwait(false);
            List<CameraIntake> found = new List<CameraIntake>();
            foreach (DataRow row in table.Rows)
            {
                found.Add(new CameraIntake
                {
                    CameraId = RowReader.GetString(row, "cameraid") ?? String.Empty,
                    Bytes = RowReader.GetNullableInt64(row, "total") ?? 0,
                    MotionBytes = RowReader.GetNullableInt64(row, "motionbytes") ?? 0,
                    FirstStartUtc = RowReader.GetDate(row, "oldest"),
                    LastEndUtc = RowReader.GetDate(row, "newest")
                });
            }

            return found;
        }

        /// <inheritdoc />
        public async Task<int> MarkMotionAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) throw new ArgumentNullException(nameof(cameraId));
            return await Driver.ExecuteNonQueryAsync("UPDATE recordings SET hasmotion = @motion WHERE cameraid = @cameraid AND startutc < @to AND endutc > @from AND hasmotion = @none",
                new Dictionary<string, object?>
                {
                    { "@motion", true }, { "@none", false }, { "@cameraid", cameraId }, { "@from", Driver.ToDbDate(fromUtc) }, { "@to", Driver.ToDbDate(toUtc) }
                }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<List<Recording>> ReadRangeAsync(string cameraId, DateTime fromUtc, DateTime toUtc, int limit, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) throw new ArgumentNullException(nameof(cameraId));

            DataTable table = await Driver.ExecuteQueryAsync(
                "SELECT " + String.Join(", ", _Columns) + " FROM recordings WHERE cameraid = @cameraid AND startutc < @to AND endutc > @from ORDER BY startutc ASC, id ASC" + Driver.PageClause("@skip", "@take"),
                new Dictionary<string, object?> { { "@cameraid", cameraId }, { "@from", Driver.ToDbDate(fromUtc) }, { "@to", Driver.ToDbDate(toUtc) }, { "@skip", 0 }, { "@take", limit } }, token).ConfigureAwait(false);

            List<Recording> found = new List<Recording>();
            foreach (DataRow row in table.Rows) found.Add(FromRow(row));
            return found;
        }

        /// <inheritdoc />
        public async Task<TimeSpanRange?> ExtentAsync(string cameraId, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) throw new ArgumentNullException(nameof(cameraId));

            DataTable table = await Driver.ExecuteQueryAsync("SELECT MIN(startutc) AS oldest, MAX(endutc) AS newest FROM recordings WHERE cameraid = @cameraid",
                new Dictionary<string, object?> { { "@cameraid", cameraId } }, token).ConfigureAwait(false);
            DateTime? oldest = table.Rows.Count < 1 ? null : RowReader.GetDate(table.Rows[0], "oldest");
            DateTime? newest = oldest == null ? null : RowReader.GetDate(table.Rows[0], "newest");
            return oldest == null || newest == null ? null : new TimeSpanRange { StartUtc = oldest.Value, EndUtc = newest.Value };
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "recordings";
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
        protected override string GetId(Recording record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(Recording record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, Recording record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@cameraid", record.CameraId);
            spec.Add("@startutc", Driver.ToDbDate(record.StartUtc));
            spec.Add("@endutc", Driver.ToDbDate(record.EndUtc));
            spec.Add("@durationms", record.DurationMs);
            spec.Add("@sizebytes", record.SizeBytes);
            spec.Add("@filepath", record.FilePath);
            spec.Add("@hasmotion", record.HasMotion);
            spec.Add("@motionwatched", record.MotionWatched);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override Recording FromRow(DataRow row)
        {
            return new Recording
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                CameraId = RowReader.GetString(row, "cameraid") ?? String.Empty,
                StartUtc = RowReader.GetDate(row, "startutc") ?? DateTime.UtcNow,
                EndUtc = RowReader.GetDate(row, "endutc") ?? DateTime.UtcNow,
                DurationMs = RowReader.GetInt64(row, "durationms"),
                SizeBytes = RowReader.GetInt64(row, "sizebytes"),
                FilePath = RowReader.GetString(row, "filepath"),
                HasMotion = RowReader.GetBoolean(row, "hasmotion"),
                MotionWatched = RowReader.GetBoolean(row, "motionwatched"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, RecordingQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.CameraId)) where.Add("cameraid = @f_cameraid", "@f_cameraid", query.CameraId);
            if (query.HasMotion != null) where.Add("hasmotion = @f_hasmotion", "@f_hasmotion", query.HasMotion.Value);
            if (query.MotionWatched != null) where.Add("motionwatched = @f_motionwatched", "@f_motionwatched", query.MotionWatched.Value);
            if (query.FromUtc != null) where.Add("endutc >= @f_fromutc", "@f_fromutc", Driver.ToDbDate(query.FromUtc.Value));
            if (query.ToUtc != null) where.Add("startutc < @f_toutc", "@f_toutc", Driver.ToDbDate(query.ToUtc.Value));
        }

        #endregion
    }
}
