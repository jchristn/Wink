namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Routes for the record of alerts sent, or not sent, to each phone and channel.
    /// </summary>
    public class NotificationDeliveryRoutes : ResourceRoutes<NotificationDelivery, NotificationDeliveryQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<NotificationDelivery, NotificationDeliveryQuery> Store
        {
            get
            {
                return Server.Database.NotificationDeliveries;
            }
        }

        /// <inheritdoc />
        protected override string BasePath
        {
            get
            {
                return "/api/v1/notifications/" + Plural;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public NotificationDeliveryRoutes(ServerContext server) : base(server, "deliveries", "Delivery", "Alerts")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override async Task<NotificationDelivery> PrepareAsync(HttpContextBase context, NotificationDelivery record)
        {
            if (record.CameraId != null)
            {
                Camera? camera = await Server.Database.Cameras.ReadAsync(record.CameraId, context.Token).ConfigureAwait(false);
                record.CameraName = camera?.Name;
            }

            if (record.TargetType == NotificationTargetTypeEnum.Device)
            {
                NotificationDevice? device = await Server.Database.NotificationDevices.ReadAsync(record.TargetId, context.Token).ConfigureAwait(false);
                record.TargetName = device?.Name;
            }
            else
            {
                NotificationChannel? channel = await Server.Database.NotificationChannels.ReadAsync(record.TargetId, context.Token).ConfigureAwait(false);
                record.TargetName = channel?.Name;
            }

            return record;
        }

        #endregion
    }
}
