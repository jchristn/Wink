namespace Wink.Core.Enums
{
    /// <summary>
    /// Operation a permission covers.
    /// </summary>
    public enum OperationTypeEnum
    {
        /// <summary>
        /// Every operation.
        /// </summary>
        All,

        /// <summary>
        /// Create.
        /// </summary>
        Create,

        /// <summary>
        /// Read.
        /// </summary>
        Read,

        /// <summary>
        /// Update.
        /// </summary>
        Update,

        /// <summary>
        /// Delete.
        /// </summary>
        Delete,

        /// <summary>
        /// Create, update, and delete.
        /// </summary>
        Write,

        /// <summary>
        /// Run an action such as discovery.
        /// </summary>
        Execute,

        /// <summary>
        /// Manage security or configuration.
        /// </summary>
        Admin
    }
}
