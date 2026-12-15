namespace Wink.Server.Routes
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using RelayException = Wink.Relay.Sdk.RelayException;

    /// <summary>
    /// Routes for phones that get alerts through the Wink app.
    /// </summary>
    public class NotificationDeviceRoutes : ResourceRoutes<NotificationDevice, NotificationDeviceQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<NotificationDevice, NotificationDeviceQuery> Store
        {
            get
            {
                return Server.Database.NotificationDevices;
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
        public NotificationDeviceRoutes(ServerContext server) : base(server, "devices", "Phone", "Alerts")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.POST, BasePath + "/register", RequestTypeEnum.Authenticated, RegisterAsync,
                RouteRegistrar.Meta("registerPhone", "Register this phone for alerts", Tag,
                    "Called by the Wink app after sign-in and whenever its push token or language changes. A phone is found by its push token: a known phone is refreshed and moves to the signed-in user, and keeps its cameras, switches, and quiet hours. When the relay is on and this server is registered with it, the phone is registered at the relay too; if the relay cannot take it, the registration here still succeeds and the error is the phone's LastFailure. Returns 201 for a new phone and 200 for a known one. The push token is encrypted and never returned.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(NotificationDeviceRegisterRequest), "Phone."))
                    .WithResponse(200, RouteRegistrar.Json("Known phone.", typeof(NotificationDevice)))
                    .WithResponse(201, RouteRegistrar.Json("New phone.", typeof(NotificationDevice)))
                    .WithResponse(400, RouteRegistrar.Error("The body is not valid.")));
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync,
                Describe("updatePhone", "Change a phone", "Name, cameras, motion and offline switches, quiet hours, pause, and language. With AllCameras false, CameraIds must list at least one camera; with AllCameras true, CameraIds left out or null keeps the current list. Locale left out keeps the current language.", typeof(NotificationDeviceUpdateRequest), 200, typeof(NotificationDevice))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync,
                DescribeDelete("Removes the phone and its camera list, here and at the relay. The app calls it at sign-out."));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/test", RequestTypeEnum.Authenticated, TestAsync,
                RouteRegistrar.Meta("testPhone", "Send a test alert to a phone", Tag, "Sends at once, ignoring quiet hours, pause, and whether the phone is active. Returns the delivery, which says whether it arrived, and when it did not, why: Reason for apps and Error in English.")
                    .WithResponse(200, RouteRegistrar.Json("Delivery.", typeof(NotificationDelivery)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/cameras", RequestTypeEnum.Authenticated, context => CamerasAsync(context, QueryBinder.Bind<EnumerationQuery>(context)),
                QueryBinder.Describe(typeof(EnumerationQuery), RouteRegistrar.Meta("listPhoneCameras", "List a phone's cameras", Tag, "The cameras chosen for the phone, used when AllCameras is false. Returns one page."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<NotificationCamera>)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/cameras/enumerate", RequestTypeEnum.Authenticated, context => CamerasAsync(context, RouteHelpers.Body<EnumerationQuery>(context)),
                RouteRegistrar.Meta("enumeratePhoneCameras", "List a phone's cameras with a query in the body", Tag, "Returns one page.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(EnumerationQuery), "Paging."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<NotificationCamera>)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override async Task<NotificationDevice> PrepareAsync(HttpContextBase context, NotificationDevice record)
        {
            UserAccount? user = await Server.Database.Users.ReadAsync(record.UserId, context.Token).ConfigureAwait(false);
            record.UserName = user == null ? null : DisplayName(user);
            return record;
        }

        #endregion

        #region Private-Methods

        private static string DisplayName(UserAccount user)
        {
            string full = ((user.FirstName ?? String.Empty) + " " + (user.LastName ?? String.Empty)).Trim();
            return full.Length > 0 ? full : user.Email;
        }

        private async Task RegisterAsync(HttpContextBase context)
        {
            RequestContext request = RouteHelpers.Context(context);
            if (String.IsNullOrEmpty(request.UserId)) throw ApiException.Forbidden("Only a signed-in user can register a phone.");

            NotificationDeviceRegisterRequest body = RouteHelpers.Body<NotificationDeviceRegisterRequest>(context);
            bool created = String.IsNullOrWhiteSpace(body.PushToken)
                || await Server.Database.NotificationDevices.ReadByTokenHashAsync(SecretHasher.HashKey(body.PushToken.Trim()), context.Token).ConfigureAwait(false) == null;
            NotificationDevice device = await Server.NotificationEditor.RegisterAsync(request.UserId, body, context.Token).ConfigureAwait(false);
            if (Server.Relay.Ready) device = await RegisterAtRelayAsync(context, device, body.PushToken.Trim()).ConfigureAwait(false);
            Audit(context, created ? OperationTypeEnum.Create : OperationTypeEnum.Update, device, created ? "Registered" : "Refreshed");
            await RouteHelpers.JsonAsync(context, created ? 201 : 200, await PrepareAsync(context, device).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task<NotificationDevice> RegisterAtRelayAsync(HttpContextBase context, NotificationDevice device, string pushToken)
        {
            // A relay that cannot take the phone does not fail the app's registration: the phone keeps the error as its
            // last failure, and is registered at the relay when it is next needed.
            try
            {
                using (CancellationTokenSource timeout = Server.Relay.CallTimeout(context.Token))
                {
                    await Server.Relay.RegisterDeviceAsync(device, pushToken, timeout.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is RelayException || ex is InvalidOperationException || (ex is OperationCanceledException && !context.Token.IsCancellationRequested))
            {
                Exception error = ex is OperationCanceledException ? new TimeoutException("The relay did not answer in time.") : ex;
                await Server.Relay.RecordDeviceFailureAsync(device.Id, error, context.Token).ConfigureAwait(false);
            }

            return await Store.ReadAsync(device.Id, context.Token).ConfigureAwait(false) ?? device;
        }

        private async Task ForgetAtRelayAsync(HttpContextBase context, NotificationDevice device)
        {
            // A failure at the relay does not stop the phone from being removed here.
            try
            {
                using (CancellationTokenSource timeout = Server.Relay.CallTimeout(context.Token))
                {
                    await Server.Relay.DeleteDeviceAsync(device.RelayDeviceId!, timeout.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is RelayException || (ex is OperationCanceledException && !context.Token.IsCancellationRequested))
            {
                Server.Logging.Warn("[Alerts] the relay could not forget phone " + device.Id + ": " + RelayConnector.Describe(ex));
            }
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            NotificationDevice device = await FindAsync(context).ConfigureAwait(false);
            NotificationDeviceUpdateRequest body = RouteHelpers.Body<NotificationDeviceUpdateRequest>(context);
            device = await Server.NotificationEditor.UpdateDeviceAsync(device, body, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Update, device, "Changed");
            await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, device).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            NotificationDevice device = await FindAsync(context).ConfigureAwait(false);
            if (!String.IsNullOrEmpty(device.RelayDeviceId) && Server.Relay.Registered) await ForgetAtRelayAsync(context, device).ConfigureAwait(false);
            await Store.DeleteAsync(device.Id, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Delete, device, "Removed");
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task TestAsync(HttpContextBase context)
        {
            NotificationDevice device = await FindAsync(context).ConfigureAwait(false);
            NotificationDelivery? delivery = await Server.Notifications.SendTestAsync(NotificationTargetTypeEnum.Device, device.Id, context.Token).ConfigureAwait(false);
            if (delivery == null) throw ApiException.NotFound(Singular, device.Id);
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success,
                "Sent a test alert to phone " + device.Name + ": " + delivery.Outcome + ".", ResourceTypeEnum.Notification, OperationTypeEnum.Update, device.Id);
            await RouteHelpers.JsonAsync(context, 200, delivery).ConfigureAwait(false);
        }

        private async Task CamerasAsync(HttpContextBase context, EnumerationQuery query)
        {
            NotificationDevice device = await FindAsync(context).ConfigureAwait(false);
            EnumerationResult<NotificationCamera> result = await Server.Database.NotificationDevices.EnumerateCamerasAsync(device.Id, query, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, result).ConfigureAwait(false);
        }

        private void Audit(HttpContextBase context, OperationTypeEnum operation, NotificationDevice device, string verb)
        {
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success, verb + " phone " + device.Name + " for alerts.", ResourceTypeEnum.Notification, operation, device.Id);
        }

        #endregion
    }
}
