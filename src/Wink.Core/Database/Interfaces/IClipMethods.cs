namespace Wink.Core.Database.Interfaces
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for clips.
    /// </summary>
    public interface IClipMethods : IEntityMethods<Clip, ClipQuery>
    {
        /// <summary>
        /// Change only the name, so a clip that is being saved is not disturbed.
        /// </summary>
        /// <param name="id">Identifier.</param>
        /// <param name="name">New name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task RenameAsync(string id, string name, CancellationToken token = default);

        /// <summary>
        /// Share a clip with a public link, or stop sharing it. Changes only the share fields.
        /// </summary>
        /// <param name="id">Identifier.</param>
        /// <param name="shareToken">Key of the link, or null to stop sharing.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task ShareAsync(string id, string? shareToken, CancellationToken token = default);

        /// <summary>
        /// Find the clip behind a public link.
        /// </summary>
        /// <param name="shareToken">Key of the link.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Clip, or null when no clip has that link.</returns>
        Task<Clip?> ReadByShareTokenAsync(string shareToken, CancellationToken token = default);

        /// <summary>
        /// Add up the size of all clips.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes.</returns>
        Task<long> TotalBytesAsync(CancellationToken token = default);
    }
}
