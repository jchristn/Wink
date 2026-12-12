namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for clips.
    /// </summary>
    public class ClipMethods : ClipMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public ClipMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}
