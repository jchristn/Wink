namespace Wink.Core.Cameras.Devices
{
    /// <summary>
    /// What one driver read from a camera.
    /// </summary>
    public class DriverReading
    {
        /// <summary>
        /// Driver.
        /// </summary>
        public ICameraDriver Driver { get; set; }

        /// <summary>
        /// Report.
        /// </summary>
        public DeviceReport Report { get; set; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Driver.</param>
        /// <param name="report">Report.</param>
        public DriverReading(ICameraDriver driver, DeviceReport report)
        {
            Driver = driver;
            Report = report;
        }
    }
}
