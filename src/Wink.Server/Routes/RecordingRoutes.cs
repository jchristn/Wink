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
    /// Recording routes.
    /// </summary>
    public class RecordingRoutes : ResourceRoutes<Recording, RecordingQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<Recording, RecordingQuery> Store
        {
            get
            {
                return Server.Database.Recordings;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public RecordingRoutes(ServerContext server) : base(server, "recordings", "Recording", "Recordings")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.PUT, BasePath + "/{id}/protected", RequestTypeEnum.Authenticated, ProtectAsync,
                Describe("protectRecording", "Protect a recording", "A protected recording is never removed automatically.", typeof(ProtectRequest), 200, typeof(Recording)));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/link", RequestTypeEnum.Authenticated, LinkAsync,
                RouteRegistrar.Meta("linkRecording", "Get a link to a recording", Tag, "Returns a temporary link to the MP4 file. Add ?download=true to the link to save the file.")
                    .WithResponse(200, RouteRegistrar.Json("Link.", typeof(MediaLink))));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the recording and its file. A protected recording must be unprotected first."));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override void Restrict(RequestContext context, RecordingQuery query)
        {
            query.AllowedCameraIds = context.AllowedCameraIds;
        }

        /// <inheritdoc />
        protected override bool IsVisible(RequestContext context, Recording record)
        {
            return context.AllowsCamera(record.CameraId);
        }

        #endregion

        #region Private-Methods

        private async Task ProtectAsync(HttpContextBase context)
        {
            Recording recording = await FindAsync(context).ConfigureAwait(false);
            recording.IsProtected = RouteHelpers.Body<ProtectRequest>(context).IsProtected;
            await Server.Database.Recordings.SetProtectedAsync(recording.Id, recording.IsProtected, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, recording).ConfigureAwait(false);
        }

        private async Task LinkAsync(HttpContextBase context)
        {
            Recording recording = await FindAsync(context).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Recording, recording.CameraId, recording.Id, "/recording.mp4", "video/mp4")).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            Recording recording = await FindAsync(context).ConfigureAwait(false);
            if (recording.IsProtected) throw ApiException.Conflict("This recording is protected. Remove the protection first.");
            Server.Cameras.Storage.DeleteFile(recording.FilePath);
            await Store.DeleteAsync(recording.Id, context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}
