namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for clips.
    /// </summary>
    public class ClipMethods : ClipMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public ClipMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}
