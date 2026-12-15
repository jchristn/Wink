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
    /// Storage methods for alerts sent, shared by every provider.
    /// </summary>
    public abstract class NotificationDeliveryMethodsBase : EntityMethodsBase<NotificationDelivery, NotificationDeliveryQuery>, INotificationDeliveryMethods
    {
        #region Private-Members

        private static readonly string[] _Columns = new string[]
        {
            "id", "eventid", "cameraid", "eventtype", "targettype", "targetid", "sender", "outcome", "statuscode", "error",
            "reason", "reasonuntilutc", "attempts", "durationms", "createdutc", "lastupdateutc"
        };

        private static readonly string[] _SearchColumns = new string[] { "error" };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        protected NotificationDeliveryMethodsBase(DatabaseDriverBase driver) : base(driver)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("DELETE FROM notificationdeliveries WHERE createdutc < @cutoff",
                new Dictionary<string, object?> { { "@cutoff", Driver.ToDbDate(createdBeforeUtc) } }, token).ConfigureAwait(false);
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string Table
        {
            get
            {
                return "notificationdeliveries";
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
        protected override string GetId(NotificationDelivery record)
        {
            return record.Id;
        }

        /// <inheritdoc />
        protected override void Touch(NotificationDelivery record)
        {
            record.LastUpdateUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        protected override void Bind(DbCommandSpec spec, NotificationDelivery record)
        {
            spec.Add("@id", record.Id);
            spec.Add("@eventid", record.EventId);
            spec.Add("@cameraid", record.CameraId);
            spec.Add("@eventtype", record.EventType.ToString());
            spec.Add("@targettype", record.TargetType.ToString());
            spec.Add("@targetid", record.TargetId);
            spec.Add("@sender", record.Sender.ToString());
            spec.Add("@outcome", record.Outcome.ToString());
            spec.Add("@statuscode", record.StatusCode);
            spec.Add("@error", record.Error != null && record.Error.Length > 512 ? record.Error.Substring(0, 512) : record.Error);
            spec.Add("@reason", record.Reason?.ToString());
            spec.Add("@reasonuntilutc", Driver.ToDbDate(record.ReasonUntilUtc));
            spec.Add("@attempts", record.Attempts);
            spec.Add("@durationms", record.DurationMs);
            spec.Add("@createdutc", Driver.ToDbDate(record.CreatedUtc));
            spec.Add("@lastupdateutc", Driver.ToDbDate(record.LastUpdateUtc));
        }

        /// <inheritdoc />
        protected override NotificationDelivery FromRow(DataRow row)
        {
            long? status = RowReader.GetNullableInt64(row, "statuscode");
            return new NotificationDelivery
            {
                Id = RowReader.GetString(row, "id") ?? String.Empty,
                EventId = RowReader.GetString(row, "eventid"),
                CameraId = RowReader.GetString(row, "cameraid"),
                EventType = RowReader.GetEnum<NotificationEventTypeEnum>(row, "eventtype", NotificationEventTypeEnum.Motion),
                TargetType = RowReader.GetEnum<NotificationTargetTypeEnum>(row, "targettype", NotificationTargetTypeEnum.Device),
                TargetId = RowReader.GetString(row, "targetid") ?? String.Empty,
                Sender = RowReader.GetEnum<NotificationSenderTypeEnum>(row, "sender", NotificationSenderTypeEnum.Relay),
                Outcome = RowReader.GetEnum<NotificationOutcomeEnum>(row, "outcome", NotificationOutcomeEnum.Failed),
                StatusCode = status == null ? null : (int)status.Value,
                Error = RowReader.GetString(row, "error"),
                Reason = Reason(RowReader.GetString(row, "reason")),
                ReasonUntilUtc = RowReader.GetDate(row, "reasonuntilutc"),
                Attempts = (int)RowReader.GetInt64(row, "attempts"),
                DurationMs = RowReader.GetInt64(row, "durationms"),
                CreatedUtc = RowReader.GetDate(row, "createdutc") ?? DateTime.UtcNow,
                LastUpdateUtc = RowReader.GetDate(row, "lastupdateutc") ?? DateTime.UtcNow
            };
        }

        /// <inheritdoc />
        protected override void ApplyFilters(SqlWhere where, NotificationDeliveryQuery query)
        {
            if (!String.IsNullOrWhiteSpace(query.EventId)) where.Add("eventid = @f_eventid", "@f_eventid", query.EventId);
            if (!String.IsNullOrWhiteSpace(query.CameraId)) where.Add("cameraid = @f_cameraid", "@f_cameraid", query.CameraId);
            if (!String.IsNullOrWhiteSpace(query.TargetId)) where.Add("targetid = @f_targetid", "@f_targetid", query.TargetId);
            if (query.Outcome != null) where.Add("outcome = @f_outcome", "@f_outcome", query.Outcome.Value.ToString());
            if (query.EventType != null) where.Add("eventtype = @f_eventtype", "@f_eventtype", query.EventType.Value.ToString());
        }

        #endregion

        #region Private-Methods

        private static NotificationReasonEnum? Reason(string? value)
        {
            NotificationReasonEnum parsed;
            if (String.IsNullOrEmpty(value) || !Enum.TryParse<NotificationReasonEnum>(value, true, out parsed)) return null;
            return parsed;
        }

        #endregion
    }
}
