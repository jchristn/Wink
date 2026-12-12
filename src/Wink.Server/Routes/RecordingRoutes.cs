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
    using WatsonWebserver.Core.OpenApi;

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
            routes.Add(HttpMethod.POST, BasePath + "/{id}/link", RequestTypeEnum.Authenticated, LinkAsync,
                RouteRegistrar.Meta("linkRecording", "Get a link to a recording", Tag, "Returns a temporary link to the MP4 file. Add ?download=true to the link to save the file.")
                    .WithResponse(200, RouteRegistrar.Json("Link.", typeof(MediaLink))));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the recording and its file. Saved clips are kept."));
            routes.Add(HttpMethod.DELETE, BasePath, RequestTypeEnum.Authenticated, DeleteRangeAsync,
                RouteRegistrar.Meta("deleteRecordings", "Delete recorded video", Tag, "Deletes every segment that overlaps the range, usually one minute each, so a little more than the range can go. Give a camera, a start, or an end. Events and saved clips are kept.")
                    .WithParameter(OpenApiParameterMetadata.Query("cameraId", "Only this camera.", false, OpenApiSchemaMetadata.String()))
                    .WithParameter(OpenApiParameterMetadata.Query("fromUtc", "Start of the range.", false, OpenApiSchemaMetadata.String("date-time")))
                    .WithParameter(OpenApiParameterMetadata.Query("toUtc", "End of the range.", false, OpenApiSchemaMetadata.String("date-time")))
                    .WithResponse(200, RouteRegistrar.Json("Number of segments deleted.", typeof(DeleteResult))));
        }

        #endregion

        #region Private-Methods

        private async Task LinkAsync(HttpContextBase context)
        {
            Recording recording = await FindAsync(context).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Recording, recording.CameraId, recording.Id, "/recording.mp4", "video/mp4")).ConfigureAwait(false);
        }

        private async Task DeleteRangeAsync(HttpContextBase context)
        {
            RecordingQuery query = QueryBinder.Bind<RecordingQuery>(context);
            if (String.IsNullOrWhiteSpace(query.CameraId) && query.FromUtc == null && query.ToUtc == null) throw new ArgumentException("Give cameraId, fromUtc, or toUtc, so that not all video is deleted by mistake.");
            if (query.FromUtc != null && query.ToUtc != null && query.ToUtc <= query.FromUtc) throw new ArgumentException("toUtc must be later than fromUtc.");
            int deleted = await Server.Retention.DeleteAsync(query, context.Token).ConfigureAwait(false);
            Server.Logging.Info("[Recordings] " + RouteHelpers.Context(context).PrincipalName + " deleted " + deleted + " recording(s)");
            await RouteHelpers.JsonAsync(context, 200, new DeleteResult { DeletedCount = deleted }).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            Recording recording = await FindAsync(context).ConfigureAwait(false);
            Server.Cameras.Storage.DeleteFile(recording.FilePath);
            await Store.DeleteAsync(recording.Id, context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}
