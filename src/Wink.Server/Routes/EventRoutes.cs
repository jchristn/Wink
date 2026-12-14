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
    /// Camera event routes.
    /// </summary>
    public class EventRoutes : ResourceRoutes<CameraEvent, CameraEventQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<CameraEvent, CameraEventQuery> Store
        {
            get
            {
                return Server.Database.Events;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public EventRoutes(ServerContext server) : base(server, "events", "Event", "Events")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            // Registered first: a fixed path must win over /events/{id}.
            routes.Add(HttpMethod.GET, BasePath + "/summary", RequestTypeEnum.Authenticated, SummaryAsync,
                QueryBinder.Describe(typeof(CameraEventQuery), RouteRegistrar.Meta("summarizeEvents", "Count events over time", Tag, "Returns every bucket in the range, including empty ones. Defaults to the last 24 hours. At most 1000 buckets."))
                    .WithParameter(OpenApiParameterMetadata.Query("bucketMinutes", "Bucket width in minutes, 1 to 10080. Default 60.", false, OpenApiSchemaMetadata.Integer("int32")))
                    .WithResponse(200, RouteRegistrar.Json("Counts.", typeof(EventSummary))));
            routes.Add(HttpMethod.GET, BasePath + "/heatmap", RequestTypeEnum.Authenticated, HeatmapAsync,
                RouteRegistrar.Meta("getEventHeatmap", "Measure motion per camera over time", Tag, "Returns one row per camera, ordered by name and including cameras without motion, with one cell per bucket: the motion events that started in it, the seconds of motion in it, and the highest score. Only motion events count. The start is kept as given, so choose it to line buckets up with local hours or days. Defaults to the last 24 hours. At most 1000 buckets.")
                    .WithParameter(OpenApiParameterMetadata.Query("fromUtc", "Start of the first bucket. Default 24 hours before the end.", false, OpenApiSchemaMetadata.String("date-time")))
                    .WithParameter(OpenApiParameterMetadata.Query("toUtc", "End. Default now.", false, OpenApiSchemaMetadata.String("date-time")))
                    .WithParameter(OpenApiParameterMetadata.Query("bucketMinutes", "Bucket width in minutes, 1 to 10080. Default 60.", false, OpenApiSchemaMetadata.Integer("int32")))
                    .WithParameter(OpenApiParameterMetadata.Query("cameraId", "Only this camera.", false, OpenApiSchemaMetadata.String()))
                    .WithResponse(200, RouteRegistrar.Json("Heatmap.", typeof(EventHeatmap)))
                    .WithResponse(400, RouteRegistrar.Error("The start is not before the end, or the range needs more than 1000 buckets.")));
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.PUT, BasePath + "/{id}/acknowledged", RequestTypeEnum.Authenticated, AcknowledgeAsync,
                Describe("acknowledgeEvent", "Mark an event as reviewed", "Set Acknowledged to false to undo.", typeof(AcknowledgeRequest), 200, typeof(CameraEvent)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the event and its snapshot. Recordings are kept."));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override Task<CameraEvent> PrepareAsync(HttpContextBase context, CameraEvent record)
        {
            if (record.SnapshotPath != null) record.SnapshotUrl = Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Snapshot, record.CameraId, record.Id, "/snapshot.jpg", "image/jpeg").Url;
            return Task.FromResult(record);
        }

        #endregion

        #region Private-Methods

        private async Task SummaryAsync(HttpContextBase context)
        {
            CameraEventQuery query = QueryBinder.Bind<CameraEventQuery>(context);
            await RouteHelpers.JsonAsync(context, 200, await Server.Database.Events.SummarizeAsync(query, RouteHelpers.QueryInt(context, "bucketMinutes") ?? 60, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task HeatmapAsync(HttpContextBase context)
        {
            CameraEventQuery query = QueryBinder.Bind<CameraEventQuery>(context);
            EventHeatmap heatmap = await Server.Database.Events.HeatmapAsync(query.FromUtc, query.ToUtc, RouteHelpers.QueryInt(context, "bucketMinutes") ?? 60, query.CameraId, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, heatmap).ConfigureAwait(false);
        }

        private async Task AcknowledgeAsync(HttpContextBase context)
        {
            CameraEvent record = await FindAsync(context).ConfigureAwait(false);
            await Server.Database.Events.SetAcknowledgedAsync(record.Id, RouteHelpers.Body<AcknowledgeRequest>(context).Acknowledged, RouteHelpers.Context(context).PrincipalName, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, await FindAsync(context).ConfigureAwait(false)).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            CameraEvent record = await FindAsync(context).ConfigureAwait(false);
            Server.Cameras.Storage.DeleteFile(record.SnapshotPath);
            await Store.DeleteAsync(record.Id, context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}
