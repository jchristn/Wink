namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Reads cameras through every interface they offer, changes the text on their picture, and keeps their clocks in the
    /// time zone of the household.
    /// </summary>
    public class CameraDeviceService : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Drivers that Wink knows, ONVIF first.
        /// </summary>
        public static IReadOnlyList<ICameraDriver> DefaultDrivers
        {
            get
            {
                return new ICameraDriver[] { new OnvifDriver(), new HikvisionDriver(), new DahuaDriver(), new AxisDriver() };
            }
        }

        /// <summary>
        /// Most difference between a camera clock and the time of the household that still counts as right.
        /// </summary>
        public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(10);

        #endregion

        #region Private-Members

        private const int _MaxLabelLength = 64;
        private static readonly TimeSpan _CheckEvery = TimeSpan.FromHours(6);
        private static readonly TimeSpan _RetryFailedAfter = TimeSpan.FromHours(24);
        private static readonly TimeSpan _Wake = TimeSpan.FromMinutes(5);

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly IReadOnlyList<ICameraDriver> _Drivers;
        private readonly int _WebPort;
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private readonly ConcurrentDictionary<string, DateTime> _Failed = new ConcurrentDictionary<string, DateTime>();
        private readonly SemaphoreSlim _ClockLock = new SemaphoreSlim(1, 1);
        private Task? _Loop = null;
        private string? _CheckedZone = null;
        private DateTime _CheckedUtc = DateTime.MinValue;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Protects camera passwords.</param>
        /// <param name="settings">Live settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="drivers">Drivers, or null for DefaultDrivers.</param>
        /// <param name="webPort">Port of the cameras' web pages. Tests change it.</param>
        public CameraDeviceService(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, LoggingModule logging, IReadOnlyList<ICameraDriver>? drivers = null, int webPort = 80)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Drivers = drivers ?? DefaultDrivers;
            _WebPort = webPort;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a camera now.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What the camera says about itself.</returns>
        public async Task<CameraDevice> ReadAsync(Camera camera, CancellationToken token = default)
        {
            DeviceTarget? target = Target(camera);
            if (target == null) return new CameraDevice { CameraId = camera.Id, Message = "Wink does not know the address of this camera." };
            List<DriverReading> readings = await InspectAsync(target, token).ConfigureAwait(false);
            return Merge(camera, target, readings);
        }

        /// <summary>
        /// Change the camera itself: the text on its picture, its clock, or both.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="request">Changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What the camera says about itself afterwards.</returns>
        /// <exception cref="ArgumentException">Thrown when the request is not valid.</exception>
        /// <exception cref="WinkException">Thrown when the camera cannot make the change.</exception>
        public async Task<CameraDevice> ChangeAsync(Camera camera, CameraDeviceRequest request, CancellationToken token = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            DeviceTarget target = Target(camera) ?? throw new WinkException("Wink does not know the address of this camera.");
            if (request.Label != null)
            {
                string label = request.Label.Trim();
                if (label.Length > _MaxLabelLength) throw new ArgumentException("The text on the picture can have at most " + _MaxLabelLength + " characters.");
                if (label.Any(Char.IsControl)) throw new ArgumentException("The text on the picture cannot have line breaks or control characters.");
                List<DriverReading> readings = await InspectAsync(target, token).ConfigureAwait(false);
                DriverReading reading = LabelReading(readings) ?? throw new WinkException(CannotMessage(readings, "change the text on its picture"));
                await reading.Driver.SetLabelAsync(target, label, token).ConfigureAwait(false);
                _Logging.Info("[Devices] " + camera.Name + ": text on the picture set to '" + label + "' through " + reading.Driver.Name);
            }

            if (request.SetClock)
            {
                CameraClockResult result = await SetClockAsync(camera, token).ConfigureAwait(false);
                if (!result.Success) throw new WinkException(result.Message ?? "The camera did not take the time zone.");
            }

            return await ReadAsync(camera, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Set the camera clock to the time zone of the household, unless it already shows that time.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentException">Thrown when the household has no time zone.</exception>
        public async Task<CameraClockResult> SetClockAsync(Camera camera, CancellationToken token = default)
        {
            string zoneId = _Settings().Cameras.TimeZone ?? throw new ArgumentException("Choose the time zone of the household first.");
            TimeZoneInfo zone = PosixTimeZone.Find(zoneId) ?? throw new ArgumentException("'" + zoneId + "' is not a time zone such as America/Los_Angeles.");
            PosixTimeZone posix = PosixTimeZone.FromId(zoneId);
            CameraClockResult result = new CameraClockResult { CameraId = camera.Id, CameraName = camera.Name };
            DeviceTarget? target = Target(camera);
            if (target == null)
            {
                result.Message = "Wink does not know the address of this camera.";
                return result;
            }

            await _ClockLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                List<DriverReading> readings = await InspectAsync(target, token).ConfigureAwait(false);
                DateTime? before = LocalTime(readings);
                if (before != null && Correct(before.Value, zone))
                {
                    result.Success = true;
                    result.CameraTime = Format(before);
                    return result;
                }

                List<DriverReading> setters = ClockReadings(readings);
                if (setters.Count < 1)
                {
                    result.Message = CannotMessage(readings, "set its clock");
                    return result;
                }

                List<string> problems = new List<string>();
                foreach (DriverReading setter in setters)
                {
                    DeviceClock? original = setter.Report.Clock;
                    List<string> tried = new List<string>();
                    foreach (TimeZoneStyleEnum style in setter.Driver.ClockStyles)
                    {
                        string written = posix.Format(style);
                        bool daylight = posix.HasDaylightTime && style != TimeZoneStyleEnum.GmtNow;
                        if (tried.Contains(written + daylight)) continue;
                        tried.Add(written + daylight);
                        try
                        {
                            await setter.Driver.SetTimeZoneAsync(target, written, daylight, original, token).ConfigureAwait(false);
                        }
                        catch (WinkException ex)
                        {
                            problems.Add(setter.Driver.Name + ": " + ex.Message);
                            continue;
                        }

                        result.Changed = true;
                        await Task.Delay(1000, token).ConfigureAwait(false);
                        DateTime? after = await ReadLocalTimeAsync(target, setter, readings, token).ConfigureAwait(false);
                        result.CameraTime = Format(after);
                        if (after == null)
                        {
                            result.Success = true;
                            result.Message = "The time zone was set to " + written + ", but the camera does not report its time, so Wink could not check it.";
                            _Logging.Info("[Devices] " + camera.Name + ": time zone set to " + written + " through " + setter.Driver.Name + ", not checked");
                            return result;
                        }

                        if (Correct(after.Value, zone))
                        {
                            result.Success = true;
                            _Logging.Info("[Devices] " + camera.Name + ": time zone set to " + written + " through " + setter.Driver.Name);
                            return result;
                        }
                    }

                    // Nothing worked: put back what the camera had, rather than leave the last attempt.
                    if (original?.TimeZone != null && result.Changed)
                    {
                        try
                        {
                            await setter.Driver.SetTimeZoneAsync(target, original.TimeZone, original.DaylightSavings, original, token).ConfigureAwait(false);
                        }
                        catch (WinkException ex)
                        {
                            problems.Add(setter.Driver.Name + ": could not put back " + original.TimeZone + ": " + ex.Message);
                        }
                    }
                }

                result.Message = "The camera did not take the time zone" + (problems.Count > 0 ? ": " + String.Join(" ", problems) : ", and still shows another time.");
                _Logging.Warn("[Devices] " + camera.Name + ": " + result.Message);
                return result;
            }
            finally
            {
                _ClockLock.Release();
            }
        }

        /// <summary>
        /// Set the clocks of every active camera to the time zone of the household.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One result per camera.</returns>
        public async Task<List<CameraClockResult>> SetClocksAsync(CancellationToken token = default)
        {
            List<CameraClockResult> results = new List<CameraClockResult>();
            foreach (Camera camera in await ActiveCamerasAsync(token).ConfigureAwait(false))
            {
                try
                {
                    results.Add(await SetClockAsync(camera, token).ConfigureAwait(false));
                }
                catch (WinkException ex)
                {
                    results.Add(new CameraClockResult { CameraId = camera.Id, CameraName = camera.Name, Message = ex.Message });
                }
            }

            return results;
        }

        /// <summary>
        /// Start checking the camera clocks in the background.
        /// </summary>
        public void Start()
        {
            if (_Loop != null) return;
            _Loop = Task.Run(LoopAsync);
        }

        /// <summary>
        /// Stop checking.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            if (_Loop != null) await _Loop.ConfigureAwait(false);
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            if (_Disposed) return;
            _Disposed = true;
            _Stopping.Cancel();
            _Stopping.Dispose();
            _ClockLock.Dispose();
        }

        #endregion

        #region Private-Methods

        private DeviceTarget? Target(Camera camera)
        {
            string? host = camera.Hostname;
            if (String.IsNullOrWhiteSpace(host) && camera.MainStreamUrl != null) host = StreamUrl.Parse(camera.MainStreamUrl).Host;
            if (String.IsNullOrWhiteSpace(host)) return null;
            return new DeviceTarget
            {
                Hostname = host,
                Port = camera.OnvifPort > 0 ? camera.OnvifPort : 80,
                WebPort = _WebPort,
                Username = camera.Username,
                Password = _Protector.Unprotect(CameraStreams.PasswordPurpose, camera.PasswordEncrypted),
                TimeoutMs = _Settings().Discovery.TimeoutMs,
                Manufacturer = camera.Manufacturer
            };
        }

        private async Task<List<DriverReading>> InspectAsync(DeviceTarget target, CancellationToken token)
        {
            Task<DeviceReport?>[] reads = _Drivers.Select(d => ReadQuietlyAsync(d, target, token)).ToArray();
            DeviceReport?[] reports = await Task.WhenAll(reads).ConfigureAwait(false);
            List<DriverReading> readings = new List<DriverReading>();
            for (int i = 0; i < reports.Length; i++)
            {
                DeviceReport? report = reports[i];
                if (report != null) readings.Add(new DriverReading(_Drivers[i], report));
            }

            return readings;
        }

        private async Task<DeviceReport?> ReadQuietlyAsync(ICameraDriver driver, DeviceTarget target, CancellationToken token)
        {
            try
            {
                return await driver.ReadAsync(target, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WinkException || ex is ArgumentException || ex is InvalidOperationException)
            {
                _Logging.Debug("[Devices] " + driver.Name + " at " + target.Hostname + ": " + ex.Message);
                return null;
            }
        }

        private CameraDevice Merge(Camera camera, DeviceTarget target, List<DriverReading> readings)
        {
            CameraDevice device = new CameraDevice { CameraId = camera.Id, WebUrl = DeviceHttp.Root(target).ToString() };
            foreach (DriverReading reading in readings)
            {
                DeviceReport r = reading.Report;
                device.Manufacturer ??= r.Manufacturer;
                device.Model ??= r.Model;
                device.FirmwareVersion ??= r.FirmwareVersion;
                device.SerialNumber ??= r.SerialNumber;
                device.HardwareId ??= r.HardwareId;
                device.MacAddress ??= r.MacAddress?.ToUpperInvariant();
                device.DeviceName ??= r.DeviceName;
                foreach (string service in r.Services) if (!device.OnvifServices.Contains(service)) device.OnvifServices.Add(service);
                device.Interfaces.Add(r.Interface);
            }

            if (!readings.Any(r => r.Driver is OnvifDriver))
                device.Interfaces.Insert(0, new CameraInterface { Name = OnvifClient.InterfaceName, Message = "The camera did not answer ONVIF on port " + target.Port + "." });

            DriverReading? label = LabelReading(readings);
            device.LabelInterface = label?.Driver.Name;
            device.Label = label?.Report.Label ?? readings.Select(r => r.Report.Label).FirstOrDefault(l => l != null);

            DriverReading? setter = ClockReadings(readings).FirstOrDefault();
            device.ClockInterface = setter?.Driver.Name;
            DeviceClock? shown = (setter?.Report.Clock?.TimeZone != null ? setter.Report.Clock : null) ?? readings.Select(r => r.Report.Clock).FirstOrDefault(c => c?.TimeZone != null);
            device.ClockMode = shown?.Mode ?? readings.Select(r => r.Report.Clock?.Mode).FirstOrDefault(m => m != null);
            device.ClockTimeZone = shown?.TimeZone;
            DateTime? cameraTime = LocalTime(readings);
            device.CameraTime = Format(cameraTime);

            device.TimeZone = _Settings().Cameras.TimeZone;
            TimeZoneInfo? zone = PosixTimeZone.Find(device.TimeZone);
            if (zone != null)
            {
                device.LocalTime = Format(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
                if (cameraTime != null) device.ClockCorrect = Correct(cameraTime.Value, zone);
            }

            if (readings.Count < 1) device.Message = "The camera did not answer. Check that it is on and at " + target.Hostname + ".";
            return device;
        }

        private static DriverReading? LabelReading(List<DriverReading> readings)
        {
            // ONVIF is the standard; a manufacturer's interface fills in when ONVIF cannot.
            return readings.FirstOrDefault(r => r.Report.Interface.CanSetLabel);
        }

        private static List<DriverReading> ClockReadings(List<DriverReading> readings)
        {
            // A manufacturer's interface knows its own time zone format, so it goes first, and ONVIF last.
            return readings.Where(r => r.Report.Interface.CanSetClock && r.Driver.ClockStyles.Length > 0)
                .OrderBy(r => r.Driver is OnvifDriver ? 1 : 0)
                .ToList();
        }

        private static DateTime? LocalTime(List<DriverReading> readings)
        {
            return readings.Select(r => r.Report.Clock?.LocalTime).FirstOrDefault(t => t != null);
        }

        private static async Task<DateTime?> ReadLocalTimeAsync(DeviceTarget target, DriverReading setter, List<DriverReading> readings, CancellationToken token)
        {
            foreach (ICameraDriver driver in new ICameraDriver[] { setter.Driver }.Concat(readings.Select(r => r.Driver).Where(d => d != setter.Driver)))
            {
                try
                {
                    DeviceClock? clock = await driver.ReadClockAsync(target, token).ConfigureAwait(false);
                    if (clock?.LocalTime != null) return clock.LocalTime;
                }
                catch (WinkException)
                {
                }
            }

            return null;
        }

        private static string CannotMessage(List<DriverReading> readings, string what)
        {
            CameraInterface? signIn = readings.Select(r => r.Report.Interface).FirstOrDefault(i => i.NeedsSignIn);
            if (signIn != null) return "The camera did not let Wink " + what + ". " + signIn.Name + ": " + signIn.Message;
            if (readings.Count < 1) return "The camera did not answer.";
            return "None of the ways Wink talks to this camera (" + String.Join(", ", readings.Select(r => r.Driver.Name)) + ") can " + what + ". Use the camera's own web page.";
        }

        private static bool Correct(DateTime cameraLocal, TimeZoneInfo zone)
        {
            DateTime expected = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
            return (cameraLocal - expected).Duration() <= Tolerance;
        }

        private static string? Format(DateTime? value)
        {
            return value?.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private async Task<List<Camera>> ActiveCamerasAsync(CancellationToken token)
        {
            EnumerationResult<Camera> page = await _Database.Cameras.EnumerateAsync(new CameraQuery { Active = true, MaxResults = 1000 }, token).ConfigureAwait(false);
            return page.Objects.Where(c => !c.IsNew).ToList();
        }

        private async Task LoopAsync()
        {
            CancellationToken token = _Stopping.Token;
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), token).ConfigureAwait(false);
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        await CheckAsync(token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException))
                    {
                        _Logging.Warn("[Devices] checking camera clocks failed: " + ex.Message);
                    }

                    await Task.Delay(_Wake, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task CheckAsync(CancellationToken token)
        {
            CameraSettings settings = _Settings().Cameras;
            if (settings.TimeZone == null || !settings.KeepClocksSet || PosixTimeZone.Find(settings.TimeZone) == null) return;
            bool due = settings.TimeZone != _CheckedZone || DateTime.UtcNow - _CheckedUtc >= _CheckEvery;
            if (!due) return;
            _CheckedZone = settings.TimeZone;
            _CheckedUtc = DateTime.UtcNow;

            foreach (Camera camera in await ActiveCamerasAsync(token).ConfigureAwait(false))
            {
                // A camera that would not take the zone is not asked again for a day, so its log stays quiet.
                string key = camera.Id + "|" + settings.TimeZone;
                DateTime until;
                if (_Failed.TryGetValue(key, out until) && until > DateTime.UtcNow) continue;
                try
                {
                    CameraClockResult result = await SetClockAsync(camera, token).ConfigureAwait(false);
                    if (result.Success) _Failed.TryRemove(key, out _);
                    else _Failed[key] = DateTime.UtcNow + _RetryFailedAfter;
                }
                catch (WinkException ex)
                {
                    _Failed[key] = DateTime.UtcNow + _RetryFailedAfter;
                    _Logging.Debug("[Devices] " + camera.Name + ": " + ex.Message);
                }
            }
        }

        #endregion
    }
}
