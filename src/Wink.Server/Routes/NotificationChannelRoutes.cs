namespace Wink.Server.Routes
{
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Routes for ntfy and webhook alert channels.
    /// </summary>
    public class NotificationChannelRoutes : ResourceRoutes<NotificationChannel, NotificationChannelQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<NotificationChannel, NotificationChannelQuery> Store
        {
            get
            {
                return Server.Database.NotificationChannels;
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
        public NotificationChannelRoutes(ServerContext server) : base(server, "channels", "Channel", "Alerts")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync,
                Describe("createChannel", "Create a channel", "An ntfy topic or a webhook. Secret is the ntfy access token or the webhook signing secret, and a webhook may have none. It is encrypted and never returned. With AllCameras false, CameraIds must list at least one camera.", typeof(NotificationChannelSaveRequest), 201, typeof(NotificationChannel)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync,
                Describe("updateChannel", "Change a channel", "Replaces everything except Secret and CameraIds. Secret left out keeps it, null removes it, and text replaces it. The ntfy access token must be sent again when the ntfy server changes. With AllCameras false, CameraIds must list at least one camera; with AllCameras true, CameraIds left out or null keeps the current list.", typeof(NotificationChannelSaveRequest), 200, typeof(NotificationChannel))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync,
                DescribeDelete("Deletes the channel with its secret and camera list."));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/test", RequestTypeEnum.Authenticated, TestAsync,
                RouteRegistrar.Meta("testChannel", "Send a test alert to a channel", Tag, "Sends at once, even when the channel is off. Returns the delivery, which says whether it arrived, and when it did not, why: Reason for apps and Error in English.")
                    .WithResponse(200, RouteRegistrar.Json("Delivery.", typeof(NotificationDelivery)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/cameras", RequestTypeEnum.Authenticated, context => CamerasAsync(context, QueryBinder.Bind<EnumerationQuery>(context)),
                QueryBinder.Describe(typeof(EnumerationQuery), RouteRegistrar.Meta("listChannelCameras", "List a channel's cameras", Tag, "The cameras chosen for the channel, used when AllCameras is false. Returns one page."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<NotificationCamera>)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/cameras/enumerate", RequestTypeEnum.Authenticated, context => CamerasAsync(context, RouteHelpers.Body<EnumerationQuery>(context)),
                RouteRegistrar.Meta("enumerateChannelCameras", "List a channel's cameras with a query in the body", Tag, "Returns one page.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(EnumerationQuery), "Paging."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<NotificationCamera>)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            NotificationChannelSaveRequest body = RouteHelpers.Body<NotificationChannelSaveRequest>(context);
            NotificationChannel channel = await Server.NotificationEditor.CreateChannelAsync(body, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Create, channel, "Created");
            await RouteHelpers.JsonAsync(context, 201, channel).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            NotificationChannel channel = await FindAsync(context).ConfigureAwait(false);
            NotificationChannelSaveRequest body = RouteHelpers.Body<NotificationChannelSaveRequest>(context);
            channel = await Server.NotificationEditor.UpdateChannelAsync(channel, body, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Update, channel, "Changed");
            await RouteHelpers.JsonAsync(context, 200, channel).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            NotificationChannel channel = await FindAsync(context).ConfigureAwait(false);
            await Store.DeleteAsync(channel.Id, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Delete, channel, "Deleted");
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task TestAsync(HttpContextBase context)
        {
            NotificationChannel channel = await FindAsync(context).ConfigureAwait(false);
            NotificationDelivery? delivery = await Server.Notifications.SendTestAsync(NotificationTargetTypeEnum.Channel, channel.Id, context.Token).ConfigureAwait(false);
            if (delivery == null) throw ApiException.NotFound(Singular, channel.Id);
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success,
                "Sent a test alert to channel " + channel.Name + ": " + delivery.Outcome + ".", ResourceTypeEnum.Notification, OperationTypeEnum.Update, channel.Id);
            await RouteHelpers.JsonAsync(context, 200, delivery).ConfigureAwait(false);
        }

        private async Task CamerasAsync(HttpContextBase context, EnumerationQuery query)
        {
            NotificationChannel channel = await FindAsync(context).ConfigureAwait(false);
            EnumerationResult<NotificationCamera> result = await Server.Database.NotificationChannels.EnumerateCamerasAsync(channel.Id, query, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, result).ConfigureAwait(false);
        }

        private void Audit(HttpContextBase context, OperationTypeEnum operation, NotificationChannel channel, string verb)
        {
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success, verb + " alert channel " + channel.Name + ".", ResourceTypeEnum.Notification, operation, channel.Id);
        }

        #endregion
    }
}
