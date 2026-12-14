namespace Wink.Relay.Server.Routes
{
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Server.Classes;

    /// <summary>
    /// The publisher's view of push records. They hold outcomes only, never the alert text.
    /// </summary>
    public class PushRoutes : ResourceRoutes<PushRecord, PushQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<PushRecord, PushQuery> Store
        {
            get
            {
                return Server.Database.Pushes;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        public PushRoutes(RelayContext relay) : base(relay, "pushes", "Push", "Admin")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Admin);
        }

        #endregion
    }
}
