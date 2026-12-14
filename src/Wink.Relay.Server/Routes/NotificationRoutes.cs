namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// The route that sends an alert. The title and body go to Expo and nowhere else.
    /// </summary>
    public class NotificationRoutes
    {
        #region Private-Members

        private const string _Tag = "Notifications";

        private readonly RelayContext _Relay;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        /// <exception cref="ArgumentNullException">Thrown when relay is null.</exception>
        public NotificationRoutes(RelayContext relay)
        {
            _Relay = relay ?? throw new ArgumentNullException(nameof(relay));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        public void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.POST, "/v1.0/notifications", RequestTypeEnum.Server, SendAsync,
                RouteRegistrar.Meta("sendNotification", "Send an alert", _Tag, "Sends one alert to some of this server's devices. Answers 200 with one result per device: Accepted, Gone, RateLimited, Failed, or NotFound. Accepted means Expo took the push; the receipt comes later.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(NotificationRequest), "Devices, title, body, and data."))
                    .WithResponse(200, RouteRegistrar.Json("One result per device.", typeof(NotificationResponse)))
                    .WithResponse(400, RouteRegistrar.Error("The body is not valid.")));
        }

        #endregion

        #region Private-Methods

        private async Task SendAsync(HttpContextBase context)
        {
            NotificationRequest request = RouteHelpers.Body<NotificationRequest>(context);
            // Not canceled when the caller hangs up: a push that Expo took must still be recorded.
            NotificationResponse response = await _Relay.Notifications.SendAsync(RouteHelpers.Context(context).Server!, request, CancellationToken.None).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, response).ConfigureAwait(false);
        }

        #endregion
    }
}
