namespace Wink.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// List, read, and delete routes that every kind of record shares.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    /// <typeparam name="TQuery">Query type.</typeparam>
    public abstract class ResourceRoutes<T, TQuery> where T : class where TQuery : EnumerationQuery, new()
    {
        #region Protected-Members

        /// <summary>
        /// Server context.
        /// </summary>
        protected ServerContext Server { get; }

        /// <summary>
        /// Storage methods.
        /// </summary>
        protected abstract IEntityMethods<T, TQuery> Store { get; }

        /// <summary>
        /// Plural name in URLs, for example "cameras".
        /// </summary>
        protected string Plural { get; }

        /// <summary>
        /// Singular name for people, for example "Camera".
        /// </summary>
        protected string Singular { get; }

        /// <summary>
        /// OpenAPI tag.
        /// </summary>
        protected string Tag { get; }

        /// <summary>
        /// Path of the list.
        /// </summary>
        protected virtual string BasePath
        {
            get
            {
                return "/api/v1/" + Plural;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        /// <param name="plural">Plural name in URLs.</param>
        /// <param name="singular">Singular name for people.</param>
        /// <param name="tag">OpenAPI tag.</param>
        protected ResourceRoutes(ServerContext server, string plural, string singular, string tag)
        {
            Server = server ?? throw new ArgumentNullException(nameof(server));
            Plural = plural;
            Singular = singular;
            Tag = tag;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        public abstract void Register(RouteRegistrar routes);

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Register the list and read routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        /// <param name="read">Request type.</param>
        protected void RegisterRead(RouteRegistrar routes, RequestTypeEnum read)
        {
            string name = Singular.Replace(" ", String.Empty);
            routes.Add(HttpMethod.GET, BasePath, read, context => EnumerateAsync(context, QueryBinder.Bind<TQuery>(context)),
                QueryBinder.Describe(typeof(TQuery), RouteRegistrar.Meta("list" + name, "List " + Listed(), Tag, "Returns one page."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<T>)))
                    .WithResponse(400, RouteRegistrar.Error("A parameter is not valid.")));

            routes.Add(HttpMethod.POST, BasePath + "/enumerate", read, context => EnumerateAsync(context, RouteHelpers.Body<TQuery>(context)),
                RouteRegistrar.Meta("enumerate" + name, "List " + Listed() + " with a query in the body", Tag, "Returns one page. Takes the same filters as the GET route.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(TQuery), "Paging and filters."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<T>)))
                    .WithResponse(400, RouteRegistrar.Error("A value is not valid.")));

            routes.Add(HttpMethod.GET, BasePath + "/{id}", read, async context =>
            {
                T record = await FindAsync(context).ConfigureAwait(false);
                await RouteHelpers.JsonAsync(context, 200, await PrepareAsync(context, record).ConfigureAwait(false)).ConfigureAwait(false);
            }, RouteRegistrar.Meta("get" + name, "Get " + Article(Singular), Tag, "Returns one record.")
                .WithResponse(200, RouteRegistrar.Json(Singular + ".", typeof(T)))
                .WithResponse(404, RouteRegistrar.Error("Not found.")));
        }

        /// <summary>
        /// Describe a route that takes a JSON body.
        /// </summary>
        /// <param name="operation">Operation identifier.</param>
        /// <param name="summary">Short summary.</param>
        /// <param name="description">Description.</param>
        /// <param name="body">Body type.</param>
        /// <param name="status">Success status.</param>
        /// <param name="result">Result type.</param>
        /// <returns>Metadata.</returns>
        protected OpenApiRouteMetadata Describe(string operation, string summary, string description, Type body, int status, Type result)
        {
            return RouteRegistrar.Meta(operation, summary, Tag, description)
                .WithRequestBody(OpenApiRequestBodyMetadata.Json(OpenApiSchemaFactory.ForRequest(body), "Body.", true))
                .WithResponse(status, RouteRegistrar.Json("Result.", result))
                .WithResponse(400, RouteRegistrar.Error("The body is not valid."));
        }

        /// <summary>
        /// Describe a delete route.
        /// </summary>
        /// <param name="description">Description.</param>
        /// <returns>Metadata.</returns>
        protected OpenApiRouteMetadata DescribeDelete(string description)
        {
            return RouteRegistrar.Meta("delete" + Singular.Replace(" ", String.Empty), "Delete " + Article(Singular), Tag, description)
                .WithResponse(204, OpenApiResponseMetadata.NoContent())
                .WithResponse(404, RouteRegistrar.Error("Not found."));
        }

        /// <summary>
        /// Adjust a record before it is returned.
        /// </summary>
        /// <param name="context">HTTP context.</param>
        /// <param name="record">Record.</param>
        /// <returns>Record.</returns>
        protected virtual Task<T> PrepareAsync(HttpContextBase context, T record)
        {
            return Task.FromResult(record);
        }

        /// <summary>
        /// Read the record named in the URL.
        /// </summary>
        /// <param name="context">HTTP context.</param>
        /// <returns>Record.</returns>
        /// <exception cref="ApiException">Thrown with status 404 when it does not exist or the caller may not see it.</exception>
        protected async Task<T> FindAsync(HttpContextBase context)
        {
            string id = RouteHelpers.Param(context, "id") ?? String.Empty;
            T? record = String.IsNullOrWhiteSpace(id) ? null : await Store.ReadAsync(id, context.Token).ConfigureAwait(false);
            if (record == null) throw ApiException.NotFound(Singular, id);
            return record;
        }

        /// <summary>
        /// Record a change to an identity record, and forget cached permissions.
        /// </summary>
        /// <param name="context">HTTP context.</param>
        /// <param name="resourceType">Kind of resource.</param>
        /// <param name="operation">Operation.</param>
        /// <param name="id">Identifier.</param>
        /// <param name="what">What changed.</param>
        protected void AuditChange(HttpContextBase context, ResourceTypeEnum resourceType, OperationTypeEnum operation, string id, string what)
        {
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.IdentityChanged, AuditOutcomeEnum.Success, what, resourceType, operation, id);
        }

        #endregion

        #region Private-Methods

        private static string Article(string singular)
        {
            string name = singular.ToLowerInvariant();
            return ("aeiou".Contains(name[0]) && !name.StartsWith("user", StringComparison.Ordinal) ? "an " : "a ") + name;
        }

        private string Listed()
        {
            return Plural == "audit" ? "audit records" : Plural == "request-history" ? "captured requests" : Plural;
        }

        private async Task EnumerateAsync(HttpContextBase context, TQuery query)
        {
            EnumerationResult<T> result = await Store.EnumerateAsync(query, context.Token).ConfigureAwait(false);
            List<T> prepared = new List<T>();
            foreach (T record in result.Objects)
            {
                prepared.Add(await PrepareAsync(context, record).ConfigureAwait(false));
            }

            result.Objects = prepared;
            await RouteHelpers.JsonAsync(context, 200, result).ConfigureAwait(false);
        }

        #endregion
    }
}
