namespace Wink.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for alert channels, shared by every provider.
    /// </summary>
    public abstract class NotificationChannelMethodsBase : EntityMethodsBase<NotificationChannel, NotificationChannelQuery>, INotificationChannelMethods
    {
        #region Private-Members

        private const string _Table = "notificationchannels";

        private static readonly string[] _Columns = new string[]
        {
            "id", "name", "type", "url", "topic", "secretencrypted", "secretlastfour", "allcameras", "motionalerts", "offlinealerts",
            "attachsnapshot", "lastdeliveredutc", "lastfailureutc", "lastfailure", "lastfailurereason", "active", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "url", "topic" };

        private static readonly string[] _CascadeStatements = new string[]
        {
            "DELETE FROM notificationchannelcameras WHERE channelid = @id"
        };

        private readonly NotificationCameraTable _Cameras;
        private readonly string[] _ListColumns;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected NotificationChannelMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
            _Cameras = new NotificationCameraTable(driver, "notificationchannelcameras", "channelid");
            _ListColumns = _Columns.Concat(new string[] { _Cameras.CountExpression(_Table) }).ToArray();
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override async Task<NotificationChannel?> ReadAsync(string id, CancellationToken token = default)
        {
            NotificationChannel? channel = await base.ReadAsync(id, token).ConfigureAwait(false);
            if (channel != null) channel.CameraCount = await _Cameras.CountAsync(channel.Id, token).ConfigureAwait(false);
            return channel;
        }

        /// <inheritdoc />
        public Task<EnumerationResult<NotificationCamera>> EnumerateCamerasAsync(string channelId, EnumerationQuery query, CancellationToken token = default)
        {
            return _Cameras.EnumerateAsync(channelId, query, token);
        }

        /// <inheritdoc />
        public Task SetCamerasAsync(string channelId, IEnumerable<string> cameraIds, CancellationToken token = default)
        {
            return _Cameras.SetAsync(channelId, cameraIds, token);
        }

        /// <inheritdoc />
        public async Task SetResultAsync(string id, bool delivered, string? failure, NotificationReasonEnum? reason, DateTime whenUtc, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));

            string sql = delivered
                ? "UPDATE " + _Table + " SET lastdeliveredutc = @when WHERE id = @id"
                : "UPDATE " + _Table + " SET lastfailureutc = @when, lastfailure = @failure, lastfailurereason = @reason WHERE id = @id";
            Dictionary<string, object?> parameters = new Dictionary<string, object?>
            {
                { "@id", id }, { "@when", Driver.ToDbDate(whenUtc) }, { "@failure", Clip(failure, 512) }, { "@reason", reason?.ToString() }
            };
            if (delivered)
            {
                parameters.Remove("@failure");
                parameters.Remove("@reason");
            }

            await Driver.ExecuteNonQueryAsync(sql, parameters, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return _Table;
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
        protected override string GetId(NotificationChannel record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(NotificationChannel record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, NotificationChannel record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@name", record.Name);
            spec.Add("@type", record.Type.ToString());
            spec.Add("@url", record.Url);
            spec.Add("@topic", record.Topic);
            spec.Add("@secretencrypted", record.SecretEncrypted);
            spec.Add("@secretlastfour", record.SecretLastFour);
            spec.Add("@allcameras", record.AllCameras);
            spec.Add("@motionalerts", record.MotionAlerts);
            spec.Add("@offlinealerts", record.OfflineAlerts);
            spec.Add("@attachsnapshot", record.AttachSnapshot);
            spec.Add("@lastdeliveredutc", Driver.ToDbDate(record.LastDeliveredUtc));
            spec.Add("@lastfailureutc", Driver.ToDbDate(record.LastFailureUtc));
            spec.Add("@lastfailure", Clip(record.LastFailure, 512));
            spec.Add("@lastfailurereason", record.LastFailureReason?.ToString());
            spec.Add("@active", record.Active);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override NotificationChannel FromRow(DataRow row)
        {
            return new NotificationChannel
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? "Channel",
                Type = RowReader.GetEnum<NotificationChannelTypeEnum>(row, "type", NotificationChannelTypeEnum.Ntfy),
                Url = RowReader.GetString(row, "url") ?? String.Empty,
                Topic = RowReader.GetString(row, "topic"),
                SecretEncrypted = RowReader.GetString(row, "secretencrypted"),
                SecretLastFour = RowReader.GetString(row, "secretlastfour"),
                AllCameras = RowReader.GetBoolean(row, "allcameras"),
                CameraCount = row.Table.Columns.Contains("cameracount") ? (int)RowReader.GetInt64(row, "cameracount") : 0,
                MotionAlerts = RowReader.GetBoolean(row, "motionalerts"),
                OfflineAlerts = RowReader.GetBoolean(row, "offlinealerts"),
                AttachSnapshot = RowReader.GetBoolean(row, "attachsnapshot"),
                LastDeliveredUtc = RowReader.GetDate(row, "lastdeliveredutc"),
                LastFailureUtc = RowReader.GetDate(row, "lastfailureutc"),
                LastFailure = RowReader.GetString(row, "lastfailure"),
                LastFailureReason = Reason(RowReader.GetString(row, "lastfailurereason")),
                Active = RowReader.GetBoolean(row, "active"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, NotificationChannelQuery query)
        {
            if (query.Type != null) where.Add("type = @f_type", "@f_type", query.Type.Value.ToString());
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
            if (!String.IsNullOrWhiteSpace(query.CameraId)) _Cameras.AddCameraFilter(where, _Table, query.CameraId);
        }

        #endregion

        #region Private-Methods

        private static NotificationReasonEnum? Reason(string? value)
        {
            NotificationReasonEnum parsed;
            if (String.IsNullOrEmpty(value) || !Enum.TryParse<NotificationReasonEnum>(value, true, out parsed)) return null;
            return parsed;
        }

        private static string? Clip(string? value, int max)
        {
            return value != null && value.Length > max ? value.Substring(0, max) : value;
        }

        #endregion
    }
}
