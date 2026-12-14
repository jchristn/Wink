namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for recordings.
    /// </summary>
    public interface IRecordingMethods : IEntityMethods<Recording, RecordingQuery>
    {
        /// <summary>
        /// Total size of stored recordings.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes.</returns>
        Task<long> TotalBytesAsync(CancellationToken token = default);

        /// <summary>
        /// Video recorded by every camera since a time, to estimate how fast storage fills.
        /// </summary>
        /// <param name="fromUtc">Recordings that start at or after this time count.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes and the time they cover.</returns>
        Task<RecordingIntake> IntakeAsync(DateTime fromUtc, CancellationToken token = default);

        /// <summary>
        /// Video recorded by each camera since a time, with the part that had motion, to estimate the space each needs.
        /// </summary>
        /// <param name="fromUtc">Recordings that start at or after this time count.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One entry for each camera with video in the period.</returns>
        Task<List<CameraIntake>> IntakeByCameraAsync(DateTime fromUtc, CancellationToken token = default);

        /// <summary>
        /// Mark the segments of a camera that overlap a range as having motion.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start of the motion.</param>
        /// <param name="toUtc">End of the motion.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Segments changed.</returns>
        Task<int> MarkMotionAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default);

        /// <summary>
        /// Segments of a camera that overlap a range, oldest first.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start of the range.</param>
        /// <param name="toUtc">End of the range.</param>
        /// <param name="limit">Most segments to return.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Segments.</returns>
        Task<List<Recording>> ReadRangeAsync(string cameraId, DateTime fromUtc, DateTime toUtc, int limit, CancellationToken token = default);

        /// <summary>
        /// Start of the oldest and end of the newest video of a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Range, or null when the camera has no video.</returns>
        Task<TimeSpanRange?> ExtentAsync(string cameraId, CancellationToken token = default);
    }
}
