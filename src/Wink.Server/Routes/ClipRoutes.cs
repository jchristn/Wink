namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Saved clips.
    /// </summary>
    public class ClipRoutes : ResourceRoutes<Clip, ClipQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<Clip, ClipQuery> Store
        {
            get
            {
                return Server.Database.Clips;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public ClipRoutes(ServerContext server) : base(server, "clips", "Clip", "Clips")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync,
                Describe("createClip", "Save a clip", "Copies part of the recordings of a camera into one MP4 file, without converting it. The clip is made in the background: read it again until Status is Ready. It starts at the key frame before StartUtc, which can be a few seconds early.", typeof(ClipCreateRequest), 201, typeof(Clip)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync, Describe("updateClip", "Rename a clip", "Changes the name. Other fields are ignored.", typeof(ClipUpdateRequest), 200, typeof(Clip)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the clip and its file. The recordings it came from are not changed."));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/link", RequestTypeEnum.Authenticated, LinkAsync,
                RouteRegistrar.Meta("linkClip", "Get a link to a clip", Tag, "Returns a temporary link to the MP4 file. Add ?download=true to the link to save the file.")
                    .WithResponse(200, RouteRegistrar.Json("Link.", typeof(MediaLink))).WithResponse(409, RouteRegistrar.Error("The clip is not ready.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/share", RequestTypeEnum.Authenticated, ShareAsync,
                RouteRegistrar.Meta("shareClip", "Share a clip", Tag, "Makes a public link to the clip. Anyone with the link can watch and download the clip without signing in, at "
                    + ShareRoutes.PagePath + "{ShareToken} on the dashboard. A clip that is already shared keeps its link. A clip can be shared while it is being saved.")
                    .WithResponse(200, RouteRegistrar.Json("Clip, with ShareToken.", typeof(Clip))).WithResponse(400, RouteRegistrar.Error("The clip could not be saved.")).WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}/share", RequestTypeEnum.Authenticated, UnshareAsync,
                RouteRegistrar.Meta("unshareClip", "Stop sharing a clip", Tag, "The public link stops working at once. Sharing the clip again makes a new link.")
                    .WithResponse(200, RouteRegistrar.Json("Clip, without ShareToken.", typeof(Clip))).WithResponse(404, RouteRegistrar.Error("Not found.")));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override Task<Clip> PrepareAsync(HttpContextBase context, Clip record)
        {
            record.ExpiresUtc = Server.Clips.ExpiresUtc(record);
            return Task.FromResult(record);
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            ClipCreateRequest request = RouteHelpers.Body<ClipCreateRequest>(context);
            if (String.IsNullOrWhiteSpace(request.CameraId)) throw new ArgumentException("CameraId is required.");
            Camera camera = await Server.Database.Cameras.ReadAsync(request.CameraId, context.Token).ConfigureAwait(false) ?? throw ApiException.NotFound("Camera", request.CameraId);
            request.StartUtc = request.StartUtc.ToUniversalTime();
            request.EndUtc = request.EndUtc.ToUniversalTime();
            Clip clip = await Server.Clips.CreateAsync(camera, request, RouteHelpers.Context(context).PrincipalName, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 201, await PrepareAsync(context, clip).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            await FindAsync(context).ConfigureAwait(false);
            string name = (RouteHelpers.Body<ClipUpdateRequest>(context).Name ?? String.Empty).Trim();
            if (name.Length < 1 || name.Length > 128) throw new ArgumentException("Name must have 1 to 128 characters.");
            Clip clip = await FindAsync(context).ConfigureAwait(false);
            await Server.Database.Clips.RenameAsync(clip.Id, name, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, await FindAsync(context).ConfigureAwait(false)).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            await Server.Clips.DeleteAsync(await FindAsync(context).ConfigureAwait(false), context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task LinkAsync(HttpContextBase context)
        {
            Clip clip = await FindAsync(context).ConfigureAwait(false);
            if (clip.Status != ClipStatusEnum.Ready) throw ApiException.Conflict(clip.Status == ClipStatusEnum.Failed ? "This clip could not be saved." : "This clip is still being saved.");
            await RouteHelpers.JsonAsync(context, 200, Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Clip, clip.CameraId, clip.Id, "/clip.mp4", "video/mp4")).ConfigureAwait(false);
        }

        private async Task ShareAsync(HttpContextBase context)
        {
            Clip clip = await Server.Clips.ShareAsync(await FindAsync(context).ConfigureAwait(false), context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, clip).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task UnshareAsync(HttpContextBase context)
        {
            Clip clip = await Server.Clips.UnshareAsync(await FindAsync(context).ConfigureAwait(false), context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, clip).ConfigureAwait(false)).ConfigureAwait(false);
        }

        #endregion
    }
}
