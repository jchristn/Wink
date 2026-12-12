namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Session routes.
    /// </summary>
    public class SessionRoutes : ResourceRoutes<AuthSession, AuthSessionQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<AuthSession, AuthSessionQuery> Store
        {
            get
            {
                return Server.Database.Sessions;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public SessionRoutes(ServerContext server) : base(server, "sessions", "Session", "Identity")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Revokes the session. The record is kept for a week after it expires."));
        }

        #endregion

        #region Private-Methods

        private async Task DeleteAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            AuthSession session = await FindAsync(context).ConfigureAwait(false);
            await Server.Database.Sessions.RevokeAsync(session.Id, "Revoked by " + ctx.PrincipalName, context.Token).ConfigureAwait(false);
            Server.Audit.Record(ctx, AuditEventTypeEnum.SessionRevoked, AuditOutcomeEnum.Success, null, ResourceTypeEnum.Session, OperationTypeEnum.Delete, session.Id);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}
