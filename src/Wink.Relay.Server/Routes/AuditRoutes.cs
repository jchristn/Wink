namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// The audit trail, for the publisher. Records cannot be changed; old ones can be deleted.
    /// </summary>
    public class AuditRoutes : ResourceRoutes<AuditRecord, AuditRecordQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<AuditRecord, AuditRecordQuery> Store
        {
            get
            {
                return Server.Database.AuditRecords;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        public AuditRoutes(RelayContext relay) : base(relay, "audit", "Audit record", "Admin")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Admin);
            routes.Add(HttpMethod.DELETE, BasePath, RequestTypeEnum.Admin, DeleteBeforeAsync,
                RouteRegistrar.Meta("deleteAuditRecords", "Delete old audit records", Tag, "Deletes records created before the given time. The deletion is itself audited.")
                    .WithParameter(OpenApiParameterMetadata.Query("before", "Delete records created before this time (ISO 8601).", true, OpenApiSchemaMetadata.String("date-time")))
                    .WithResponse(200, RouteRegistrar.Json("Number deleted.", typeof(DeleteResult)))
                    .WithResponse(400, RouteRegistrar.Error("The before parameter is missing or not a time.")));
        }

        #endregion

        #region Private-Methods

        private async Task DeleteBeforeAsync(HttpContextBase context)
        {
            DateTime before = RouteHelpers.QueryDate(context, "before") ?? throw new ArgumentException("Query parameter 'before' is required.");
            int deleted = await Server.Database.AuditRecords.PruneAsync(before, context.Token).ConfigureAwait(false);
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.AuditDeleted, AuditResultEnum.Success, deleted + " record(s) created before " + before.ToString("o"));
            await RouteHelpers.JsonAsync(context, 200, new DeleteResult { DeletedCount = deleted }).ConfigureAwait(false);
        }

        #endregion
    }
}
