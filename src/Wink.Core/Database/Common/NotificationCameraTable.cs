namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// A table of chosen cameras for phones or channels: one row per owner and camera. Pages are read in the database,
    /// joined with the cameras for their names.
    /// </summary>
    public class NotificationCameraTable
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Driver;
        private readonly string _Table;
        private readonly string _OwnerColumn;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Driver.</param>
        /// <param name="table">Table name.</param>
        /// <param name="ownerColumn">Column that names the phone or channel.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public NotificationCameraTable(DatabaseDriverBase driver, string table, string ownerColumn)
        {
            _Driver = driver ?? throw new ArgumentNullException(nameof(driver));
            _Table = table ?? throw new ArgumentNullException(nameof(table));
            _OwnerColumn = ownerColumn ?? throw new ArgumentNullException(nameof(ownerColumn));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Statement that counts the chosen cameras of the owner in the current row of the owner table.
        /// </summary>
        /// <param name="ownerTable">Owner table name.</param>
        /// <returns>SQL expression with the alias cameracount.</returns>
        public string CountExpression(string ownerTable)
        {
            return "(SELECT COUNT(*) FROM " + _Table + " WHERE " + _Table + "." + _OwnerColumn + " = " + ownerTable + ".id) AS cameracount";
        }

        /// <summary>
        /// Count the chosen cameras of one owner.
        /// </summary>
        /// <param name="ownerId">Owner identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        public async Task<int> CountAsync(string ownerId, CancellationToken token)
        {
            object? count = await _Driver.ExecuteScalarAsync("SELECT COUNT(*) FROM " + _Table + " WHERE " + _OwnerColumn + " = @owner",
                new Dictionary<string, object?> { { "@owner", ownerId } }, token).ConfigureAwait(false);
            return count == null ? 0 : Convert.ToInt32(count, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Read one page of an owner's cameras.
        /// </summary>
        /// <param name="ownerId">Owner identifier.</param>
        /// <param name="query">Paging.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="ArgumentException">Thrown when the continuation token is not valid.</exception>
        public async Task<EnumerationResult<NotificationCamera>> EnumerateAsync(string ownerId, EnumerationQuery query, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(ownerId)) throw new ArgumentNullException(nameof(ownerId));
            if (query == null) throw new ArgumentNullException(nameof(query));

            Stopwatch sw = Stopwatch.StartNew();
            bool byName = query.Ordering == EnumerationOrderEnum.NameAscending || query.Ordering == EnumerationOrderEnum.NameDescending;
            bool ascending = query.Ordering == EnumerationOrderEnum.NameAscending || query.Ordering == EnumerationOrderEnum.CreatedAscending;
            string sort = byName ? "c.name" : "c.createdutc";
            string direction = ascending ? " ASC" : " DESC";
            string from = " FROM " + _Table + " t INNER JOIN cameras c ON c.id = t.cameraid";

            SqlWhere where = new SqlWhere();
            where.Add("t." + _OwnerColumn + " = @owner", "@owner", ownerId);
            if (query.CreatedAfterUtc != null) where.Add("c.createdutc >= @createdafter", "@createdafter", _Driver.ToDbDate(query.CreatedAfterUtc.Value));
            if (query.CreatedBeforeUtc != null) where.Add("c.createdutc < @createdbefore", "@createdbefore", _Driver.ToDbDate(query.CreatedBeforeUtc.Value));
            if (!String.IsNullOrWhiteSpace(query.Search)) where.Add("LOWER(c.name) LIKE @search ESCAPE '!'", "@search", "%" + SqlWhere.EscapeLike(query.Search.Trim().ToLowerInvariant()) + "%");

            long total = await CountAsync(from, where, token).ConfigureAwait(false);
            long available = total;
            int skip = query.Skip;
            if (!String.IsNullOrWhiteSpace(query.ContinuationToken))
            {
                PageCursor cursor = PageCursor.Parse(query.ContinuationToken, query.Ordering);
                string compare = ascending ? " > " : " < ";
                where.Add("(" + sort + compare + "@cursorvalue OR (" + sort + " = @cursorvalue AND c.id" + compare + "@cursorid))", "@cursorid", cursor.Id);
                where.Parameters["@cursorvalue"] = byName ? cursor.Value : _Driver.ToDbDate(ParseTicks(cursor.Value));
                available = await CountAsync(from, where, token).ConfigureAwait(false);
                skip = 0;
            }

            Dictionary<string, object?> parameters = where.CopyParameters();
            parameters["@skip"] = skip;
            parameters["@take"] = query.MaxResults;
            DataTable table = await _Driver.ExecuteQueryAsync(
                "SELECT c.id AS cameraid, c.name AS cameraname, c.createdutc AS createdutc" + from + where.ToSql()
                + " ORDER BY " + sort + direction + ", c.id" + direction + _Driver.PageClause("@skip", "@take"),
                parameters, token).ConfigureAwait(false);

            List<NotificationCamera> objects = new List<NotificationCamera>();
            foreach (DataRow row in table.Rows)
            {
                objects.Add(new NotificationCamera
                {
                    CameraId = RowReader.GetString(row, "cameraid") ?? String.Empty,
                    CameraName = RowReader.GetString(row, "cameraname") ?? String.Empty
                });
            }

            string? next = null;
            if (table.Rows.Count > 0)
            {
                DataRow last = table.Rows[table.Rows.Count - 1];
                string value = byName
                    ? RowReader.GetString(last, "cameraname") ?? String.Empty
                    : (RowReader.GetDate(last, "createdutc") ?? DateTime.UnixEpoch).Ticks.ToString(CultureInfo.InvariantCulture);
                next = new PageCursor(query.Ordering, RowReader.GetString(last, "cameraid") ?? String.Empty, value).ToString();
            }

            EnumerationResult<NotificationCamera> result = EnumerationResult<NotificationCamera>.Build(query, total, available - skip - objects.Count, objects, next);
            result.TotalMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3);
            return result;
        }

        /// <summary>
        /// Replace an owner's cameras in one transaction.
        /// </summary>
        /// <param name="ownerId">Owner identifier.</param>
        /// <param name="cameraIds">Camera identifiers. Repeats are ignored.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public async Task SetAsync(string ownerId, IEnumerable<string> cameraIds, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(ownerId)) throw new ArgumentNullException(nameof(ownerId));
            if (cameraIds == null) throw new ArgumentNullException(nameof(cameraIds));

            List<DbCommandSpec> specs = new List<DbCommandSpec>();
            specs.Add(new DbCommandSpec("DELETE FROM " + _Table + " WHERE " + _OwnerColumn + " = @owner").Add("@owner", ownerId));
            foreach (string cameraId in cameraIds.Where(c => !String.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal))
            {
                specs.Add(new DbCommandSpec("INSERT INTO " + _Table + " (" + _OwnerColumn + ", cameraid) VALUES (@owner, @camera)").Add("@owner", ownerId).Add("@camera", cameraId));
            }

            await _Driver.ExecuteTransactionAsync(specs, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Condition that keeps owners that get alerts for a camera: every camera, or a row for it.
        /// </summary>
        /// <param name="where">Conditions to add to.</param>
        /// <param name="ownerTable">Owner table name.</param>
        /// <param name="cameraId">Camera identifier.</param>
        public void AddCameraFilter(SqlWhere where, string ownerTable, string cameraId)
        {
            where.Add("(allcameras = @f_allcameras OR " + ownerTable + ".id IN (SELECT " + _OwnerColumn + " FROM " + _Table + " WHERE cameraid = @f_cameraid))", "@f_cameraid", cameraId);
            where.Parameters["@f_allcameras"] = true;
        }

        #endregion

        #region Private-Methods

        private async Task<long> CountAsync(string from, SqlWhere where, CancellationToken token)
        {
            object? count = await _Driver.ExecuteScalarAsync("SELECT COUNT(*)" + from + where.ToSql(), where.Parameters, token).ConfigureAwait(false);
            return count == null ? 0 : Convert.ToInt64(count, CultureInfo.InvariantCulture);
        }

        private static DateTime ParseTicks(string value)
        {
            long ticks;
            if (!Int64.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ticks) || ticks > DateTime.MaxValue.Ticks)
                throw new ArgumentException("The continuation token is not valid.");
            return new DateTime(ticks, DateTimeKind.Utc);
        }

        #endregion
    }
}
