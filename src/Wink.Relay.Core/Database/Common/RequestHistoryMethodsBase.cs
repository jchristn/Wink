namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Helpers;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Storage methods for request history, shared by every provider.
    /// </summary>
    public abstract class RequestHistoryMethodsBase : EntityMethodsBase<RequestHistoryEntry, RequestHistoryQuery>, IRequestHistoryMethods
    {
        #region Private-Members

        private const string DirectionRequest = "Request";
        private const string DirectionResponse = "Response";

        private static readonly string[] _ListColumns = new string[]
        {
            "id", "requestid", "principalid", "principalname", "method", "path", "url", "statuscode", "success", "durationms", "sourceip",
            "requestcontenttype", "responsecontenttype", "requestbodybytes", "requestbodytruncated", "responsebodybytes", "responsebodytruncated", "createdutc", "completedutc"
        };

        private static readonly string[] _Columns = _ListColumns.Concat(new string[] { "requestbody", "responsebody" }).ToArray();
        private static readonly string[] _SearchColumns = new string[] { "path", "principalname" };
        private static readonly string[] _CascadeStatements = new string[] { "DELETE FROM requesthistoryheaders WHERE entryid = @id" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected RequestHistoryMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override async Task<RequestHistoryEntry> CreateAsync(RequestHistoryEntry record, CancellationToken token = default)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            DbCommandSpec insert = new DbCommandSpec("INSERT INTO requesthistory (" + String.Join(", ", _Columns) + ") VALUES (" + String.Join(", ", _Columns.Select(c => "@" + c)) + ")");
            Bind(insert, record);
            List<DbCommandSpec> specs = new List<DbCommandSpec> { insert };
            AddHeaderInserts(specs, record.Id, DirectionRequest, record.RequestHeaders);
            AddHeaderInserts(specs, record.Id, DirectionResponse, record.ResponseHeaders);
            await Driver.ExecuteTransactionAsync(specs, token).ConfigureAwait(false);
            return record;
        }

        /// <inheritdoc />
        public override async Task<RequestHistoryEntry?> ReadAsync(string id, CancellationToken token = default)
        {
            RequestHistoryEntry? entry = await base.ReadAsync(id, token).ConfigureAwait(false);
            if (entry == null) return null;

            entry.RequestHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            entry.ResponseHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            DataTable headers = await Driver.ExecuteQueryAsync(
                "SELECT direction, name, value FROM requesthistoryheaders WHERE entryid = @id ORDER BY ordinal",
                new Dictionary<string, object?> { { "@id", id } }, token).ConfigureAwait(false);
            foreach (DataRow row in headers.Rows)
            {
                Dictionary<string, string> target = RowReader.GetString(row, "direction") == DirectionResponse ? entry.ResponseHeaders : entry.RequestHeaders;
                target[RowReader.GetString(row, "name") ?? String.Empty] = RowReader.GetString(row, "value") ?? String.Empty;
            }

            return entry;
        }

        /// <inheritdoc />
        public async Task<RequestHistorySummary> SummarizeAsync(RequestHistoryQuery query, int bucketMinutes, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            TimeSeriesRange range = new TimeSeriesRange(query.FromUtc, query.ToUtc, bucketMinutes);
            query.FromUtc = range.FromUtc;
            query.ToUtc = range.ToUtc;
            SqlWhere where = BuildWhere(query);
            DataTable table = await Driver.ExecuteQueryAsync("SELECT createdutc, success, durationms FROM requesthistory" + where.ToSql(), where.Parameters, token).ConfigureAwait(false);

            RequestHistorySummary summary = new RequestHistorySummary { BucketMinutes = range.BucketMinutes };
            double[] durations = new double[range.BucketCount];
            for (int i = 0; i < range.BucketCount; i++)
            {
                summary.Buckets.Add(new RequestHistorySummaryBucket { BucketStartUtc = range.StartOf(i), BucketEndUtc = range.StartOf(i + 1) });
            }

            foreach (DataRow row in table.Rows)
            {
                int index = range.IndexOf(RowReader.GetDate(row, "createdutc"));
                if (index < 0) continue;
                if (RowReader.GetBoolean(row, "success")) summary.Buckets[index].SuccessCount++;
                else summary.Buckets[index].FailureCount++;
                durations[index] += RowReader.GetDouble(row, "durationms");
            }

            for (int i = 0; i < range.BucketCount; i++)
            {
                RequestHistorySummaryBucket bucket = summary.Buckets[i];
                long count = bucket.SuccessCount + bucket.FailureCount;
                bucket.AverageDurationMs = count > 0 ? Math.Round(durations[i] / count, 2) : 0;
                summary.TotalSuccess += bucket.SuccessCount;
                summary.TotalFailure += bucket.FailureCount;
            }

            summary.TotalCount = summary.TotalSuccess + summary.TotalFailure;
            summary.AverageDurationMs = summary.TotalCount > 0 ? Math.Round(durations.Sum() / summary.TotalCount, 2) : 0;
            return summary;
        }

        /// <inheritdoc />
        public async Task<int> DeleteManyAsync(RequestHistoryQuery query, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            return await DeleteWhereAsync(BuildWhere(query), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default)
        {
            SqlWhere where = new SqlWhere();
            where.Add("createdutc < @cutoff", "@cutoff", Driver.ToDbDate(createdBeforeUtc));
            return await DeleteWhereAsync(where, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "requesthistory";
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
        protected override string[] ListColumns
        {
            get
            {
                return _ListColumns;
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
        protected override string[] CascadeStatements
        {
            get
            {
                return _CascadeStatements;
            }
        }

        /// <inheritdoc />
        protected override string GetId(RequestHistoryEntry record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(RequestHistoryEntry record)
        {
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, RequestHistoryEntry record)
        {
            spec.Add("@id", record.Id)
                .Add("@requestid", record.RequestId)
                .Add("@principalid", record.PrincipalId)
                .Add("@principalname", record.PrincipalName)
                .Add("@method", record.Method.ToUpperInvariant())
                .Add("@path", record.Path)
                .Add("@url", record.Url)
                .Add("@statuscode", record.StatusCode)
                .Add("@success", record.Success)
                .Add("@durationms", record.DurationMs)
                .Add("@sourceip", record.SourceIp)
                .Add("@requestcontenttype", record.RequestContentType)
                .Add("@responsecontenttype", record.ResponseContentType)
                .Add("@requestbody", record.RequestBody)
                .Add("@requestbodybytes", record.RequestBodyBytes)
                .Add("@requestbodytruncated", record.RequestBodyTruncated)
                .Add("@responsebody", record.ResponseBody)
                .Add("@responsebodybytes", record.ResponseBodyBytes)
                .Add("@responsebodytruncated", record.ResponseBodyTruncated)
                .Add("@createdutc", Driver.ToDbDate(record.CreatedUtc))
                .Add("@completedutc", Driver.ToDbDate(record.CompletedUtc));
        }

        /// <inheritdoc />
        protected override RequestHistoryEntry FromRow(DataRow row)
        {
            bool withBodies = row.Table.Columns.Contains("requestbody");
            return new RequestHistoryEntry
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                RequestId = RowReader.GetString(row, "requestid"),
                PrincipalId = RowReader.GetString(row, "principalid"),
                PrincipalName = RowReader.GetString(row, "principalname"),
                Method = RowReader.GetString(row, "method") ?? String.Empty,
                Path = RowReader.GetString(row, "path") ?? String.Empty,
                Url = RowReader.GetString(row, "url") ?? String.Empty,
                StatusCode = (int)RowReader.GetInt64(row, "statuscode"),
                DurationMs = RowReader.GetDouble(row, "durationms"),
                SourceIp = RowReader.GetString(row, "sourceip"),
                RequestContentType = RowReader.GetString(row, "requestcontenttype"),
                ResponseContentType = RowReader.GetString(row, "responsecontenttype"),
                RequestHeaders = null,
                ResponseHeaders = null,
                RequestBody = withBodies ? RowReader.GetString(row, "requestbody") : null,
                ResponseBody = withBodies ? RowReader.GetString(row, "responsebody") : null,
                RequestBodyBytes = RowReader.GetInt64(row, "requestbodybytes"),
                RequestBodyTruncated = RowReader.GetBoolean(row, "requestbodytruncated"),
                ResponseBodyBytes = RowReader.GetInt64(row, "responsebodybytes"),
                ResponseBodyTruncated = RowReader.GetBoolean(row, "responsebodytruncated"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                CompletedUtc = RowReader.GetDate(row, "completedutc")
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, RequestHistoryQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.PrincipalId)) where.Add("principalid = @f_principalid", "@f_principalid", query.PrincipalId);
            if (!String.IsNullOrWhiteSpace(query.Method)) where.Add("method = @f_method", "@f_method", query.Method.Trim().ToUpperInvariant());
            if (query.StatusCode != null) where.Add("statuscode = @f_statuscode", "@f_statuscode", query.StatusCode.Value);
            if (query.IsSuccess != null) where.Add("success = @f_success", "@f_success", query.IsSuccess.Value);
            if (!String.IsNullOrWhiteSpace(query.PathContains)) where.Add("path LIKE @f_path ESCAPE '!'", "@f_path", "%" + SqlWhere.EscapeLike(query.PathContains) + "%");
            if (query.FromUtc != null) where.Add("createdutc >= @f_from", "@f_from", Driver.ToDbDate(query.FromUtc.Value));
            if (query.ToUtc != null) where.Add("createdutc < @f_to", "@f_to", Driver.ToDbDate(query.ToUtc.Value));
        }

        #endregion

        #region Private-Methods

        private async Task<int> DeleteWhereAsync(SqlWhere where, CancellationToken token)
        {
            object? count = await Driver.ExecuteScalarAsync("SELECT COUNT(*) FROM requesthistory" + where.ToSql(), where.Parameters, token).ConfigureAwait(false);
            int total = count == null ? 0 : Convert.ToInt32(count);
            if (total < 1) return 0;

            DbCommandSpec headers = new DbCommandSpec("DELETE FROM requesthistoryheaders WHERE entryid IN (SELECT id FROM requesthistory" + where.ToSql() + ")");
            DbCommandSpec entries = new DbCommandSpec("DELETE FROM requesthistory" + where.ToSql());
            foreach (KeyValuePair<string, object?> kvp in where.Parameters)
            {
                headers.Add(kvp.Key, kvp.Value);
                entries.Add(kvp.Key, kvp.Value);
            }

            await Driver.ExecuteTransactionAsync(new List<DbCommandSpec> { headers, entries }, token).ConfigureAwait(false);
            return total;
        }

        private static void AddHeaderInserts(List<DbCommandSpec> specs, string entryId, string direction, Dictionary<string, string>? headers)
        {
            if (headers == null) return;
            int ordinal = 0;
            foreach (KeyValuePair<string, string> kvp in headers)
            {
                specs.Add(new DbCommandSpec("INSERT INTO requesthistoryheaders (entryid, direction, ordinal, name, value) VALUES (@entryid, @direction, @ordinal, @name, @value)")
                    .Add("@entryid", entryId)
                    .Add("@direction", direction)
                    .Add("@ordinal", ordinal++)
                    .Add("@name", kvp.Key)
                    .Add("@value", kvp.Value ?? String.Empty));
            }
        }

        #endregion
    }
}
