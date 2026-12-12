namespace Wink.Server.Routes
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Server.Classes;
    using Wink.Server.Services;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Serves the files behind media links. These routes need no headers because the link holds an encrypted ticket.
    /// </summary>
    public class MediaRoutes
    {
        #region Public-Members

        /// <summary>
        /// Content type of an HLS playlist.
        /// </summary>
        public const string PlaylistType = "application/vnd.apple.mpegurl";

        #endregion

        #region Private-Members

        private const string _Tag = "Media";

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public MediaRoutes(ServerContext server)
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
            string path = MediaTicketService.BasePath + "{ticket}";
            routes.Add(HttpMethod.GET, path + "/snapshot.jpg", RequestTypeEnum.Anonymous, SnapshotAsync,
                RouteRegistrar.Meta("getSnapshotFile", "Open a snapshot link", _Tag, "The link comes from SnapshotUrl on an event.").WithResponse(200, OpenApiResponseMetadata.Binary("Picture.", "image/jpeg")));
            routes.Add(HttpMethod.GET, path + "/recording.mp4", RequestTypeEnum.Anonymous, RecordingAsync,
                RouteRegistrar.Meta("getRecordingFile", "Open a recording link", _Tag, "The link comes from POST /api/v1/recordings/{id}/link. Supports byte ranges.")
                    .WithParameter(OpenApiParameterMetadata.Query("download", "True to save the file instead of playing it.", false, OpenApiSchemaMetadata.Boolean()))
                    .WithResponse(200, OpenApiResponseMetadata.Binary("Video.", "video/mp4")).WithResponse(206, OpenApiResponseMetadata.Binary("Part of the video.", "video/mp4")));
            routes.Add(HttpMethod.GET, path + "/live/{file}", RequestTypeEnum.Anonymous, LiveAsync,
                RouteRegistrar.Meta("getLiveFile", "Open a live link", _Tag, "The link comes from POST /api/v1/cameras/{id}/live.").WithResponse(200, OpenApiResponseMetadata.Binary("Playlist or segment.", PlaylistType)));
        }

        #endregion

        #region Private-Methods

        private async Task SnapshotAsync(HttpContextBase context)
        {
            MediaTicket ticket = await RequireTicketAsync(context, MediaTicketKindEnum.Snapshot).ConfigureAwait(false);
            CameraEvent? record = await _Server.Database.Events.ReadAsync(ticket.ResourceId, context.Token).ConfigureAwait(false);
            string? file = record?.SnapshotPath == null ? null : _Server.Cameras.Storage.Resolve(record.SnapshotPath);
            if (file == null || !File.Exists(file)) throw Gone();
            context.Response.StatusCode = 200;
            context.Response.ContentType = "image/jpeg";
            context.Response.Headers["Cache-Control"] = "private, max-age=3600";
            await context.Response.Send(await File.ReadAllBytesAsync(file, context.Token).ConfigureAwait(false), context.Token).ConfigureAwait(false);
        }

        private async Task RecordingAsync(HttpContextBase context)
        {
            MediaTicket ticket = await RequireTicketAsync(context, MediaTicketKindEnum.Recording).ConfigureAwait(false);
            Recording? recording = await _Server.Database.Recordings.ReadAsync(ticket.ResourceId, context.Token).ConfigureAwait(false);
            string? file = recording?.FilePath == null ? null : _Server.Cameras.Storage.Resolve(recording.FilePath);
            if (file == null || !File.Exists(file)) throw Gone();

            using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 65536, true))
            {
                ByteRange range = ByteRange.Parse(context.Request.Headers["Range"], stream.Length);
                context.Response.Headers["Accept-Ranges"] = "bytes";
                context.Response.Headers["Cache-Control"] = "private, max-age=3600";
                if (!range.IsSatisfiable)
                {
                    context.Response.StatusCode = 416;
                    context.Response.Headers["Content-Range"] = "bytes */" + stream.Length.ToString(CultureInfo.InvariantCulture);
                    await context.Response.Send(context.Token).ConfigureAwait(false);
                    return;
                }

                if (RouteHelpers.QueryBool(context, "download") == true)
                    context.Response.Headers["Content-Disposition"] = "attachment; filename=\"wink-" + recording!.StartUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".mp4\"";
                if (range.IsPartial) context.Response.Headers["Content-Range"] = range.ToHeader();
                context.Response.StatusCode = range.IsPartial ? 206 : 200;
                context.Response.ContentType = "video/mp4";
                stream.Seek(range.Start, SeekOrigin.Begin);
                await context.Response.Send(range.Length, stream, context.Token).ConfigureAwait(false);
            }
        }

        private async Task LiveAsync(HttpContextBase context)
        {
            MediaTicket ticket = await RequireTicketAsync(context, MediaTicketKindEnum.Live).ConfigureAwait(false);
            string name = RouteHelpers.Param(context, "file") ?? String.Empty;
            byte[]? data = await _Server.Cameras.Live.ReadFileAsync(ticket.ResourceId, name, context.Token).ConfigureAwait(false);
            if (data == null) throw Gone();
            bool playlist = name.EndsWith(".m3u8", StringComparison.Ordinal);
            context.Response.StatusCode = 200;
            context.Response.ContentType = playlist ? PlaylistType : "video/mp2t";
            context.Response.Headers["Cache-Control"] = playlist ? "no-store" : "private, max-age=30";
            await context.Response.Send(data, context.Token).ConfigureAwait(false);
        }

        private async Task<MediaTicket> RequireTicketAsync(HttpContextBase context, MediaTicketKindEnum kind)
        {
            MediaTicket? ticket = await _Server.Tickets.ReadAsync(RouteHelpers.Param(context, "ticket"), kind, context.Token).ConfigureAwait(false);
            return ticket ?? throw new ApiException(ApiErrorEnum.AuthenticationFailed, 401, "This link has expired or is not valid. Ask for a new one.");
        }

        private static ApiException Gone()
        {
            return new ApiException(ApiErrorEnum.NotFound, 404, "The media is no longer available.");
        }

        #endregion
    }
}
