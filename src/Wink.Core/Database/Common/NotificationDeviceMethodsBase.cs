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
    /// Storage methods for phones that get alerts, shared by every provider.
    /// </summary>
    public abstract class NotificationDeviceMethodsBase : EntityMethodsBase<NotificationDevice, NotificationDeviceQuery>, INotificationDeviceMethods
    {
        #region Private-Members

        private const string _Table = "notificationdevices";

        private static readonly string[] _Columns = new string[]
        {
            "id", "userid", "name", "platform", "pushtokenencrypted", "pushtokenhash", "tokenlastfour", "appversion", "locale",
            "allcameras", "motionalerts", "offlinealerts", "quietstartminute", "quietendminute", "pauseduntilutc", "relaydeviceid",
            "lastdeliveredutc", "lastfailureutc", "lastfailure", "lastfailurereason", "active", "inactivereason", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "appversion", "tokenlastfour" };

        private static readonly string[] _CascadeStatements = new string[]
        {
            "DELETE FROM notificationdevicecameras WHERE deviceid = @id"
        };

        private readonly NotificationCameraTable _Cameras;
        private readonly string[] _ListColumns;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected NotificationDeviceMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
            _Cameras = new NotificationCameraTable(driver, "notificationdevicecameras", "deviceid");
            _ListColumns = _Columns.Concat(new string[] { _Cameras.CountExpression(_Table) }).ToArray();
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override async Task<NotificationDevice?> ReadAsync(string id, CancellationToken token = default)
        {
            NotificationDevice? device = await base.ReadAsync(id, token).ConfigureAwait(false);
            if (device != null) device.CameraCount = await _Cameras.CountAsync(device.Id, token).ConfigureAwait(false);
            return device;
        }

        /// <inheritdoc />
        public async Task<NotificationDevice?> ReadByTokenHashAsync(string pushTokenHash, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(pushTokenHash)) throw new ArgumentNullException(nameof(pushTokenHash));

            SqlWhere where = new SqlWhere();
            where.Add("pushtokenhash = @hash", "@hash", pushTokenHash);
            NotificationDevice? device = await ReadFirstAsync(where, token).ConfigureAwait(false);
            if (device != null) device.CameraCount = await _Cameras.CountAsync(device.Id, token).ConfigureAwait(false);
            return device;
        }

        /// <inheritdoc />
        public Task<EnumerationResult<NotificationCamera>> EnumerateCamerasAsync(string deviceId, EnumerationQuery query, CancellationToken token = default)
        {
            return _Cameras.EnumerateAsync(deviceId, query, token);
        }

        /// <inheritdoc />
        public Task SetCamerasAsync(string deviceId, IEnumerable<string> cameraIds, CancellationToken token = default)
        {
            return _Cameras.SetAsync(deviceId, cameraIds, token);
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

        /// <inheritdoc />
        public async Task SetInactiveAsync(string id, NotificationInactiveReasonEnum reason, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));

            await Driver.ExecuteNonQueryAsync("UPDATE " + _Table + " SET active = @active, inactivereason = @reason, lastupdateutc = @now WHERE id = @id",
                new Dictionary<string, object?> { { "@id", id }, { "@active", false }, { "@reason", reason.ToString() }, { "@now", Driver.ToDbDate(DateTime.UtcNow) } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetRelayDeviceIdAsync(string id, string? relayDeviceId, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));

            await Driver.ExecuteNonQueryAsync("UPDATE " + _Table + " SET relaydeviceid = @relay, lastupdateutc = @now WHERE id = @id",
                new Dictionary<string, object?> { { "@id", id }, { "@relay", String.IsNullOrEmpty(relayDeviceId) ? null : relayDeviceId }, { "@now", Driver.ToDbDate(DateTime.UtcNow) } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<int> ClearRelayDeviceIdsAsync(CancellationToken token = default)
        {
            return Driver.ExecuteNonQueryAsync("UPDATE " + _Table + " SET relaydeviceid = NULL, lastupdateutc = @now WHERE relaydeviceid IS NOT NULL",
                new Dictionary<string, object?> { { "@now", Driver.ToDbDate(DateTime.UtcNow) } }, token);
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
        protected override string GetId(NotificationDevice record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(NotificationDevice record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, NotificationDevice record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@userid", record.UserId);
            spec.Add("@name", record.Name);
            spec.Add("@platform", record.Platform.ToString());
            spec.Add("@pushtokenencrypted", record.PushTokenEncrypted);
            spec.Add("@pushtokenhash", record.PushTokenHash);
            spec.Add("@tokenlastfour", record.TokenLastFour);
            spec.Add("@appversion", record.AppVersion);
            spec.Add("@locale", record.Locale);
            spec.Add("@allcameras", record.AllCameras);
            spec.Add("@motionalerts", record.MotionAlerts);
            spec.Add("@offlinealerts", record.OfflineAlerts);
            spec.Add("@quietstartminute", record.QuietStartMinute);
            spec.Add("@quietendminute", record.QuietEndMinute);
            spec.Add("@pauseduntilutc", Driver.ToDbDate(record.PausedUntilUtc));
            spec.Add("@relaydeviceid", record.RelayDeviceId);
            spec.Add("@lastdeliveredutc", Driver.ToDbDate(record.LastDeliveredUtc));
            spec.Add("@lastfailureutc", Driver.ToDbDate(record.LastFailureUtc));
            spec.Add("@lastfailure", Clip(record.LastFailure, 512));
            spec.Add("@lastfailurereason", record.LastFailureReason?.ToString());
            spec.Add("@active", record.Active);
            spec.Add("@inactivereason", record.InactiveReason?.ToString());
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override NotificationDevice FromRow(DataRow row)
        {
            string? reason = RowReader.GetString(row, "inactivereason");
            long? quietStart = RowReader.GetNullableInt64(row, "quietstartminute");
            long? quietEnd = RowReader.GetNullableInt64(row, "quietendminute");
            return new NotificationDevice
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                UserId = RowReader.GetString(row, "userid") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? "Phone",
                Platform = RowReader.GetEnum<NotificationPlatformEnum>(row, "platform", NotificationPlatformEnum.Ios),
                PushTokenEncrypted = RowReader.GetString(row, "pushtokenencrypted"),
                PushTokenHash = RowReader.GetString(row, "pushtokenhash") ?? String.Empty,
                TokenLastFour = RowReader.GetString(row, "tokenlastfour"),
                AppVersion = RowReader.GetString(row, "appversion"),
                Locale = RowReader.GetString(row, "locale"),
                AllCameras = RowReader.GetBoolean(row, "allcameras"),
                CameraCount = row.Table.Columns.Contains("cameracount") ? (int)RowReader.GetInt64(row, "cameracount") : 0,
                MotionAlerts = RowReader.GetBoolean(row, "motionalerts"),
                OfflineAlerts = RowReader.GetBoolean(row, "offlinealerts"),
                QuietStartMinute = quietStart == null ? null : (int)quietStart.Value,
                QuietEndMinute = quietEnd == null ? null : (int)quietEnd.Value,
                PausedUntilUtc = RowReader.GetDate(row, "pauseduntilutc"),
                RelayDeviceId = RowReader.GetString(row, "relaydeviceid"),
                LastDeliveredUtc = RowReader.GetDate(row, "lastdeliveredutc"),
                LastFailureUtc = RowReader.GetDate(row, "lastfailureutc"),
                LastFailure = RowReader.GetString(row, "lastfailure"),
                LastFailureReason = Reason(RowReader.GetString(row, "lastfailurereason")),
                Active = RowReader.GetBoolean(row, "active"),
                InactiveReason = String.IsNullOrEmpty(reason) ? null : RowReader.GetEnum<NotificationInactiveReasonEnum>(row, "inactivereason", NotificationInactiveReasonEnum.Removed),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, NotificationDeviceQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.UserId)) where.Add("userid = @f_userid", "@f_userid", query.UserId);
            if (query.Platform != null) where.Add("platform = @f_platform", "@f_platform", query.Platform.Value.ToString());
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
            if (query.RelayRegistered != null) where.Add(query.RelayRegistered.Value ? "relaydeviceid IS NOT NULL" : "relaydeviceid IS NULL");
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
