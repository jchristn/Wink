namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Create, read, update, delete, and paging shared by every record type. The statements are portable.
    /// Differences between databases (paging syntax, timestamps) come from the driver.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    /// <typeparam name="TQuery">Query type.</typeparam>
    public abstract class EntityMethodsBase<T, TQuery> : IEntityMethods<T, TQuery> where T : class where TQuery : EnumerationQuery
    {
        #region Public-Methods

        /// <inheritdoc />
        public virtual async Task<T> CreateAsync(T record, CancellationToken token = default)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            DbCommandSpec spec = new DbCommandSpec("INSERT INTO " + Table + " (" + String.Join(", ", Columns) + ") VALUES (" + String.Join(", ", Columns.Select(c => "@" + c)) + ")");
            Bind(spec, record);
            await Driver.ExecuteTransactionAsync(new List<DbCommandSpec> { spec }, token).ConfigureAwait(false);
            return record;
        }

        /// <inheritdoc />
        public virtual async Task<T?> ReadAsync(string id, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));

            SqlWhere where = new SqlWhere();
            where.Add("id = @id", "@id", id);
            return await ReadFirstAsync(where, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<T> UpdateAsync(T record, CancellationToken token = default)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            Touch(record);
            DbCommandSpec spec = new DbCommandSpec("UPDATE " + Table + " SET " + String.Join(", ", Columns.Where(c => c != "id").Select(c => c + " = @" + c)) + " WHERE id = @id");
            Bind(spec, record);
            await Driver.ExecuteTransactionAsync(new List<DbCommandSpec> { spec }, token).ConfigureAwait(false);
            return record;
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(string id, CancellationToken token = default)
        {
            T? existing = await ReadAsync(id, token).ConfigureAwait(false);
            if (existing == null) return false;

            List<DbCommandSpec> specs = new List<DbCommandSpec>();
            foreach (string statement in CascadeStatements)
            {
                specs.Add(new DbCommandSpec(statement).Add("@id", id));
            }

            specs.Add(new DbCommandSpec("DELETE FROM " + Table + " WHERE id = @id").Add("@id", id));
            await Driver.ExecuteTransactionAsync(specs, token).ConfigureAwait(false);
            return true;
        }

        /// <inheritdoc />
        public async Task<long> CountAsync(TQuery query, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            return await CountAsync(BuildWhere(query), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<EnumerationResult<T>> EnumerateAsync(TQuery query, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            Stopwatch sw = Stopwatch.StartNew();
            bool byName = query.Ordering == EnumerationOrderEnum.NameAscending || query.Ordering == EnumerationOrderEnum.NameDescending;
            bool ascending = query.Ordering == EnumerationOrderEnum.NameAscending || query.Ordering == EnumerationOrderEnum.CreatedAscending;
            if (byName && NameColumn == null) throw new ArgumentException("These records have no name. Order by CreatedAscending or CreatedDescending.");
            string sort = byName ? NameColumn! : "createdutc";
            string direction = ascending ? " ASC" : " DESC";

            SqlWhere where = BuildWhere(query);
            long total = await CountAsync(where, token).ConfigureAwait(false);
            long available = total;
            int skip = query.Skip;

            if (!String.IsNullOrWhiteSpace(query.ContinuationToken))
            {
                PageCursor cursor = PageCursor.Parse(query.ContinuationToken, query.Ordering);
                string compare = ascending ? " > " : " < ";
                where.Add("(" + sort + compare + "@cursorvalue OR (" + sort + " = @cursorvalue AND id" + compare + "@cursorid))", "@cursorid", cursor.Id);
                where.Parameters["@cursorvalue"] = byName ? cursor.Value : Driver.ToDbDate(ParseTicks(cursor.Value));
                available = await CountAsync(where, token).ConfigureAwait(false);
                skip = 0;
            }

            Dictionary<string, object?> parameters = where.CopyParameters();
            parameters["@skip"] = skip;
            parameters["@take"] = query.MaxResults;
            DataTable table = await Driver.ExecuteQueryAsync(
                "SELECT " + String.Join(", ", ListColumns) + " FROM " + Table + where.ToSql()
                + " ORDER BY " + sort + direction + ", id" + direction + Driver.PageClause("@skip", "@take"),
                parameters, token).ConfigureAwait(false);

            List<T> objects = new List<T>();
            foreach (DataRow row in table.Rows)
            {
                objects.Add(FromRow(row));
            }

            string? next = null;
            if (table.Rows.Count > 0)
            {
                DataRow last = table.Rows[table.Rows.Count - 1];
                string value = byName
                    ? RowReader.GetString(last, sort) ?? String.Empty
                    : (RowReader.GetDate(last, sort) ?? DateTime.UnixEpoch).Ticks.ToString(CultureInfo.InvariantCulture);
                next = new PageCursor(query.Ordering, RowReader.GetString(last, "id") ?? String.Empty, value).ToString();
            }

            EnumerationResult<T> result = EnumerationResult<T>.Build(query, total, available - skip - objects.Count, objects, next);
            result.TotalMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3);
            return result;
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        /// <exception cref="ArgumentNullException">Thrown when driver is null.</exception>
        protected EntityMethodsBase(DatabaseDriverBase driver)
        {
            Driver = driver ?? throw new ArgumentNullException(nameof(driver));
        }

        /// <summary>
        /// Owning driver.
        /// </summary>
        protected DatabaseDriverBase Driver { get; }

        /// <summary>
        /// Table name.
        /// </summary>
        protected abstract string Table { get; }

        /// <summary>
        /// Column names, with id first.
        /// </summary>
        protected abstract string[] Columns { get; }

        /// <summary>
        /// Columns returned when listing. Override to leave out large columns.
        /// </summary>
        protected virtual string[] ListColumns
        {
            get
            {
                return Columns;
            }
        }

        /// <summary>
        /// Columns that Search matches.
        /// </summary>
        protected abstract string[] SearchColumns { get; }

        /// <summary>
        /// Column for name ordering, or null when records have no name.
        /// </summary>
        protected virtual string? NameColumn
        {
            get
            {
                return null;
            }
        }

        /// <summary>
        /// Statements that delete subordinate records. Each takes the parameter @id.
        /// </summary>
        protected virtual string[] CascadeStatements
        {
            get
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Get a record's identifier.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <returns>Identifier.</returns>
        protected abstract string GetId(T record);

        /// <summary>
        /// Set the last update time to now.
        /// </summary>
        /// <param name="record">Record.</param>
        protected abstract void Touch(T record);

        /// <summary>
        /// Bind every column.
        /// </summary>
        /// <param name="spec">Command.</param>
        /// <param name="record">Record.</param>
        protected abstract void Bind(DbCommandSpec spec, T record);

        /// <summary>
        /// Build a record from a row.
        /// </summary>
        /// <param name="row">Row.</param>
        /// <returns>Record.</returns>
        protected abstract T FromRow(DataRow row);

        /// <summary>
        /// Add the query's typed filters.
        /// </summary>
        /// <param name="where">Conditions.</param>
        /// <param name="query">Query.</param>
        protected abstract void ApplyFilters(SqlWhere where, TQuery query);

        /// <summary>
        /// Read the first record that matches.
        /// </summary>
        /// <param name="where">Conditions.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record or null.</returns>
        protected async Task<T?> ReadFirstAsync(SqlWhere where, CancellationToken token)
        {
            DataTable table = await Driver.ExecuteQueryAsync("SELECT " + String.Join(", ", Columns) + " FROM " + Table + where.ToSql(), where.Parameters, token).ConfigureAwait(false);
            return table.Rows.Count < 1 ? null : FromRow(table.Rows[0]);
        }

        /// <summary>
        /// Conditions for a query.
        /// </summary>
        /// <param name="query">Query.</param>
        /// <returns>Conditions.</returns>
        protected SqlWhere BuildWhere(TQuery query)
        {
            SqlWhere where = new SqlWhere();
            if (query.CreatedAfterUtc != null) where.Add("createdutc >= @createdafter", "@createdafter", Driver.ToDbDate(query.CreatedAfterUtc.Value));
            if (query.CreatedBeforeUtc != null) where.Add("createdutc < @createdbefore", "@createdbefore", Driver.ToDbDate(query.CreatedBeforeUtc.Value));
            if (!String.IsNullOrWhiteSpace(query.Search))
            {
                string match = String.Join(" OR ", SearchColumns.Select(c => "LOWER(" + c + ") LIKE @search ESCAPE '!'"));
                where.Add("(" + match + ")", "@search", "%" + SqlWhere.EscapeLike(query.Search.Trim().ToLowerInvariant()) + "%");
            }

            ApplyFilters(where, query);
            return where;
        }

        #endregion

        #region Private-Methods

        private async Task<long> CountAsync(SqlWhere where, CancellationToken token)
        {
            object? count = await Driver.ExecuteScalarAsync("SELECT COUNT(*) FROM " + Table + where.ToSql(), where.Parameters, token).ConfigureAwait(false);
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
