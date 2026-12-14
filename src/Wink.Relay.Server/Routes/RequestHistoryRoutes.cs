namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Captured request routes, for the publisher. Capture is off unless RequestHistory.Enable is on.
    /// </summary>
    public class RequestHistoryRoutes : ResourceRoutes<RequestHistoryEntry, RequestHistoryQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<RequestHistoryEntry, RequestHistoryQuery> Store
        {
            get
            {
                return Server.Database.RequestHistory;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public RequestHistoryRoutes(RelayContext server) : base(server, "request-history", "Request", "Request History")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            // Registered first: a fixed path must win over /request-history/{id}.
            routes.Add(HttpMethod.GET, BasePath + "/summary", RequestTypeEnum.Admin, SummaryAsync,
                QueryBinder.Describe(typeof(RequestHistoryQuery), RouteRegistrar.Meta("summarizeRequestHistory", "Count requests over time", Tag, "Returns every bucket in the range, including empty ones. Defaults to the last 24 hours. At most 1000 buckets."))
                    .WithParameter(OpenApiParameterMetadata.Query("bucketMinutes", "Bucket width in minutes, 1 to 10080. Default 60.", false, OpenApiSchemaMetadata.Integer("int32")))
                    .WithResponse(200, RouteRegistrar.Json("Counts.", typeof(RequestHistorySummary))));
            RegisterRead(routes, RequestTypeEnum.Admin);
            routes.Add(HttpMethod.DELETE, BasePath, RequestTypeEnum.Admin, DeleteManyAsync,
                QueryBinder.Describe(typeof(RequestHistoryQuery), RouteRegistrar.Meta("deleteRequestHistory", "Delete captured requests", Tag, "Deletes every request that matches the filters, or all of them without filters."))
                    .WithResponse(200, RouteRegistrar.Json("Number deleted.", typeof(DeleteResult))));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Admin, DeleteAsync, DescribeDelete("Deletes one captured request."));
        }

        #endregion

        #region Protected-Members-and-Methods

        /// <inheritdoc />
        protected override string BasePath
        {
            get
            {
                return "/v1.0/api/request-history";
            }
        }

        #endregion

        #region Private-Methods

        private async Task SummaryAsync(HttpContextBase context)
        {
            RequestHistoryQuery query = QueryBinder.Bind<RequestHistoryQuery>(context);
            int bucket = RouteHelpers.QueryInt(context, "bucketMinutes") ?? 60;
            await RouteHelpers.JsonAsync(context, 200, await Server.Database.RequestHistory.SummarizeAsync(query, bucket, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            RequestHistoryEntry entry = await FindAsync(context).ConfigureAwait(false);
            await Store.DeleteAsync(entry.Id, context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task DeleteManyAsync(HttpContextBase context)
        {
            int deleted = await Server.Database.RequestHistory.DeleteManyAsync(QueryBinder.Bind<RequestHistoryQuery>(context), context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, new DeleteResult { DeletedCount = deleted }).ConfigureAwait(false);
        }

        #endregion
    }
}
