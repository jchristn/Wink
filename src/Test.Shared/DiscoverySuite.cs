namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Camera discovery against a simulated camera on 127.0.0.1. Nothing here touches the real network.
    /// </summary>
    public static class DiscoverySuite
    {
        private const string _Id = "Discovery";
        private const string _Home = "127.0.0.1";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Camera discovery", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Networks", "Networks are read, limited to private ones of a sensible size, and listed without network and broadcast addresses", NetworksAsync),
                new TestCaseDescriptor(_Id, "Learning", "The home network is learned from requests, but Docker's networks, public addresses, and names are not", LearningAsync),
                new TestCaseDescriptor(_Id, "Remembering", "Learned networks survive a restart, a damaged file does no harm, and the networks of known cameras are searched", RememberingAsync),
                new TestCaseDescriptor(_Id, "Parts", "A large network is tried in parts, and known cameras are looked at every time", PartsAsync),
                new TestCaseDescriptor(_Id, "Announcements", "Make, model, and identifier are read from an announcement, and printers are ignored", AnnouncementsAsync),
                new TestCaseDescriptor(_Id, "Streams", "The largest stream records, and a smaller one of usable size is used for live view", StreamsAsync),
                new TestCaseDescriptor(_Id, "Lifecycle", "A camera appears, goes offline and back, refuses a wrong password, and gets its streams after the right one", LifecycleAsync),
                new TestCaseDescriptor(_Id, "Moved", "A camera at a new address is recognised, and its stored password is not sent there", MovedAsync),
                new TestCaseDescriptor(_Id, "Inactive", "A camera that is turned off stays known and untouched", InactiveAsync),
                new TestCaseDescriptor(_Id, "Open", "A camera without a password starts at once, unless its video needs one", OpenCameraAsync),
                new TestCaseDescriptor(_Id, "VideoOnly", "A camera that does not announce itself is found by its ports, and an open port alone is not a camera", VideoOnlyAsync),
                new TestCaseDescriptor(_Id, "Background", "The loop searches by itself, searches again soon when a network is learned, and stops promptly", BackgroundAsync),
                new TestCaseDescriptor(_Id, "Routes", "The API reports the status and saves networks", RoutesAsync),
                new TestCaseDescriptor(_Id, "SignInRoute", "Through the API, a search adds the camera and a sign-in fills it in", SignInRouteAsync)
            });
        }

        private static Task NetworksAsync(CancellationToken ct)
        {
            NetworkRange home = NetworkRange.Parse(" 192.168.1.20/24 ");
            List<IPAddress> addresses = home.Addresses();
            Check.Equal("192.168.1.0/24", home.ToString(), "normalised");
            Check.Equal(254, addresses.Count, "addresses");
            Check.True(addresses[0].ToString() == "192.168.1.1" && addresses[253].ToString() == "192.168.1.254", "first and last");
            Check.Equal("10.0.0.5/32", NetworkRange.Parse("10.0.0.5").ToString(), "single address");
            Check.Equal(1, NetworkRange.Parse("10.0.0.5").Addresses().Count, "single address count");
            Check.Equal(2, NetworkRange.Parse("10.0.0.4/31").Addresses().Count, "pair");
            Check.Equal(4094, NetworkRange.Parse("10.1.0.0/20").Addresses().Count, "largest");
            Check.True(home.Contains(IPAddress.Parse("192.168.1.255")) && !home.Contains(IPAddress.Parse("192.168.2.1")), "contains");
            Check.True(home.Contains(NetworkRange.Parse("192.168.1.128/25")) && !NetworkRange.Parse("192.168.1.128/25").Contains(home), "contains a network");
            foreach (string bad in new string[] { "", "cameras", "192.168.1", "10", "192.168.1.0/", "192.168.1.0/33", "192.168.1.0/-1", "192.168.1.0/24/1", "10.0.0.0/19", "0.0.0.0/0", "8.8.8.0/24", "172.32.0.0/24", "fe80::1/64", "192.168.1.300/24" })
            {
                Check.True(NetworkRange.TryParse(bad) == null, "refused: " + bad);
                Check.Throws<ArgumentException>(() => NetworkRange.Parse(bad), "refused: " + bad);
            }

            Check.True(NetworkRange.TryParse(null) == null, "null");
            return Task.CompletedTask;
        }

        private static Task LearningAsync(CancellationToken ct)
        {
            WinkSettings settings = new WinkSettings();
            DiscoveryOptions options = new DiscoveryOptions { InterfaceNetworks = new List<IPNetwork> { IPNetwork.Parse("172.18.0.0/16") } };
            DiscoveryNetworks networks = new DiscoveryNetworks(() => settings, options, Log());
            Check.Equal(0, networks.Current().Count, "Docker's network is not searched");
            Check.True(!networks.LearnFrom("127.0.0.1:8800", "localhost:8800", "wink.example.com", "172.18.0.1", "192.168.65.1", "8.8.8.8", "[::1]:8800", null, "", "999.1.1.1", "10"), "nothing to learn");
            Check.True(networks.LearnFrom("192.168.1.10:8800", "172.18.0.1"), "host header");
            Check.True(!networks.LearnFrom("192.168.1.10:8800", "192.168.1.77"), "same network again");
            Check.True(networks.LearnFrom("10.0.7.5, 172.18.0.1"), "forwarded list");
            Check.True(networks.LearnFrom("::ffff:192.168.50.2"), "IPv4 written as IPv6");
            Check.True(networks.LearnFrom("192.168.51.2") && !networks.LearnFrom("192.168.52.2"), "four at most");
            Check.Equal("192.168.1.0/24 10.0.7.0/24 192.168.50.0/24 192.168.51.0/24", String.Join(" ", networks.Current()), "learned");

            settings.Discovery.LearnFromRequests = false;
            Check.Equal(0, networks.Current().Count, "learning turned off");
            settings.Discovery.Subnets = new List<string> { "192.168.1.0/25", "192.168.0.0/22", "nonsense" };
            Check.Equal("192.168.0.0/22", String.Join(" ", networks.Current()), "overlapping networks are joined");

            options.InterfaceNetworks = new List<IPNetwork> { IPNetwork.Parse("192.168.1.0/24"), IPNetwork.Parse("192.168.65.0/24"), IPNetwork.Parse("192.168.96.0/20"), IPNetwork.Parse("8.8.8.0/24"), IPNetwork.Parse("10.8.0.2/32") };
            Check.Equal("192.168.1.0/24", String.Join(" ", new DiscoveryNetworks(() => new WinkSettings(), options, Log()).Current()), "own networks");
            return Task.CompletedTask;
        }

        private static Task RememberingAsync(CancellationToken ct)
        {
            WinkSettings settings = new WinkSettings();
            DiscoveryOptions options = new DiscoveryOptions { InterfaceNetworks = new List<IPNetwork>() };
            string directory = Path.Combine(TestEnvironment.Root, "networks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, "networks.json");

            DiscoveryNetworks first = Networks();
            Check.True(first.Current().Count == 0 && !File.Exists(file), "a missing file");
            Check.True(first.LearnFrom("192.168.1.10") && first.LearnFrom("192.168.2.10"), "learned");
            DateTime written = File.GetLastWriteTimeUtc(file);
            first.LearnFrom("192.168.1.11");
            Check.Equal(written, File.GetLastWriteTimeUtc(file), "written only when the list changes");

            DiscoveryNetworks second = Networks();
            Check.Equal("192.168.1.0/24 192.168.2.0/24", String.Join(" ", second.Current()), "after a restart");
            Check.True(!second.LearnFrom("192.168.1.10"), "nothing new");
            Check.True(second.LearnFrom("192.168.3.10") && second.LearnFrom("192.168.4.10") && second.LearnFrom("192.168.5.10"), "room for new networks");
            Check.Equal("192.168.1.0/24 192.168.3.0/24 192.168.4.0/24 192.168.5.0/24", String.Join(" ", Networks().Current()), "the network that nobody uses any more made room");

            foreach (string bad in new string[] { "{", "", "null", "{\"a\":1}", "[\"8.8.8.0/24\", \"192.168.65.0/24\", \"10.0.0.0/20\", \"x\", null]" })
            {
                File.WriteAllText(file, bad);
                Check.Equal(0, Networks().Current().Count, "damaged file: " + bad);
            }

            first.SetCameras(new IPAddress[] { IPAddress.Parse("192.168.1.30"), IPAddress.Parse("10.4.4.4"), IPAddress.Parse("10.4.4.5"), IPAddress.Parse("203.0.113.9"), IPAddress.Loopback });
            Check.Equal("192.168.1.0/24 192.168.2.0/24 10.4.4.0/24", String.Join(" ", first.Current()), "networks of known cameras");
            settings.Discovery.LearnFromRequests = false;
            Check.Equal("192.168.1.0/24 10.4.4.0/24", String.Join(" ", first.Current()), "known cameras count even without learning");
            return Task.CompletedTask;

            DiscoveryNetworks Networks()
            {
                DiscoveryNetworks networks = new DiscoveryNetworks(() => settings, options, Log(), file);
                networks.Load();
                return networks;
            }
        }

        private static async Task PartsAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { Announces = false })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                // 14 addresses with a closed port come first, so the camera is target 15. Each search may try 5.
                WinkSettings settings = Settings();
                settings.Discovery.Subnets = new List<string> { "127.0.0.0/28" };
                DiscoveryOptions options = Options(device);
                options.RtspPorts = new int[] { ServerFixture.FreePort(), device.RtspPort };
                options.MaxUnanswered = 5;
                options.UnansweredWindow = TimeSpan.Zero;
                options.ConnectTimeoutMs = 100;
                using (DiscoveryService discovery = Service(db, new SecretProtector(SecretProtector.GenerateKey()), settings, options, new List<string>()))
                {
                    Check.Equal(0, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasSeen, "first part");
                    Check.Equal(0, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasSeen, "second part");
                    Check.Equal(1, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasAdded, "third part");
                    options.UnansweredWindow = TimeSpan.FromHours(1);
                    for (int i = 0; i < 4; i++) Check.Equal(1, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasSeen, "known camera, search " + i);
                }
            }
        }

        private static Task AnnouncementsAsync(CancellationToken ct)
        {
            IPAddress source = IPAddress.Parse("192.168.1.64");
            const string start = "<e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:a=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\"><e:Body><d:ProbeMatches><d:ProbeMatch>";
            const string end = "</d:ProbeMatch></d:ProbeMatches></e:Body></e:Envelope>";
            const string id = "<a:EndpointReference><a:Address>urn:uuid:4D454930-0000-1000-8000-8CE748AABBCC</a:Address></a:EndpointReference>";
            DiscoveredCamera? camera = OnvifDiscovery.Parse(start + id + "<d:Types>dn:NetworkVideoTransmitter tds:Device</d:Types><d:Scopes>onvif://www.onvif.org/type/video_encoder onvif://www.onvif.org/name/HIKVISION%20DS-2CD2143G0-I "
                + "onvif://www.onvif.org/hardware/DS-2CD2143G0-I onvif://www.onvif.org/location/city/hangzhou</d:Scopes><d:XAddrs>http://192.168.1.64:8000/onvif/device_service http://[fe80::1]/onvif/device_service</d:XAddrs>" + end, source);
            Check.True(camera != null, "parsed");
            Check.Equal("HIKVISION", camera!.Manufacturer, "manufacturer");
            Check.Equal("DS-2CD2143G0-I", camera.Hardware, "hardware");
            Check.Equal("4d454930-0000-1000-8000-8ce748aabbcc", camera.EndpointId, "identifier");
            Check.True(camera.OnvifPort == 8000 && camera.Hostname == "192.168.1.64" && camera.HasOnvif, "address");
            Check.Equal("HIKVISION DS-2CD2143G0-I", CameraSetup.NameFor(camera.Manufacturer, camera.Hardware, camera.Hostname), "name");
            Check.Equal("Camera 192.168.1.64", CameraSetup.NameFor(null, null, "192.168.1.64"), "name without a model");

            DiscoveredCamera? bare = OnvifDiscovery.Parse(start + "<d:Scopes>onvif://www.onvif.org/manufacturer/Acme onvif://www.onvif.org/hardware/X1</d:Scopes><d:XAddrs>http://192.168.1.64/onvif/device_service</d:XAddrs>" + end, source);
            Check.True(bare != null && bare.Manufacturer == "Acme" && bare.EndpointId == null, "without an identifier");
            Check.True(OnvifDiscovery.Parse(start + id + "<d:Types>wsdp:Device wprt:PrintDeviceType</d:Types><d:XAddrs>http://192.168.1.64:5357/abc</d:XAddrs>" + end, source) == null, "printer");
            Check.True(OnvifDiscovery.Parse("<!DOCTYPE x [<!ENTITY y \"z\">]><x>&y;</x>", source) == null, "document type");
            Check.True(OnvifDiscovery.Parse("hello", source) == null, "not XML");
            return Task.CompletedTask;
        }

        private static Task StreamsAsync(CancellationToken ct)
        {
            List<CameraStreamProfile> profiles = new List<CameraStreamProfile>
            {
                Stream("snapshots", "JPEG", 4000, 3000), Stream("tiny", "H264", 176, 144), Stream("medium", "H264", 1280, 720), Stream("small", "H264", 640, 480), Stream("large", "H265", 2560, 1440)
            };
            CameraStreamProfile main = CameraSetup.MainStream(profiles)!;
            Check.Equal("large", main.Token, "main");
            Check.Equal("small", CameraSetup.SubStream(profiles, main)?.Token, "sub");
            Check.Equal("cif", CameraSetup.SubStream(new List<CameraStreamProfile> { main, Stream("cif", "H264", 352, 288), Stream("tiny", "H264", 176, 144) }, main)?.Token, "only a small sub stream");
            Check.True(CameraSetup.SubStream(new List<CameraStreamProfile> { main, Stream("tiny", "H264", 176, 144) }, main) == null, "too small to use");
            Check.True(CameraSetup.MainStream(new List<CameraStreamProfile> { new CameraStreamProfile { Url = "file:///etc/passwd", Width = 1, Height = 1 } }) == null, "only network streams");
            Check.True(RtspProbe.Status("RTSP/1.0 401 Unauthorized\r\n\r\n") == 401 && RtspProbe.Status("HTTP/1.1 200 OK") == 0 && RtspProbe.Status(String.Empty) == 0 && RtspProbe.Status(null) == 0, "RTSP status");
            return Task.CompletedTask;
        }

        private static async Task LifecycleAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera())
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                List<string> started = new List<string>();
                using (DiscoveryService discovery = Service(db, protector, settings, Options(device), started))
                {
                    DiscoveryStatus status = await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.True(status.CamerasSeen == 1 && status.CamerasAdded == 1 && status.LastRunUtc != null && !status.Running && status.Message == null, "first search: " + status.CamerasSeen + " seen, " + status.CamerasAdded + " added, " + status.Message);
                    Camera camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.Equal("ACME PoE-4K", camera.Name, "name");
                    Check.True(camera.IsNew && camera.DiscoveredUtc != null && camera.LastSeenUtc != null && camera.Status == CameraStatusEnum.NeedsSignIn && !String.IsNullOrEmpty(camera.StatusMessage), "new camera");
                    Check.True(camera.Hostname == _Home && camera.OnvifPort == device.OnvifPort && camera.EndpointId == device.EndpointId, "address and identifier");
                    Check.True(started.Count == 0 && device.SignInAttempts == 0, "not started, and no password tried");

                    int clocks = device.ClockRequests;
                    status = await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.True(status.CamerasSeen == 1 && status.CamerasAdded == 0 && device.ClockRequests == clocks, "second search adds nothing and asks less");

                    device.Stop();
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.Equal(CameraStatusEnum.NeedsSignIn, (await OnlyAsync(db, ct).ConfigureAwait(false)).Status, "after two misses");
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.Equal(CameraStatusEnum.Offline, (await OnlyAsync(db, ct).ConfigureAwait(false)).Status, "after three misses");
                    device.Start();
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.Equal(CameraStatusEnum.NeedsSignIn, camera.Status, "back");
                    EnumerationResult<CameraEvent> events = await db.Events.EnumerateAsync(new CameraEventQuery { Ordering = EnumerationOrderEnum.CreatedAscending }, ct).ConfigureAwait(false);
                    Check.Equal("CameraDiscovered CameraOffline CameraOnline", String.Join(" ", events.Objects.Select(e => e.EventType)), "events");

                    CameraSetup setup = new CameraSetup(protector, () => settings, Options(device));
                    string refused = await FailsAsync(setup, camera, new CameraSignInRequest { Name = "Porch", Username = "viewer", Password = "wrong" }, ct).ConfigureAwait(false);
                    Check.True(refused.Contains("refused", StringComparison.Ordinal) && camera.IsNew && camera.Name == "ACME PoE-4K" && !camera.HasPassword && camera.MainStreamUrl == null, "wrong password changes nothing: " + refused);

                    await setup.SignInAsync(camera, new CameraSignInRequest { Name = " Porch ", Username = "viewer", Password = "p@ss/word" }, ct).ConfigureAwait(false);
                    await db.Cameras.UpdateAsync(camera, ct).ConfigureAwait(false);
                    camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.True(camera.Name == "Porch" && !camera.IsNew && camera.Manufacturer == "Acme" && camera.Model == "PoE-4K" && camera.FirmwareVersion == "1.2.3" && camera.SerialNumber == "SN-42", "details");
                    Check.Equal("rtsp://" + _Home + ":" + device.RtspPort + "/main?channel=1", camera.MainStreamUrl, "main stream at the address of the camera");
                    Check.Equal("rtsp://" + _Home + ":" + device.RtspPort + "/sub?channel=1", camera.SubStreamUrl, "sub stream");
                    Check.Equal("p@ss/word", protector.Unprotect(CameraStreams.PasswordPurpose, camera.PasswordEncrypted), "password stored");

                    await setup.SignInAsync(camera, new CameraSignInRequest(), ct).ConfigureAwait(false);
                    Check.Equal("Porch", camera.Name, "signing in again with stored credentials");

                    // With a stream, the worker owns the status.
                    await db.Cameras.SetStatusAsync(camera.Id, CameraStatusEnum.Online, null, null, ct).ConfigureAwait(false);
                    device.Stop();
                    for (int i = 0; i < 4; i++) await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.Equal(CameraStatusEnum.Online, (await OnlyAsync(db, ct).ConfigureAwait(false)).Status, "status belongs to the worker");
                }
            }
        }

        private static async Task MovedAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera())
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                Camera camera = new Camera { Name = "Porch", Hostname = "127.0.0.9", OnvifPort = device.OnvifPort, EndpointId = device.EndpointId, MainStreamUrl = "rtsp://127.0.0.9/main", Username = "viewer" };
                camera.PasswordEncrypted = protector.Protect(CameraStreams.PasswordPurpose, "p@ss/word");
                await db.Cameras.CreateAsync(camera, ct).ConfigureAwait(false);
                using (DiscoveryService discovery = Service(db, protector, settings, Options(device), new List<string>()))
                {
                    DiscoveryStatus status = await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.True(status.CamerasAdded == 0 && camera.DetectedHostname == _Home && camera.Hostname == "127.0.0.9", "recognised at its new address");

                    CameraSetup setup = new CameraSetup(protector, () => settings, Options(device));
                    string refused = await FailsAsync(setup, camera, new CameraSignInRequest(), ct).ConfigureAwait(false);
                    Check.True(refused.Contains(_Home, StringComparison.Ordinal) && device.SignInAttempts == 0, "the stored password stays here: " + refused);

                    Camera home = await OnlyAsync(db, ct).ConfigureAwait(false);
                    home.Hostname = _Home;
                    await db.Cameras.UpdateAsync(home, ct).ConfigureAwait(false);
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.True((await OnlyAsync(db, ct).ConfigureAwait(false)).DetectedHostname == null, "back at its address");
                    Check.Equal(0, device.SignInAttempts, "no password sent by discovery");

                    await setup.SignInAsync(camera, new CameraSignInRequest { Password = "p@ss/word" }, ct).ConfigureAwait(false);
                    Check.True(camera.Hostname == _Home && camera.DetectedHostname == null && camera.MainStreamUrl!.StartsWith("rtsp://" + _Home, StringComparison.Ordinal), "moved by signing in");
                }
            }
        }

        private static async Task InactiveAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera())
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                await db.Cameras.CreateAsync(new Camera { Name = "Ignored", Hostname = _Home, Active = false, Status = CameraStatusEnum.Disabled }, ct).ConfigureAwait(false);
                using (DiscoveryService discovery = Service(db, protector, Settings(), Options(device), new List<string>()))
                {
                    DiscoveryStatus status = await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Camera camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.True(status.CamerasSeen == 1 && status.CamerasAdded == 0, "seen, not added");
                    Check.True(camera.Status == CameraStatusEnum.Disabled && camera.LastSeenUtc == null && camera.EndpointId == null, "untouched");
                }
            }
        }

        private static async Task CheckOpenAsync(FakeNetworkCamera device, bool starts, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                List<string> started = new List<string>();
                using (DiscoveryService discovery = Service(db, new SecretProtector(SecretProtector.GenerateKey()), Settings(), Options(device), started))
                {
                    await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                    Camera camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.True(camera.IsNew && camera.Name == "Acme PoE-4K" && camera.SerialNumber == "SN-42", "read without a sign-in");
                    Check.Equal(starts, camera.MainStreamUrl != null, "stream stored");
                    Check.Equal(starts ? camera.Id : String.Empty, String.Join(" ", started), "started");
                    Check.Equal(starts ? CameraStatusEnum.Unknown : CameraStatusEnum.NeedsSignIn, camera.Status, "status");
                }
            }
        }

        private static async Task OpenCameraAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { OnvifNeedsSignIn = false, RtspNeedsSignIn = false })
            {
                await CheckOpenAsync(device, true, ct).ConfigureAwait(false);
                device.RtspNeedsSignIn = true;
                await CheckOpenAsync(device, false, ct).ConfigureAwait(false);
            }
        }

        private static async Task VideoOnlyAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera { Announces = false, HasOnvif = false, RtspSilent = true })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
                WinkSettings settings = Settings();
                using (DiscoveryService discovery = Service(db, protector, settings, Options(device), new List<string>()))
                {
                    Check.Equal(0, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasSeen, "a port that only accepts connections");
                    device.RtspSilent = false;
                    settings.Discovery.ScanAddresses = false;
                    Check.Equal(0, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasSeen, "address scan turned off");
                    settings.Discovery.ScanAddresses = true;
                    Check.Equal(1, (await discovery.RunOnceAsync(ct).ConfigureAwait(false)).CamerasAdded, "found by RTSP");
                    Camera camera = await OnlyAsync(db, ct).ConfigureAwait(false);
                    Check.True(camera.Name == "Camera " + _Home && camera.StatusMessage!.Contains("ONVIF", StringComparison.Ordinal), "without ONVIF: " + camera.StatusMessage);

                    CameraSetup setup = new CameraSetup(protector, () => settings, Options(device));
                    string refused = await FailsAsync(setup, camera, new CameraSignInRequest { Username = "viewer", Password = "p@ss/word" }, ct).ConfigureAwait(false);
                    Check.True(refused.Contains("stream address", StringComparison.Ordinal) && device.SignInAttempts == 0, "asks for the stream address: " + refused);

                    device.HasOnvif = true;
                    camera.OnvifPort = 80;
                    await setup.SignInAsync(camera, new CameraSignInRequest { Username = "viewer", Password = "p@ss/word" }, ct).ConfigureAwait(false);
                    Check.True(camera.OnvifPort == device.OnvifPort && camera.Name == "Acme PoE-4K", "ONVIF turned on later, at another port");
                }
            }

            using (FakeNetworkCamera device = new FakeNetworkCamera { Announces = false })
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            using (DiscoveryService discovery = Service(db, new SecretProtector(SecretProtector.GenerateKey()), Settings(), Options(device), new List<string>()))
            {
                await discovery.RunOnceAsync(ct).ConfigureAwait(false);
                Check.Equal(device.OnvifPort, (await OnlyAsync(db, ct).ConfigureAwait(false)).OnvifPort, "ONVIF port found by trying");
            }
        }

        private static async Task BackgroundAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera())
            using (DatabaseDriverBase db = await OpenAsync(ct).ConfigureAwait(false))
            {
                WinkSettings settings = Settings();
                settings.Discovery.Subnets.Clear();
                settings.Discovery.IntervalSeconds = 86400;
                using (DiscoveryService discovery = Service(db, new SecretProtector(SecretProtector.GenerateKey()), settings, Options(device), new List<string>()))
                {
                    Check.True(discovery.Status.NeedsNetwork && !String.IsNullOrEmpty(discovery.Status.Message), "no network known");
                    settings.Discovery.Enable = false;
                    Check.True(!discovery.Status.NeedsNetwork, "no question while the search is off");
                    settings.Discovery.Enable = true;
                    discovery.Start();
                    DateTime? first = await NextAsync(discovery, null, ct).ConfigureAwait(false);
                    settings.Discovery.Subnets.Add(_Home + "/32");
                    discovery.SearchSoon();
                    discovery.SearchSoon();
                    DateTime? second = await NextAsync(discovery, first, ct).ConfigureAwait(false);
                    Check.True(second > first && !discovery.Status.NeedsNetwork && discovery.Status.CamerasAdded == 1, "searched soon");

                    settings.Discovery.TimeoutMs = 30000;
                    Task<DiscoveryStatus> search = discovery.RunOnceAsync(CancellationToken.None);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    Check.True(discovery.Status.Running, "running");
                    DateTime stopping = DateTime.UtcNow;
                    await discovery.StopAsync().ConfigureAwait(false);
                    Check.True(DateTime.UtcNow - stopping < TimeSpan.FromSeconds(3), "stops promptly");
                    try
                    {
                        await search.ConfigureAwait(false);
                        Check.True(false, "the search should have been cancelled");
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
        }

        private static async Task RoutesAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(null, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string key = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/discovery", null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                DiscoveryStatus status = await f.JsonAsync<DiscoveryStatus>(HttpMethod.Get, "/api/v1/discovery", key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!status.Enabled && !status.Running, "turned off in tests");
                await f.ExpectAsync(HttpMethod.Post, "/api/v1/discovery", key, null, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Put, "/api/v1/discovery/networks", key, new DiscoveryNetworksRequest { Networks = new List<string> { "8.8.8.0/24" } }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                status = await f.JsonAsync<DiscoveryStatus>(HttpMethod.Put, "/api/v1/discovery/networks", key, new DiscoveryNetworksRequest { Networks = new List<string> { "10.77.1.9/24" } }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(status.Networks.Contains("10.77.1.0/24") && !status.NeedsNetwork, "saved");
                Check.Equal("10.77.1.0/24", String.Join(" ", f.Settings.Settings.Discovery.Subnets), "in the settings");
            }
        }

        private static async Task SignInRouteAsync(CancellationToken ct)
        {
            using (FakeNetworkCamera device = new FakeNetworkCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Discovery = Settings().Discovery, new StubDescriber(), ct, false, Options(device)).ConfigureAwait(false))
            {
                string key = await f.AdminAsync(ct).ConfigureAwait(false);
                DiscoveryStatus status = await f.JsonAsync<DiscoveryStatus>(HttpMethod.Post, "/api/v1/discovery", key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(1, status.CamerasSeen, "seen");
                Camera camera = (await f.JsonAsync<EnumerationResult<Camera>>(HttpMethod.Get, "/api/v1/cameras", key, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).Objects.Single();
                Check.True(camera.IsNew && camera.Status == CameraStatusEnum.NeedsSignIn, "new");
                string preview = "/api/v1/cameras/" + camera.Id + "/preview";
                await f.ExpectAsync(HttpMethod.Post, preview, null, new CameraPreviewRequest(), HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Post, preview, key, new CameraPreviewRequest(), HttpStatusCode.BadGateway, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Post, preview, key, new CameraPreviewRequest { Username = "viewer", Password = "wrong" }, HttpStatusCode.BadGateway, ct).ConfigureAwait(false);

                // The right password gets past the sign-in, then fails because this camera sends no video. Nothing is stored either way.
                await f.ExpectAsync(HttpMethod.Post, preview, key, new CameraPreviewRequest { Username = "viewer", Password = "p@ss/word" }, HttpStatusCode.BadGateway, ct).ConfigureAwait(false);
                Camera unchanged = await f.JsonAsync<Camera>(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(unchanged.IsNew && unchanged.Username == null && !unchanged.HasPassword && unchanged.MainStreamUrl == null, "preview stores nothing");

                string path = "/api/v1/cameras/" + camera.Id + "/sign-in";
                await f.ExpectAsync(HttpMethod.Post, path, key, new CameraSignInRequest { Username = "viewer", Password = "wrong" }, HttpStatusCode.BadGateway, ct).ConfigureAwait(false);
                camera = await f.JsonAsync<Camera>(HttpMethod.Post, path, key, new CameraSignInRequest { Name = "Porch", Username = "viewer", Password = "p@ss/word" }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(camera.Name == "Porch" && !camera.IsNew && camera.Username == "viewer" && camera.MainStreamUrl != null, "signed in");
                string json = await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, key, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(json.Replace(" ", String.Empty).Contains("\"HasPassword\":true", StringComparison.Ordinal) && !json.Contains("p@ss", StringComparison.Ordinal), "password stored, not returned");
            }
        }

        private static async Task<DateTime?> NextAsync(DiscoveryService discovery, DateTime? after, CancellationToken ct)
        {
            for (int i = 0; i < 200; i++)
            {
                DateTime? last = discovery.Status.LastRunUtc;
                if (last != null && last != after) return last;
                await Task.Delay(50, ct).ConfigureAwait(false);
            }

            throw new InvalidOperationException("No search within 10 seconds.");
        }

        private static async Task<string> FailsAsync(CameraSetup setup, Camera camera, CameraSignInRequest request, CancellationToken ct)
        {
            try
            {
                await setup.SignInAsync(camera, request, ct).ConfigureAwait(false);
            }
            catch (WinkException ex)
            {
                return ex.Message;
            }

            throw new InvalidOperationException("The sign-in should have failed.");
        }

        private static async Task<Camera> OnlyAsync(DatabaseDriverBase db, CancellationToken ct)
        {
            EnumerationResult<Camera> page = await db.Cameras.EnumerateAsync(new CameraQuery(), ct).ConfigureAwait(false);
            Check.Equal(1, page.Objects.Count, "cameras");
            return page.Objects[0];
        }

        private static Task<DatabaseDriverBase> OpenAsync(CancellationToken ct)
        {
            return DatabaseDriverFactory.CreateAndInitializeAsync(DatabaseTargets.Settings(DatabaseTypeEnum.Sqlite), ct);
        }

        private static DiscoveryService Service(DatabaseDriverBase db, SecretProtector protector, WinkSettings settings, DiscoveryOptions options, List<string> started)
        {
            return new DiscoveryService(db, protector, () => settings, Log(), (camera, token) =>
            {
                started.Add(camera.Id);
                return Task.CompletedTask;
            }, options);
        }

        private static LoggingModule Log()
        {
            LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            return logging;
        }

        private static DiscoveryOptions Options(FakeNetworkCamera device)
        {
            return new DiscoveryOptions
            {
                RtspPorts = new int[] { device.RtspPort }, OnvifPorts = new int[] { device.OnvifPort }, WsDiscoveryPort = device.DiscoveryPort, UseMulticast = false, InterfaceNetworks = new List<IPNetwork>()
            };
        }

        private static WinkSettings Settings()
        {
            WinkSettings settings = new WinkSettings();
            settings.Database.Filename = Path.Combine(TestEnvironment.Root, "discovery-" + Guid.NewGuid().ToString("N"), "wink.db");
            settings.Discovery.TimeoutMs = 500;
            settings.Discovery.Subnets = new List<string> { _Home + "/32" };
            return settings;
        }

        private static CameraStreamProfile Stream(string token, string codec, int width, int height)
        {
            return new CameraStreamProfile { Token = token, Codec = codec, Width = width, Height = height, Url = "rtsp://192.168.1.20/" + token };
        }
    }
}
