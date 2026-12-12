namespace Wink.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Automatic camera search.
    /// </summary>
    public class DiscoveryRoutes
    {
        #region Private-Members

        private const string _Tag = "Cameras";
        private const string _Path = "/api/v1/discovery";
        private const int _MaxNetworks = 16;

        // A large network takes longer than browsers and proxies like to wait. The search then continues in the background.
        private static readonly TimeSpan _MaxWait = TimeSpan.FromSeconds(25);

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public DiscoveryRoutes(ServerContext server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        public void Register(RouteRegistrar routes)
        {
            if (routes == null) throw new ArgumentNullException(nameof(routes));

            routes.Add(HttpMethod.GET, _Path, RequestTypeEnum.Authenticated, GetAsync,
                RouteRegistrar.Meta("getDiscovery", "Get the camera search status", _Tag, "Wink searches for cameras by itself and adds the ones it finds. NeedsNetwork is true when Wink cannot tell which network the cameras are on.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(DiscoveryStatus))));
            routes.Add(HttpMethod.POST, _Path, RequestTypeEnum.Authenticated, SearchAsync,
                RouteRegistrar.Meta("searchCameras", "Search for cameras now", _Tag, "Waits up to 25 seconds for the search. Running is still true in the answer when the search takes longer.")
                    .WithResponse(200, RouteRegistrar.Json("Status after the search.", typeof(DiscoveryStatus)))
                    .WithResponse(409, RouteRegistrar.Error("Discovery is turned off in settings.")));
            routes.Add(HttpMethod.PUT, _Path + "/networks", RequestTypeEnum.Authenticated, PutNetworksAsync,
                RouteRegistrar.Meta("setDiscoveryNetworks", "Set the networks to search", _Tag, "Saves Discovery.Subnets in settings and searches. Networks are private IPv4 networks in CIDR form, /20 or smaller. An empty list removes them all.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(DiscoveryNetworksRequest), "Networks."))
                    .WithResponse(200, RouteRegistrar.Json("Status after the search.", typeof(DiscoveryStatus)))
                    .WithResponse(400, RouteRegistrar.Error("A network is not valid.")));
        }

        #endregion

        #region Private-Methods

        private async Task GetAsync(HttpContextBase context)
        {
            await RouteHelpers.JsonAsync(context, 200, _Server.Discovery.Status).ConfigureAwait(false);
        }

        private async Task SearchAsync(HttpContextBase context)
        {
            if (!_Server.Settings.Discovery.Enable) throw ApiException.Conflict("Discovery is turned off in settings.");
            await RouteHelpers.JsonAsync(context, 200, await SearchAsync(context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task PutNetworksAsync(HttpContextBase context)
        {
            List<string> networks = RouteHelpers.Body<DiscoveryNetworksRequest>(context).Networks.Select(n => NetworkRange.Parse(n).ToString()).Distinct(StringComparer.Ordinal).ToList();
            if (networks.Count > _MaxNetworks) throw new ArgumentException("Enter at most " + _MaxNetworks + " networks.");

            // The masked copy keeps every stored secret, and never holds one that came from the environment.
            WinkSettings settings = _Server.SettingsManager.GetMasked().Settings;
            settings.Discovery.Subnets = networks;
            await _Server.SettingsManager.UpdateAsync(settings, context.Token).ConfigureAwait(false);
            _Server.Logging.Info("[Discovery] " + RouteHelpers.Context(context).PrincipalName + " set the networks to " + (networks.Count < 1 ? "none" : String.Join(", ", networks)));
            await RouteHelpers.JsonAsync(context, 200, await SearchAsync(context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task<DiscoveryStatus> SearchAsync(CancellationToken token)
        {
            // The search does not end with the request, so a page that is closed early does not waste it.
            Task<DiscoveryStatus> search = _Server.Discovery.RunOnceAsync(CancellationToken.None);
            Task first = await Task.WhenAny(search, Task.Delay(_MaxWait, token)).ConfigureAwait(false);
            return first == search ? await search.ConfigureAwait(false) : _Server.Discovery.Status;
        }

        #endregion
    }
}
