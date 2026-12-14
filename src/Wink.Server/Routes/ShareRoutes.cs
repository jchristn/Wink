namespace Wink.Server.Routes
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Public links to clips. Anyone with a link can watch and download the clip, without signing in.
    /// </summary>
    public class ShareRoutes
    {
        #region Public-Members

        /// <summary>
        /// Path of the API behind public links. The key of the link follows it.
        /// </summary>
        public const string BasePath = "/api/v1/shared/";

        /// <summary>
        /// Path of the dashboard page that shows a public link. The key of the link follows it.
        /// </summary>
        public const string PagePath = "/share/";

        #endregion

        #region Private-Members

        private const string _Tag = "Shared clips";

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public ShareRoutes(ServerContext server)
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
            string path = BasePath + "{key}";
            routes.Add(HttpMethod.GET, path, RequestTypeEnum.Anonymous, ReadAsync,
                RouteRegistrar.Meta("getSharedClip", "Open a public link", _Tag, "The key comes from ShareToken on a clip, after POST /api/v1/clips/{id}/share. Needs no sign-in.")
                    .WithResponse(200, RouteRegistrar.Json("The clip.", typeof(SharedClip))).WithResponse(404, RouteRegistrar.Error("The link is not valid or no longer works.")));
            routes.Add(HttpMethod.GET, path + "/clip.mp4", RequestTypeEnum.Anonymous, VideoAsync,
                RouteRegistrar.Meta("getSharedClipFile", "Open the video of a public link", _Tag, "Needs no sign-in. Supports byte ranges.")
                    .WithParameter(OpenApiParameterMetadata.Query("download", "True to save the file instead of playing it.", false, OpenApiSchemaMetadata.Boolean()))
                    .WithResponse(200, OpenApiResponseMetadata.Binary("Video.", "video/mp4")).WithResponse(206, OpenApiResponseMetadata.Binary("Part of the video.", "video/mp4"))
                    .WithResponse(404, RouteRegistrar.Error("The link is not valid, no longer works, or the clip is not ready.")));
        }

        #endregion

        #region Private-Methods

        private async Task ReadAsync(HttpContextBase context)
        {
            Clip clip = await FindAsync(context).ConfigureAwait(false);
            string? video = clip.Status == ClipStatusEnum.Ready ? BasePath + clip.ShareToken + "/clip.mp4" : null;
            context.Response.Headers["Cache-Control"] = "no-store";
            await RouteHelpers.JsonAsync(context, 200, SharedClip.FromClip(clip, _Server.Clips.ExpiresUtc(clip), video)).ConfigureAwait(false);
        }

        private async Task VideoAsync(HttpContextBase context)
        {
            Clip clip = await FindAsync(context).ConfigureAwait(false);
            string? file = clip.Status != ClipStatusEnum.Ready || clip.FilePath == null ? null : _Server.Cameras.Storage.Resolve(clip.FilePath);
            if (file == null || !File.Exists(file)) throw NotShared();
            await MediaRoutes.SendVideoAsync(context, file, clip.Name).ConfigureAwait(false);
        }

        private async Task<Clip> FindAsync(HttpContextBase context)
        {
            string key = RouteHelpers.Param(context, "key") ?? String.Empty;
            Clip? clip = key.Length < 16 ? null : await _Server.Database.Clips.ReadByShareTokenAsync(key, context.Token).ConfigureAwait(false);
            return clip ?? throw NotShared();
        }

        private static ApiException NotShared()
        {
            return new ApiException(ApiErrorEnum.NotFound, 404, "This link is not valid or no longer works.");
        }

        #endregion
    }
}
