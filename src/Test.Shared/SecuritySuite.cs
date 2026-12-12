namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Enums;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Server.Classes;
    using Wink.Server.Services;

    /// <summary>
    /// Unit tests for encryption, hashing, permissions, URLs, ranges, motion scoring, and ONVIF parsing.
    /// </summary>
    public static class SecuritySuite
    {
        private const string _Id = "Security";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Security and parsing", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Protector", "Encrypted values round trip, and reject tampering, other purposes, and other keys", ProtectorAsync),
                new TestCaseDescriptor(_Id, "Hasher", "Passwords verify and are salted", HasherAsync),
                new TestCaseDescriptor(_Id, "ClientAddress", "The visitor's address is taken only from trusted proxies", ClientAddressAsync),
                new TestCaseDescriptor(_Id, "Messages", "Free space is read from df, and ffmpeg errors are explained without passwords", MessagesAsync),
                new TestCaseDescriptor(_Id, "StreamUrls", "Credentials are added, removed, and redacted, and unsafe schemes are refused", StreamUrlsAsync),
                new TestCaseDescriptor(_Id, "Ranges", "Byte ranges follow the HTTP rules", RangesAsync),
                new TestCaseDescriptor(_Id, "MotionScoring", "A moving object scores high, and a still or evenly brighter picture does not", MotionScoringAsync),
                new TestCaseDescriptor(_Id, "OnvifParsing", "A discovery answer gives the address, name, and hardware", OnvifParsingAsync)
            });
        }

        private static Task ProtectorAsync(CancellationToken ct)
        {
            SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
            string secret = protector.Protect("a", "hunter2");
            Check.Equal("hunter2", protector.Unprotect("a", secret), "round trip");
            Check.True(secret != protector.Protect("a", "hunter2"), "each value uses a new nonce");
            Check.True(protector.Unprotect("b", secret) == null, "another purpose fails");
            Check.True(new SecretProtector(SecretProtector.GenerateKey()).Unprotect("a", secret) == null, "another key fails");
            int middle = secret.Length / 2;
            string tampered = secret.Substring(0, middle) + (secret[middle] == 'A' ? 'B' : 'A') + secret.Substring(middle + 1);
            Check.True(protector.Unprotect("a", tampered) == null, "tampering fails");
            Check.True(protector.Unprotect("a", "not base64 !") == null && protector.Unprotect("a", null) == null && protector.Unprotect("a", String.Empty) == null, "garbage fails without an exception");
            return Task.CompletedTask;
        }

        private static Task HasherAsync(CancellationToken ct)
        {
            string hash = SecretHasher.HashPassword("a long password");
            Check.True(SecretHasher.VerifyPassword("a long password", hash), "correct password");
            Check.True(!SecretHasher.VerifyPassword("a long Password", hash), "wrong password");
            Check.True(!SecretHasher.VerifyPassword(null, hash) && !SecretHasher.VerifyPassword("x", null), "missing values");
            Check.True(hash != SecretHasher.HashPassword("a long password"), "salted");
            Check.True(!SecretHasher.FixedTimeEquals(null, null) && !SecretHasher.FixedTimeEquals("a", null), "missing values never match");
            return Task.CompletedTask;
        }

        private static async Task ClientAddressAsync(CancellationToken ct)
        {
            ClientAddressResolver resolver = new ClientAddressResolver("10.0.0.2, 10.0.0.3, missing.invalid");
            Check.Equal("203.0.113.9", await resolver.ResolveAsync("::ffff:10.0.0.2", "1.1.1.1, 203.0.113.9", ct).ConfigureAwait(false), "a forged entry is ignored");
            Check.Equal("203.0.113.9", await resolver.ResolveAsync("10.0.0.2", "1.1.1.1, 203.0.113.9, 10.0.0.3", ct).ConfigureAwait(false), "two proxies");
            Check.Equal("192.168.1.5", await resolver.ResolveAsync("192.168.1.5", "1.1.1.1", ct).ConfigureAwait(false), "not a proxy");
            Check.Equal("10.0.0.2", await resolver.ResolveAsync("10.0.0.2", "nonsense", ct).ConfigureAwait(false), "unreadable");
            Check.Equal("10.0.0.2", await new ClientAddressResolver(null).ResolveAsync("10.0.0.2", "1.1.1.1", ct).ConfigureAwait(false), "no trusted proxies");
        }

        private static Task MessagesAsync(CancellationToken ct)
        {
            string header = "Filesystem 1024-blocks Used Available Capacity Mounted on\n";
            Check.Equal(2368115132L * 1024, MediaStorage.ParseDf(header + "/run/host mark/x 3902614160 1534499028 2368115132 40% /app/my media\n") ?? 0, "free");
            Check.True(StreamInspector.Explain("Connection to tcp://10.0.40.401:554 failed: Connection timed out").Contains("does not answer") && StreamInspector.Explain("method DESCRIBE failed: 401 Unauthorized").Contains("refused")
                && StreamInspector.Explain("rtsp://a:secret@10.0.0.5/x: odd").Contains("odd") && !StreamInspector.Explain("rtsp://a:secret@10.0.0.5/x: odd").Contains("secret"), "explanations");
            Check.True(MediaStorage.ParseDf(header) == null && MediaStorage.ParseDf(null) == null, "nothing to read");
            return Task.CompletedTask;
        }

        private static Task StreamUrlsAsync(CancellationToken ct)
        {
            string url = StreamUrl.WithCredentials("rtsp://10.0.0.5:554/s1?x=1", "ad@min", "p:a/s@s");
            Check.Equal("rtsp://ad%40min:p%3Aa%2Fs%40s@10.0.0.5:554/s1?x=1", url, "escaped credentials");
            Check.Equal("rtsp://10.0.0.5:554/s1?x=1", StreamUrl.WithoutCredentials(new Uri(url)), "removed");
            Check.Equal("cannot open rtsp://10.0.0.5:554/s1?x=1: 401", StreamUrl.Redact("cannot open " + url + ": 401"), "redacted");
            foreach (string bad in new string[] { "file:///etc/passwd", "concat:a|b", "/etc/passwd", "ftp://host/a", "-i", String.Empty })
            {
                Check.Throws<ArgumentException>(() => StreamUrl.Parse(bad), bad);
            }
            return Task.CompletedTask;
        }

        private static Task RangesAsync(CancellationToken ct)
        {
            Check.Equal("bytes 0-99/1000", ByteRange.Parse("bytes=0-99", 1000).ToHeader(), "start and end");
            Check.Equal("bytes 900-999/1000", ByteRange.Parse("bytes=900-", 1000).ToHeader(), "open end");
            Check.Equal("bytes 990-999/1000", ByteRange.Parse("bytes=-10", 1000).ToHeader(), "last bytes");
            Check.Equal("bytes 500-999/1000", ByteRange.Parse("bytes=500-5000", 1000).ToHeader(), "clamped end");
            Check.True(!ByteRange.Parse("bytes=1000-", 1000).IsSatisfiable && !ByteRange.Parse("bytes=-0", 1000).IsSatisfiable, "outside the file");
            foreach (string? whole in new string?[] { null, "bytes=5-1", "bytes=a-b", "bytes=0-1,5-6", "items=0-1", "bytes=-" })
            {
                ByteRange range = ByteRange.Parse(whole, 1000);
                Check.True(range.IsSatisfiable && !range.IsPartial && range.Length == 1000, "whole file for " + whole);
            }
            return Task.CompletedTask;
        }

        private static Task MotionScoringAsync(CancellationToken ct)
        {
            MotionDetector detector = new MotionDetector(50);
            byte[] still = new byte[MotionDetector.FrameBytes];
            Array.Fill(still, (byte)80);
            for (int i = 0; i < 5; i++) detector.Score(still);
            Check.True(detector.Score(still) < detector.Threshold, "still picture");
            byte[] brighter = new byte[MotionDetector.FrameBytes];
            Array.Fill(brighter, (byte)120);
            Check.True(detector.Score(brighter) < detector.Threshold, "a light switched on");

            detector = new MotionDetector(50);
            for (int i = 0; i < 5; i++) detector.Score(still);
            byte[] person = (byte[])still.Clone();
            for (int y = 20; y < 70; y++) Array.Fill(person, (byte)220, (y * MotionDetector.FrameWidth) + 60, 30);
            Check.True(detector.Score(person) > detector.Threshold, "a person");
            Check.True(new MotionDetector(100).Threshold < new MotionDetector(1).Threshold, "more sensitive means a lower threshold");
            return Task.CompletedTask;
        }

        private static Task OnvifParsingAsync(CancellationToken ct)
        {
            const string answer = "<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\"><s:Body><d:ProbeMatches><d:ProbeMatch><d:Types>dn:NetworkVideoTransmitter</d:Types><d:Scopes>onvif://www.onvif.org/name/Front%20Door onvif://www.onvif.org/hardware/IPC-100 onvif://www.onvif.org/location/Porch</d:Scopes><d:XAddrs>http://192.168.1.20:8080/onvif/device_service</d:XAddrs></d:ProbeMatch></d:ProbeMatches></s:Body></s:Envelope>";
            DiscoveredCamera? camera = OnvifDiscovery.Parse(answer, IPAddress.Parse("192.168.1.20"));
            Check.True(camera != null, "parsed");
            Check.Equal("192.168.1.20", camera!.Hostname, "address");
            Check.Equal(8080, camera.OnvifPort, "port");
            Check.Equal("Front Door", camera.Name, "name");
            Check.Equal("IPC-100", camera.Hardware, "hardware");
            Check.True(OnvifDiscovery.Parse("<broken", IPAddress.Loopback) == null, "broken XML");
            return Task.CompletedTask;
        }
    }
}
