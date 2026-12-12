namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for events, shared by every provider.
    /// </summary>
    public abstract class CameraEventMethodsBase : EntityMethodsBase<CameraEvent, CameraEventQuery>, ICameraEventMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "cameraid", "eventtype", "startutc", "endutc", "score", "message",
            "snapshotpath", "summary", "acknowledged", "acknowledgedutc", "acknowledgedby", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "message", "summary" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected CameraEventMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<bool> HasMotionAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            object? count = await Driver.ExecuteScalarAsync(
                "SELECT COUNT(*) FROM cameraevents WHERE cameraid = @cameraid AND eventtype = @type AND startutc < @to AND (endutc IS NULL OR endutc >= @from)",
                new Dictionary<string, object?>
                {
                    { "@cameraid", cameraId },
                    { "@type", CameraEventTypeEnum.Motion.ToString() },
                    { "@from", Driver.ToDbDate(fromUtc) },
                    { "@to", Driver.ToDbDate(toUtc) }
                }, token).ConfigureAwait(false);
            return count != null && Convert.ToInt64(count) > 0;
        }

        /// <inheritdoc />
        public async Task SetEndAsync(string id, DateTime? endUtc, double score, CancellationToken token = default)
        {
            await SetAsync(id, "endutc = @a, score = @b", Driver.ToDbDate(endUtc), score, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetSnapshotAsync(string id, string path, CancellationToken token = default)
        {
            await SetAsync(id, "snapshotpath = @a", path, null, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetSummaryAsync(string id, string summary, CancellationToken token = default)
        {
            await SetAsync(id, "summary = @a", summary, null, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetAcknowledgedAsync(string id, bool acknowledged, string? by, CancellationToken token = default)
        {
            DateTime now = DateTime.UtcNow;
            await Driver.ExecuteNonQueryAsync("UPDATE cameraevents SET acknowledged = @value, acknowledgedby = @by, acknowledgedutc = @at, lastupdateutc = @now WHERE id = @id",
                new Dictionary<string, object?>
                {
                    { "@id", id },
                    { "@value", acknowledged },
                    { "@by", acknowledged ? by : null },
                    { "@at", acknowledged ? Driver.ToDbDate(now) : null },
                    { "@now", Driver.ToDbDate(now) }
                }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<int> CloseOpenAsync(DateTime endUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("UPDATE cameraevents SET endutc = @end WHERE endutc IS NULL AND eventtype = @type",
                new Dictionary<string, object?> { { "@end", Driver.ToDbDate(endUtc) }, { "@type", CameraEventTypeEnum.Motion.ToString() } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<EventSummary> SummarizeAsync(CameraEventQuery query, int bucketMinutes, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            TimeSeriesRange range = new TimeSeriesRange(query.FromUtc, query.ToUtc, bucketMinutes);
            query.FromUtc = range.FromUtc;
            query.ToUtc = range.ToUtc;
            SqlWhere where = BuildWhere(query);
            DataTable table = await Driver.ExecuteQueryAsync("SELECT startutc, eventtype FROM cameraevents" + where.ToSql(), where.Parameters, token).ConfigureAwait(false);

            EventSummary summary = new EventSummary { BucketMinutes = range.BucketMinutes };
            for (int i = 0; i < range.BucketCount; i++)
            {
                summary.Buckets.Add(new EventSummaryBucket { BucketStartUtc = range.StartOf(i), BucketEndUtc = range.StartOf(i + 1) });
            }

            foreach (DataRow row in table.Rows)
            {
                int index = range.IndexOf(RowReader.GetDate(row, "startutc"));
                if (index < 0) continue;
                bool motion = RowReader.GetEnum<CameraEventTypeEnum>(row, "eventtype", CameraEventTypeEnum.Motion) == CameraEventTypeEnum.Motion;
                if (motion) summary.Buckets[index].MotionCount++;
                else summary.Buckets[index].StatusCount++;
                if (motion) summary.TotalMotion++;
                else summary.TotalStatus++;
            }

            return summary;
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "cameraevents";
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
        protected override string GetId(CameraEvent record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(CameraEvent record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, CameraEvent record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@cameraid", record.CameraId);
            spec.Add("@eventtype", record.EventType.ToString());
            spec.Add("@startutc", Driver.ToDbDate(record.StartUtc));
            spec.Add("@endutc", Driver.ToDbDate(record.EndUtc));
            spec.Add("@score", record.Score);
            spec.Add("@message", record.Message);
            spec.Add("@snapshotpath", record.SnapshotPath);
            spec.Add("@summary", record.Summary);
            spec.Add("@acknowledged", record.Acknowledged);
            spec.Add("@acknowledgedutc", Driver.ToDbDate(record.AcknowledgedUtc));
            spec.Add("@acknowledgedby", record.AcknowledgedBy);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override CameraEvent FromRow(DataRow row)
        {
            return new CameraEvent
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                CameraId = RowReader.GetString(row, "cameraid") ?? String.Empty,
                EventType = RowReader.GetEnum<CameraEventTypeEnum>(row, "eventtype", CameraEventTypeEnum.Motion),
                StartUtc = RowReader.GetDate(row, "startutc") ?? DateTime.UtcNow,
                EndUtc = RowReader.GetDate(row, "endutc"),
                Score = RowReader.GetDouble(row, "score"),
                Message = RowReader.GetString(row, "message"),
                SnapshotPath = RowReader.GetString(row, "snapshotpath"),
                Summary = RowReader.GetString(row, "summary"),
                Acknowledged = RowReader.GetBoolean(row, "acknowledged"),
                AcknowledgedUtc = RowReader.GetDate(row, "acknowledgedutc"),
                AcknowledgedBy = RowReader.GetString(row, "acknowledgedby"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, CameraEventQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.CameraId)) where.Add("cameraid = @f_cameraid", "@f_cameraid", query.CameraId);
            if (query.EventType != null) where.Add("eventtype = @f_eventtype", "@f_eventtype", query.EventType.Value.ToString());
            if (query.Acknowledged != null) where.Add("acknowledged = @f_acknowledged", "@f_acknowledged", query.Acknowledged.Value);
            if (query.FromUtc != null) where.Add("startutc >= @f_fromutc", "@f_fromutc", Driver.ToDbDate(query.FromUtc.Value));
            if (query.ToUtc != null) where.Add("startutc < @f_toutc", "@f_toutc", Driver.ToDbDate(query.ToUtc.Value));
        }

        #endregion

        #region Private-Methods

        private async Task SetAsync(string id, string assignments, object? a, object? b, CancellationToken token)
        {
            Dictionary<string, object?> parameters = new Dictionary<string, object?> { { "@id", id }, { "@a", a }, { "@now", Driver.ToDbDate(DateTime.UtcNow) } };
            if (assignments.Contains("@b")) parameters["@b"] = b;
            await Driver.ExecuteNonQueryAsync("UPDATE cameraevents SET " + assignments + ", lastupdateutc = @now WHERE id = @id", parameters, token).ConfigureAwait(false);
        }

        #endregion
    }
}
