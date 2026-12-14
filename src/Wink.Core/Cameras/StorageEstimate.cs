namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

    /// <summary>
    /// Space that keeping video takes at the rate it arrives now, counting that some cameras delete video without motion
    /// sooner than the rest. The rates come from the video of the last hours.
    /// </summary>
    public class StorageEstimate
    {
        #region Public-Members

        /// <summary>
        /// Hours of recent video that the rates come from. 6.
        /// </summary>
        public const int SampleHours = 6;

        /// <summary>
        /// Hours of recent video that the rate of a camera recording only with motion comes from. 24, so that a quiet night
        /// or a busy evening does not decide the estimate.
        /// </summary>
        public const int MotionSampleHours = 24;

        /// <summary>
        /// Least time a camera's recent video must cover for its rate to count. 10 minutes.
        /// </summary>
        public static readonly TimeSpan MinimumSample = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Rates of the cameras that recorded enough video recently.
        /// </summary>
        public List<CameraVideoRate> Cameras { get; } = new List<CameraVideoRate>();

        /// <summary>
        /// Bytes of video that arrive per hour from every camera, or null when no camera recorded enough to tell.
        /// </summary>
        public long? BytesPerHour
        {
            get
            {
                return Cameras.Count < 1 ? null : Cameras.Sum(c => c.BytesPerHour);
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Measure the rates of every camera from its recent video.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Estimate.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the database or settings are null.</exception>
        public static async Task<StorageEstimate> MeasureAsync(DatabaseDriverBase database, WinkSettings settings, DateTime nowUtc, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(database);
            ArgumentNullException.ThrowIfNull(settings);

            Dictionary<string, Camera> cameras = new Dictionary<string, Camera>(StringComparer.Ordinal);
            CameraQuery query = new CameraQuery { MaxResults = 1000 };
            EnumerationResult<Camera> page;
            do
            {
                page = await database.Cameras.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (Camera camera in page.Objects) cameras[camera.Id] = camera;
                query.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            StorageEstimate estimate = new StorageEstimate();
            Dictionary<int, List<CameraIntake>> shortSamples = new Dictionary<int, List<CameraIntake>>();
            DateTime fromUtc = nowUtc.AddHours(-SampleHours);
            foreach (CameraIntake intake in await database.Recordings.IntakeByCameraAsync(fromUtc, token).ConfigureAwait(false))
            {
                cameras.TryGetValue(intake.CameraId, out Camera? camera);
                if (camera != null && camera.RecordingMode == RecordingModeEnum.Motion) continue;
                if (intake.Covered < MinimumSample) continue;
                int? still = StillHours(camera, settings);
                CameraIntake full = intake;
                TimeSpan motionCovered = intake.Covered;

                // Deleted video without motion can make the sample look shorter than the time the camera recorded. The
                // camera recorded since the start of the sample, or since its oldest video when that is newer.
                if (still != null && intake.LastEndUtc != null)
                {
                    TimeSpanRange? extent = await database.Recordings.ExtentAsync(intake.CameraId, token).ConfigureAwait(false);
                    DateTime since = extent == null || extent.StartUtc < fromUtc ? fromUtc : extent.StartUtc;
                    if (intake.LastEndUtc.Value - since > motionCovered) motionCovered = intake.LastEndUtc.Value - since;
                }

                // Video older than StillHours may already be gone, so all video is measured over the newest StillHours only.
                // With 0, nothing without motion stays long enough to measure, and what is kept is the rate.
                if (still != null && still.Value > 0 && still.Value < SampleHours)
                {
                    if (!shortSamples.TryGetValue(still.Value, out List<CameraIntake>? sample))
                    {
                        sample = await database.Recordings.IntakeByCameraAsync(nowUtc.AddHours(-still.Value), token).ConfigureAwait(false);
                        shortSamples[still.Value] = sample;
                    }

                    CameraIntake? recent = sample.FirstOrDefault(s => s.CameraId == intake.CameraId);
                    if (recent != null && recent.Covered >= MinimumSample) full = recent;
                }

                estimate.Cameras.Add(new CameraVideoRate
                {
                    CameraId = intake.CameraId,
                    BytesPerHour = ReferenceEquals(full, intake) ? (long)(intake.Bytes / motionCovered.TotalHours) : (long)(full.Bytes / full.Covered.TotalHours),
                    MotionBytesPerHour = (long)(intake.MotionBytes / motionCovered.TotalHours),
                    StillHours = still
                });
            }

            // A camera that records only with motion keeps its video in bursts, so its rate is the video with motion over the
            // whole sample, or since its oldest video when that is newer. Video without motion is left out: it is deleted
            // as it is recorded, and it is still there from before the camera was switched to recording only with motion.
            DateTime motionFromUtc = nowUtc.AddHours(-MotionSampleHours);
            foreach (CameraIntake intake in await database.Recordings.IntakeByCameraAsync(motionFromUtc, token).ConfigureAwait(false))
            {
                if (!cameras.TryGetValue(intake.CameraId, out Camera? camera) || camera.RecordingMode != RecordingModeEnum.Motion) continue;
                TimeSpanRange? extent = await database.Recordings.ExtentAsync(intake.CameraId, token).ConfigureAwait(false);
                DateTime since = extent == null || extent.StartUtc < motionFromUtc ? motionFromUtc : extent.StartUtc;
                TimeSpan window = nowUtc - since;
                if (window < MinimumSample) continue;
                long rate = (long)(intake.MotionBytes / window.TotalHours);
                estimate.Cameras.Add(new CameraVideoRate { CameraId = intake.CameraId, BytesPerHour = rate, MotionBytesPerHour = rate, StillHours = null });
            }

            return estimate;
        }

        /// <summary>
        /// Hours that video without motion is kept for a camera, or null when all of its video is kept for the full retention.
        /// Cameras that record only on motion, or that do not watch for motion, keep what they record.
        /// </summary>
        /// <param name="camera">Camera, or null when it is unknown.</param>
        /// <param name="settings">Current settings.</param>
        /// <returns>Hours, or null.</returns>
        public static int? StillHours(Camera? camera, WinkSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (camera == null || camera.StillRetentionHours == null) return null;
            if (camera.RecordingMode != RecordingModeEnum.Continuous) return null;
            if (!settings.Motion.Enable || !camera.MotionEnabled) return null;
            if (camera.StillRetentionHours.Value >= settings.Recording.RetentionHours) return null;
            return camera.StillRetentionHours.Value;
        }

        /// <summary>
        /// Space that the newest hours of video take.
        /// </summary>
        /// <param name="hours">Hours of history.</param>
        /// <returns>Bytes.</returns>
        public long BytesFor(double hours)
        {
            return (long)Cameras.Sum(c => c.BytesFor(hours));
        }

        /// <summary>
        /// Hours of history that fit in some space, at most a limit.
        /// </summary>
        /// <param name="bytes">Space.</param>
        /// <param name="maxHours">Largest answer.</param>
        /// <returns>Hours, or null when no camera has a rate.</returns>
        public double? HoursFor(long bytes, double maxHours)
        {
            if (Cameras.Count < 1) return null;
            if (bytes <= 0 || maxHours <= 0) return 0;
            if (BytesFor(maxHours) <= bytes) return maxHours;

            // The space grows with the hours, so halving finds the answer.
            double low = 0;
            double high = maxHours;
            for (int i = 0; i < 50; i++)
            {
                double middle = (low + high) / 2;
                if (BytesFor(middle) <= bytes) low = middle;
                else high = middle;
            }

            return low;
        }

        #endregion
    }
}
