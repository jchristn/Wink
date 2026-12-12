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
        /// Add up the size of all clips.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes.</returns>
        Task<long> TotalBytesAsync(CancellationToken token = default);
    }
}
