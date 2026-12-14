namespace Wink.Core.Cameras.Devices
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// One way to talk to a camera, such as ONVIF or a manufacturer's web interface.
    /// </summary>
    public interface ICameraDriver
    {
        /// <summary>
        /// Name, as reported to people.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Ways of writing a time zone that the interface may accept, the most likely first. Empty when it cannot set the clock.
        /// </summary>
        TimeZoneStyleEnum[] ClockStyles { get; }

        /// <summary>
        /// Read what the interface can see. Never throws for a camera that does not answer.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report, or null when the camera does not have this interface.</returns>
        Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token);

        /// <summary>
        /// Change the text on the picture.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <param name="label">Text.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetLabelAsync(DeviceTarget target, string label, CancellationToken token);

        /// <summary>
        /// Read the camera clock.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Clock, or null when unknown.</returns>
        Task<DeviceClock?> ReadClockAsync(DeviceTarget target, CancellationToken token);

        /// <summary>
        /// Set the time zone of the camera clock.
        /// </summary>
        /// <param name="target">Camera.</param>
        /// <param name="timeZone">Time zone, written in one of the ClockStyles.</param>
        /// <param name="daylightSavings">Whether the zone has daylight saving time.</param>
        /// <param name="current">The clock as read before, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token);
    }
}
