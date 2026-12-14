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
    /// Storage methods for cameras, shared by every provider.
    /// </summary>
    public abstract class CameraMethodsBase : EntityMethodsBase<Camera, CameraQuery>, ICameraMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "name", "location", "manufacturer", "model", "firmwareversion", "serialnumber", "hostname", "detectedhostname", "onvifport", "endpointid",
            "username", "passwordencrypted", "mainstreamurl", "substreamurl", "recordingmode", "audioenabled", "motionenabled",
            "motionsensitivity", "motionzones", "stillretentionhours", "analysisenabled", "status", "statusmessage", "lastseenutc", "isnew", "discoveredutc", "active", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "name", "location", "hostname", "manufacturer", "model" };

        private static readonly string[] _CascadeStatements = new string[]
        {
            "DELETE FROM cameraevents WHERE cameraid = @id",
            "DELETE FROM recordings WHERE cameraid = @id",
            "DELETE FROM notificationdevicecameras WHERE cameraid = @id",
            "DELETE FROM notificationchannelcameras WHERE cameraid = @id",
        };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected CameraMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task SetDetectedHostnameAsync(string id, string? hostname, CancellationToken token = default)
        {
            await Driver.ExecuteNonQueryAsync("UPDATE cameras SET detectedhostname = @hostname WHERE id = @id", new Dictionary<string, object?> { { "@id", id }, { "@hostname", hostname } }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetStatusAsync(string id, CameraStatusEnum status, string? message, DateTime? lastSeenUtc, CancellationToken token = default)
        {
            Dictionary<string, object?> parameters = new Dictionary<string, object?> { { "@id", id }, { "@status", status.ToString() }, { "@message", message } };
            if (lastSeenUtc != null) parameters["@seen"] = Driver.ToDbDate(lastSeenUtc.Value);
            await Driver.ExecuteNonQueryAsync("UPDATE cameras SET status = @status, statusmessage = @message" + (lastSeenUtc != null ? ", lastseenutc = @seen" : String.Empty) + " WHERE id = @id", parameters, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "cameras";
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
        protected override string[] CascadeStatements
        {
            get
            {
                return _CascadeStatements;
            }
        }

        /// <inheritdoc />
        protected override string GetId(Camera record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(Camera record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, Camera record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@name", record.Name);
            spec.Add("@location", record.Location);
            spec.Add("@manufacturer", record.Manufacturer);
            spec.Add("@model", record.Model);
            spec.Add("@firmwareversion", record.FirmwareVersion);
            spec.Add("@serialnumber", record.SerialNumber);
            spec.Add("@hostname", record.Hostname);
            spec.Add("@detectedhostname", record.DetectedHostname);
            spec.Add("@endpointid", record.EndpointId);
            spec.Add("@isnew", record.IsNew);
            spec.Add("@discoveredutc", Driver.ToDbDate(record.DiscoveredUtc));
            spec.Add("@onvifport", record.OnvifPort);
            spec.Add("@username", record.Username);
            spec.Add("@passwordencrypted", record.PasswordEncrypted);
            spec.Add("@mainstreamurl", record.MainStreamUrl);
            spec.Add("@substreamurl", record.SubStreamUrl);
            spec.Add("@recordingmode", record.RecordingMode.ToString());
            spec.Add("@audioenabled", record.AudioEnabled);
            spec.Add("@motionenabled", record.MotionEnabled);
            spec.Add("@motionsensitivity", record.MotionSensitivity);
            spec.Add("@motionzones", record.MotionZones);
            spec.Add("@stillretentionhours", record.StillRetentionHours);
            spec.Add("@analysisenabled", record.AnalysisEnabled);
            spec.Add("@status", record.Status.ToString());
            spec.Add("@statusmessage", record.StatusMessage);
            spec.Add("@lastseenutc", Driver.ToDbDate(record.LastSeenUtc));
            spec.Add("@active", record.Active);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override Camera FromRow(DataRow row)
        {
            return new Camera
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                Name = RowReader.GetString(row, "name") ?? String.Empty,
                Location = RowReader.GetString(row, "location"),
                Manufacturer = RowReader.GetString(row, "manufacturer"),
                Model = RowReader.GetString(row, "model"),
                FirmwareVersion = RowReader.GetString(row, "firmwareversion"),
                SerialNumber = RowReader.GetString(row, "serialnumber"),
                Hostname = RowReader.GetString(row, "hostname"),
                DetectedHostname = RowReader.GetString(row, "detectedhostname"),
                EndpointId = RowReader.GetString(row, "endpointid"),
                IsNew = RowReader.GetBoolean(row, "isnew"),
                DiscoveredUtc = RowReader.GetDate(row, "discoveredutc"),
                OnvifPort = (int)RowReader.GetInt64(row, "onvifport"),
                Username = RowReader.GetString(row, "username"),
                PasswordEncrypted = RowReader.GetString(row, "passwordencrypted"),
                MainStreamUrl = RowReader.GetString(row, "mainstreamurl"),
                SubStreamUrl = RowReader.GetString(row, "substreamurl"),
                RecordingMode = RowReader.GetEnum<RecordingModeEnum>(row, "recordingmode", RecordingModeEnum.Continuous),
                AudioEnabled = RowReader.GetBoolean(row, "audioenabled"),
                MotionEnabled = RowReader.GetBoolean(row, "motionenabled"),
                MotionSensitivity = (int)RowReader.GetInt64(row, "motionsensitivity"),
                MotionZones = RowReader.GetString(row, "motionzones"),
                StillRetentionHours = (int?)RowReader.GetNullableInt64(row, "stillretentionhours"),
                AnalysisEnabled = RowReader.GetBoolean(row, "analysisenabled"),
                Status = RowReader.GetEnum<CameraStatusEnum>(row, "status", CameraStatusEnum.Unknown),
                StatusMessage = RowReader.GetString(row, "statusmessage"),
                LastSeenUtc = RowReader.GetDate(row, "lastseenutc"),
                Active = RowReader.GetBoolean(row, "active"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, CameraQuery query)
        {
            if (query.Status != null) where.Add("status = @f_status", "@f_status", query.Status.Value.ToString());
            if (query.Active != null) where.Add("active = @f_active", "@f_active", query.Active.Value);
            if (query.IsNew != null) where.Add("isnew = @f_isnew", "@f_isnew", query.IsNew.Value);
        }

        #endregion
    }
}
