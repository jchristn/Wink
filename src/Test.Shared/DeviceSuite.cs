namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Cameras.Devices;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// The cameras themselves: details, the text on the picture, and the clock, over ONVIF and manufacturer interfaces.
    /// </summary>
    public static class DeviceSuite
    {
        private const string _Id = "Device";
        private const string _Zone = "Asia/Kolkata";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Camera devices", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Zones", "Time zones are written as POSIX, Hikvision, and GMT offsets, from the zone files", ZonesAsync),
                new TestCaseDescriptor(_Id, "Onvif", "ONVIF details are read, the picture text changes, and the clock is set in a format the camera reads", OnvifAsync),
                new TestCaseDescriptor(_Id, "Refused", "A camera that reads no time zone format is put back as it was", RefusedAsync),
                new TestCaseDescriptor(_Id, "Hikvision", "Hikvision ISAPI reads details, changes the text and the time zone, and needs the password", HikvisionAsync),
                new TestCaseDescriptor(_Id, "Dahua", "The Dahua interface changes the text when ONVIF cannot, and the clock goes over ONVIF", DahuaAsync),
                new TestCaseDescriptor(_Id, "Routes", "The API reads the camera, changes it, and sets every clock with the time zone saved in settings", RoutesAsync)
            });
        }

        private static Task ZonesAsync(CancellationToken ct)
        {
            PosixTimeZone pacific = PosixTimeZone.FromId("America/Los_Angeles");
            Check.Equal("PST8PDT,M3.2.0,M11.1.0", pacific.Format(TimeZoneStyleEnum.Posix), "POSIX");
            Check.Equal("PST+8:00:00PDT01:00:00,M3.2.0/02:00:00,M11.1.0/02:00:00", pacific.Format(TimeZoneStyleEnum.Hikvision), "Hikvision");
            Check.Equal("GMT-08:00", pacific.Format(TimeZoneStyleEnum.Gmt), "GMT");
            Check.Equal("UTC-08:00", pacific.Format(TimeZoneStyleEnum.Utc), "UTC");
            Check.True(pacific.Format(TimeZoneStyleEnum.GmtNow) == "GMT-08:00" || pacific.Format(TimeZoneStyleEnum.GmtNow) == "GMT-07:00", "offset now");
            string berlin = PosixTimeZone.FromId("Europe/Berlin").Format(TimeZoneStyleEnum.Posix);
            if (OperatingSystem.IsWindows())
            {
                // Windows has no zone files, so the short names are made from its long ones ("W. Europe Standard Time").
                // Cameras use the offsets and the dates of the changes, which must still match.
                PosixTimeZone? read = PosixTimeZone.Parse(berlin);
                Check.True(read != null && read.StandardOffset == TimeSpan.FromHours(1) && read.DaylightOffset == TimeSpan.FromHours(2) && read.DaylightStart == "M3.5.0" && read.DaylightEnd == "M10.5.0/3", "Berlin: " + berlin);
            }
            else
            {
                Check.Equal("CET-1CEST,M3.5.0,M10.5.0/3", berlin, "Berlin");
            }
            Check.Equal("GMT+05:30", PosixTimeZone.FromId(_Zone).Format(TimeZoneStyleEnum.Gmt), "half hours");
            string saoPaulo = PosixTimeZone.FromId("America/Sao_Paulo").Format(TimeZoneStyleEnum.Posix);
            if (OperatingSystem.IsWindows())
            {
                // The zone file names it <-03>, which cameras do not read; Windows names it from "E. South America Standard Time".
                PosixTimeZone? read = PosixTimeZone.Parse(saoPaulo);
                Check.True(read != null && read.StandardOffset == TimeSpan.FromHours(-3) && !read.HasDaylightTime, "Sao Paulo: " + saoPaulo);
            }
            else
            {
                Check.Equal("STD3", saoPaulo, "numeric names become letters");
            }
            PosixTimeZone? parsed = PosixTimeZone.Parse("EST5EDT");
            Check.True(parsed != null && parsed.StandardOffset == TimeSpan.FromHours(-5) && parsed.DaylightOffset == TimeSpan.FromHours(-4) && parsed.HasDaylightTime, "default rules");
            Check.True(PosixTimeZone.Parse("GMT-05:00 nonsense") == null && PosixTimeZone.Find("Mars/Olympus") == null && PosixTimeZone.Find("../etc/passwd") == null, "refused");
            Check.Throws<ArgumentException>(() => PosixTimeZone.FromId("Nowhere/Town"), "unknown zone");
            return Task.CompletedTask;
        }

        private static async Task OnvifAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false, OsdText = "DRIVEWAY" })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                using (CameraDeviceService service = Service(db, settings, device))
                {
                    Camera camera = Camera(device);
                    CameraDevice read = await service.ReadAsync(camera, ct).ConfigureAwait(false);
                    Check.True(read.Manufacturer == "Acme" && read.Model == "PoE-4K" && read.SerialNumber == "SN-42" && read.MacAddress == "00:40:7F:00:00:01", "details");
                    Check.True(read.OnvifServices.SequenceEqual(new string[] { "Device 2.6", "Media 2.6" }), "services: " + String.Join(", ", read.OnvifServices));
                    Check.True(read.Label == "DRIVEWAY" && read.LabelInterface == OnvifClient.InterfaceName, "label");
                    Check.True(read.ClockTimeZone == "GMT-05:00" && read.ClockMode == "NTP" && read.ClockInterface == OnvifClient.InterfaceName && read.CameraTime != null, "clock");
                    Check.True(read.TimeZone == null && read.ClockCorrect == null, "no household zone yet");
                    Check.Equal("http://127.0.0.1:" + device.OnvifPort + "/", read.WebUrl, "web page");
                    Check.True(read.Interfaces.Count == 1 && read.Interfaces[0].Answered, "only ONVIF answers");

                    CameraDevice renamed = await service.ChangeAsync(camera, new CameraDeviceRequest { Label = " Front Porch " }, ct).ConfigureAwait(false);
                    Check.True(device.OsdText == "Front Porch" && renamed.Label == "Front Porch", "label changed");
                    await Check.ThrowsAsync<ArgumentException>(() => service.ChangeAsync(camera, new CameraDeviceRequest { Label = new string('x', 65) }, ct), "too long").ConfigureAwait(false);
                    await Check.ThrowsAsync<ArgumentException>(() => service.SetClockAsync(camera, ct), "needs a household zone").ConfigureAwait(false);

                    settings.Cameras.TimeZone = _Zone;
                    CameraClockResult result = await service.SetClockAsync(camera, ct).ConfigureAwait(false);
                    Check.True(result.Success && result.Changed && device.TimeZone == "GMT+05:30" && device.ClockOffset == new TimeSpan(5, 30, 0), "set as a GMT offset, after POSIX was not read: " + result.Message + " " + device.TimeZone);
                    CameraClockResult again = await service.SetClockAsync(camera, ct).ConfigureAwait(false);
                    Check.True(again.Success && !again.Changed, "a right clock is left alone");
                    Check.True((await service.ReadAsync(camera, ct).ConfigureAwait(false)).ClockCorrect == true, "correct");

                    device.ReadsPosix = true;
                    device.TimeZone = "GMT-05:00";
                    device.ClockOffset = TimeSpan.FromHours(-5);
                    Check.True((await service.SetClockAsync(camera, ct).ConfigureAwait(false)).Success && device.TimeZone == "IST-5:30", "POSIX first: " + device.TimeZone);
                }
            }
        }

        private static async Task RefusedAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                settings.Cameras.TimeZone = _Zone;
                using (CameraDeviceService service = new CameraDeviceService(db, new SecretProtector(SecretProtector.GenerateKey()), () => settings, Log(), new ICameraDriver[] { new PosixOnlyDriver() }, device.OnvifPort))
                {
                    CameraClockResult result = await service.SetClockAsync(Camera(device), ct).ConfigureAwait(false);
                    Check.True(!result.Success && result.Changed && result.Message != null, "failed: " + result.Message);
                    Check.True(device.TimeZone == "GMT-05:00" && device.ClockOffset == TimeSpan.FromHours(-5), "put back: " + device.TimeZone);
                    await Check.ThrowsAsync<WinkException>(() => service.ChangeAsync(Camera(device), new CameraDeviceRequest { Label = "x" }, ct), "no text to change").ConfigureAwait(false);
                }
            }
        }

        private static async Task HikvisionAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false, Vendor = "Hikvision" })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                settings.Cameras.TimeZone = _Zone;
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                using (CameraDeviceService service = new CameraDeviceService(db, protector, () => settings, Log(), null, device.OnvifPort))
                {
                    Camera open = Camera(device);
                    CameraDevice anonymous = await service.ReadAsync(open, ct).ConfigureAwait(false);
                    CameraInterface? hik = anonymous.Interfaces.FirstOrDefault(i => i.Name == HikvisionDriver.InterfaceName);
                    Check.True(hik != null && hik.NeedsSignIn && hik.Message!.Contains("Sign in", StringComparison.Ordinal) && anonymous.LabelInterface == null, "found by its sign-in page, and needs the password");
                    string refused = (await Check.ThrowsAsync<WinkException>(() => service.ChangeAsync(open, new CameraDeviceRequest { Label = "x" }, ct), "no way to change the text").ConfigureAwait(false)).Message;
                    Check.True(refused.Contains(HikvisionDriver.InterfaceName, StringComparison.Ordinal), "says why: " + refused);

                    Camera signedIn = Camera(device);
                    signedIn.Username = "viewer";
                    signedIn.PasswordEncrypted = protector.Protect(CameraStreams.PasswordPurpose, "p@ss/word");
                    CameraDevice read = await service.ReadAsync(signedIn, ct).ConfigureAwait(false);
                    Check.True(read.DeviceName == "Porch" && read.MacAddress == "00:40:7F:00:00:01" && read.Label == "CAMERA 01" && read.LabelInterface == HikvisionDriver.InterfaceName && read.ClockInterface == HikvisionDriver.InterfaceName, "read through ISAPI");
                    await service.ChangeAsync(signedIn, new CameraDeviceRequest { Label = "Garage <side>" }, ct).ConfigureAwait(false);
                    Check.Equal("Garage &lt;side&gt;", device.ChannelName, "name sent as XML");
                    CameraClockResult result = await service.SetClockAsync(signedIn, ct).ConfigureAwait(false);
                    Check.True(result.Success && device.TimeZone == "IST-5:30:00", "time zone in the Hikvision format: " + device.TimeZone + " " + result.Message);
                }
            }
        }

        private static async Task DahuaAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false, Vendor = "Dahua" })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                settings.Cameras.TimeZone = _Zone;
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                using (CameraDeviceService service = new CameraDeviceService(db, protector, () => settings, Log(), null, device.OnvifPort))
                {
                    Camera camera = Camera(device);
                    camera.Username = "viewer";
                    camera.PasswordEncrypted = protector.Protect(CameraStreams.PasswordPurpose, "p@ss/word");
                    CameraDevice read = await service.ReadAsync(camera, ct).ConfigureAwait(false);
                    Check.True(read.Label == "CAMERA 01" && read.LabelInterface == DahuaDriver.InterfaceName && read.ClockInterface == OnvifClient.InterfaceName, "label through Dahua, clock through ONVIF");
                    await service.ChangeAsync(camera, new CameraDeviceRequest { Label = "Back Yard", SetClock = true }, ct).ConfigureAwait(false);
                    Check.True(device.ChannelName == "Back Yard" && device.TimeZone == "GMT+05:30", "both changed: " + device.ChannelName + " " + device.TimeZone);
                }
            }
        }

        private static async Task RoutesAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false, OsdText = "DRIVEWAY" })
            using (ServerFixture f = await ServerFixture.StartAsync(null, new StubDescriber(), ct, false, new DiscoveryOptions { WebPort = device.OnvifPort, OnvifPorts = new int[] { device.OnvifPort }, UseMulticast = false }).ConfigureAwait(false))
            {
                string key = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await f.Server.Context.Database.Cameras.CreateAsync(Camera(device), ct).ConfigureAwait(false);
                Camera listed = await f.JsonAsync<Camera>(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal("http://127.0.0.1/", listed.WebUrl, "web page of the camera");

                string path = "/api/v1/cameras/" + camera.Id + "/device";
                CameraDevice read = await f.JsonAsync<CameraDevice>(HttpMethod.Get, path, key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(read.Label == "DRIVEWAY" && read.Model == "PoE-4K", "read");
                await f.ExpectAsync(HttpMethod.Get, path, null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Put, path, key, new CameraDeviceRequest { SetClock = true }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                CameraDevice changed = await f.JsonAsync<CameraDevice>(HttpMethod.Put, path, key, new CameraDeviceRequest { Label = "Porch" }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(changed.Label == "Porch" && device.OsdText == "Porch", "changed");

                await f.ExpectAsync(HttpMethod.Post, "/api/v1/cameras/clocks", key, new CameraClocksRequest { TimeZone = "Nowhere/Town" }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                List<CameraClockResult> results = await f.JsonAsync<List<CameraClockResult>>(HttpMethod.Post, "/api/v1/cameras/clocks", key, new CameraClocksRequest { TimeZone = _Zone }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(results.Count == 1 && results[0].Success && results[0].CameraName == camera.Name, "every clock set");
                Check.True(f.Settings.Settings.Cameras.TimeZone == _Zone && device.TimeZone == "GMT+05:30", "saved and set");
                Check.True((await f.JsonAsync<CameraDevice>(HttpMethod.Get, path, key, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).ClockCorrect == true, "correct now");
            }
        }

        private static Camera Camera(FakeNetworkCamera device)
        {
            return new Camera { Name = "Driveway", Hostname = "127.0.0.1", OnvifPort = device.OnvifPort, Active = true, RecordingMode = RecordingModeEnum.Off };
        }

        private static CameraDeviceService Service(DatabaseDriverBase db, WinkSettings settings, FakeNetworkCamera device)
        {
            return new CameraDeviceService(db, new SecretProtector(SecretProtector.GenerateKey()), () => settings, Log(), null, device.OnvifPort);
        }

        private static Task<DatabaseDriverBase> OpenAsync(CancellationToken ct)
        {
            return DatabaseDriverFactory.CreateAndInitializeAsync(DatabaseTargets.Settings(DatabaseTypeEnum.Sqlite), ct);
        }

        private static WinkSettings Settings()
        {
            WinkSettings settings = new WinkSettings();
            settings.Discovery.TimeoutMs = 1000;
            return settings;
        }

        private static LoggingModule Log()
        {
            LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            return logging;
        }
    }
}
