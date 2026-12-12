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
    /// Audit trail routes. Records cannot be changed or deleted through the API.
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
        /// <param name="server">Server context.</param>
        public AuditRoutes(ServerContext server) : base(server, "audit", "Audit record", "Audit")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
        }

        #endregion

        #region Protected-Methods

        #endregion
    }
}
