namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for cameras.
    /// </summary>
    public interface ICameraMethods : IEntityMethods<Camera, CameraQuery>
    {
        /// <summary>
        /// Update only the connection status, so that a concurrent edit to the camera is not lost.
        /// </summary>
        /// <param name="id">Camera identifier.</param>
        /// <param name="status">Status.</param>
        /// <param name="message">Detail.</param>
        /// <param name="lastSeenUtc">When video was last received, or null to keep the stored value.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetStatusAsync(string id, CameraStatusEnum status, string? message, DateTime? lastSeenUtc, CancellationToken token = default);

        /// <summary>
        /// Store the new address of a camera that discovery saw somewhere else.
        /// </summary>
        /// <param name="id">Camera identifier.</param>
        /// <param name="hostname">New address, or null when the camera is where it should be.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetDetectedHostnameAsync(string id, string? hostname, CancellationToken token = default);
    }
}
