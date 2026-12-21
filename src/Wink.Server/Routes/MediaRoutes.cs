namespace Wink.Server.Routes
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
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

        /// <summary>
        /// File name of a playback playlist.
        /// </summary>
        public const string PlaybackPlaylist = "index.m3u8";

        /// <summary>
        /// Last part of the resource of a playback link whose playlist grows.
        /// </summary>
        public const string FollowMark = "f";

        /// <summary>
        /// Part of the resource of a playback link whose playlist is in low quality.
        /// </summary>
        public const string LowMark = "l";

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
            routes.Add(HttpMethod.GET, path + "/clip.mp4", RequestTypeEnum.Anonymous, ClipAsync,
                RouteRegistrar.Meta("getClipFile", "Open a clip link", _Tag, "The link comes from POST /api/v1/clips/{id}/link. Supports byte ranges.")
                    .WithParameter(OpenApiParameterMetadata.Query("download", "True to save the file instead of playing it.", false, OpenApiSchemaMetadata.Boolean()))
                    .WithResponse(200, OpenApiResponseMetadata.Binary("Video.", "video/mp4")).WithResponse(206, OpenApiResponseMetadata.Binary("Part of the video.", "video/mp4")));
            routes.Add(HttpMethod.GET, path + "/playback/{file}", RequestTypeEnum.Anonymous, PlaybackAsync,
                RouteRegistrar.Meta("getPlaybackFile", "Open a playback link", _Tag, "The link comes from POST /api/v1/cameras/{id}/playback. Returns the playlist, or byte ranges of the recordings in it.").WithResponse(200, OpenApiResponseMetadata.Binary("Playlist or video.", PlaylistType)));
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

            await SendVideoAsync(context, file, "wink-" + recording!.StartUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)).ConfigureAwait(false);
        }

        private async Task ClipAsync(HttpContextBase context)
        {
            MediaTicket ticket = await RequireTicketAsync(context, MediaTicketKindEnum.Clip).ConfigureAwait(false);
            Clip? clip = await _Server.Database.Clips.ReadAsync(ticket.ResourceId, context.Token).ConfigureAwait(false);
            string? file = clip?.FilePath == null ? null : _Server.Cameras.Storage.Resolve(clip.FilePath);
            if (file == null || !File.Exists(file)) throw Gone();
            await SendVideoAsync(context, file, clip!.Name).ConfigureAwait(false);
        }

        private async Task PlaybackAsync(HttpContextBase context)
        {
            MediaTicket ticket = await RequireTicketAsync(context, MediaTicketKindEnum.Playback).ConfigureAwait(false);
            string name = RouteHelpers.Param(context, "file") ?? String.Empty;
            string[] range = ticket.ResourceId.Split('-');
            DateTime fromUtc = new DateTime(Int64.Parse(range[0], CultureInfo.InvariantCulture), DateTimeKind.Utc);
            DateTime toUtc = new DateTime(Int64.Parse(range[1], CultureInfo.InvariantCulture), DateTimeKind.Utc);
            string viewer = RouteHelpers.Param(context, "ticket") ?? String.Empty;
            bool follow = range.Skip(2).Contains(FollowMark);
            bool low = range.Skip(2).Contains(LowMark);
            if (name.StartsWith(PlaybackService.OpenPrefix, StringComparison.Ordinal))
            {
                byte[]? part = await _Server.Playback.ReadOpenAsync(ticket.CameraId, name, viewer, context.Token).ConfigureAwait(false);
                if (part == null) throw Gone();
                context.Response.StatusCode = 200;
                context.Response.ContentType = "video/mp4";
                context.Response.Headers["Cache-Control"] = "private, max-age=3600";
                await context.Response.Send(part, context.Token).ConfigureAwait(false);
                return;
            }

            if (name == PlaybackPlaylist)
            {
                string? playlist = await _Server.Playback.PlaylistAsync(ticket.CameraId, fromUtc, toUtc, viewer, follow, low, context.Token).ConfigureAwait(false);
                if (playlist == null) throw Gone();
                context.Response.StatusCode = 200;
                context.Response.ContentType = PlaylistType;
                context.Response.Headers["Cache-Control"] = "no-store";
                await context.Response.Send(playlist, context.Token).ConfigureAwait(false);
                return;
            }

            if (name.StartsWith(LowRecordings.NamePrefix, StringComparison.Ordinal) && name.EndsWith(".mp4", StringComparison.Ordinal))
            {
                LowRecording? small = _Server.Cameras.Low.Find(ticket.CameraId, name.Substring(LowRecordings.NamePrefix.Length, name.Length - LowRecordings.NamePrefix.Length - 4));
                string? smallFile = small == null || small.StartUtc >= toUtc || small.EndUtc <= fromUtc ? null : _Server.Cameras.Storage.Resolve(small.FilePath);
                if (smallFile == null || !File.Exists(smallFile)) throw Gone();
                await SendVideoAsync(context, smallFile, small!.Id).ConfigureAwait(false);
                return;
            }

            Recording? recording = name.EndsWith(".mp4", StringComparison.Ordinal) ? await _Server.Database.Recordings.ReadAsync(Path.GetFileNameWithoutExtension(name), context.Token).ConfigureAwait(false) : null;
            string? file = recording?.FilePath == null || recording.CameraId != ticket.CameraId || recording.StartUtc >= toUtc || recording.EndUtc <= fromUtc ? null : _Server.Cameras.Storage.Resolve(recording.FilePath);
            if (file == null || !File.Exists(file)) throw Gone();
            await SendVideoAsync(context, file, recording!.Id).ConfigureAwait(false);
        }

        /// <summary>
        /// Send an MP4 file, or the byte range the request asks for. With ?download=true the browser saves it.
        /// </summary>
        /// <param name="context">HTTP context.</param>
        /// <param name="file">Full path of the file.</param>
        /// <param name="name">File name to save it as, without the extension.</param>
        /// <returns>Task.</returns>
        internal static async Task SendVideoAsync(HttpContextBase context, string file, string name)
        {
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
                {
                    // Headers allow only ASCII, so other characters go in the encoded form that browsers prefer.
                    string ascii = new string(name.Select(c => c < 32 || c > 126 || "\"\\/:*?<>|%".Contains(c) ? '_' : c).ToArray());
                    context.Response.Headers["Content-Disposition"] = "attachment; filename=\"" + ascii + ".mp4\"; filename*=UTF-8''" + Uri.EscapeDataString(name) + ".mp4";
                }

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
