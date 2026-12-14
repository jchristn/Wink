namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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
                new TestCaseDescriptor(_Id, "MotionArea", "Only the motion area counts, its score is relative to its size, and a short blip does not start an event", MotionAreaAsync),
                new TestCaseDescriptor(_Id, "StorageEstimate", "Video without motion that is deleted sooner shrinks the space needed and lengthens what fits", StorageEstimateAsync),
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

        private static Task MotionAreaAsync(CancellationToken ct)
        {
            // The left half of the picture: columns 0 to 7 of every row.
            string left = String.Concat(Enumerable.Repeat(new string('1', 8) + new string('0', 8), MotionDetector.ZoneRows));
            Check.True(MotionDetector.IsValidZones(left) && !MotionDetector.IsValidZones("101") && !MotionDetector.IsValidZones(left.Replace('0', '2')), "valid areas");

            byte[] still = new byte[MotionDetector.FrameBytes];
            Array.Fill(still, (byte)80);
            byte[] right = (byte[])still.Clone();
            byte[] leftMoving = (byte[])still.Clone();
            for (int y = 0; y < MotionDetector.FrameHeight; y++)
            {
                for (int x = 0; x < 20; x++)
                {
                    right[(y * MotionDetector.FrameWidth) + 130 + x] = 220;
                    leftMoving[(y * MotionDetector.FrameWidth) + 10 + x] = 220;
                }
            }

            MotionDetector whole = new MotionDetector(50);
            MotionDetector half = new MotionDetector(50, left);
            Check.Equal(MotionDetector.FrameBytes, whole.WatchedPixels, "whole picture");
            Check.Equal(MotionDetector.FrameBytes / 2, half.WatchedPixels, "half of the picture");
            for (int i = 0; i < 5; i++)
            {
                whole.Score(still);
                half.Score(still);
            }

            Check.True(whole.Score(right) > whole.Threshold, "movement on the right counts for the whole picture");
            Check.Equal(0.0, half.Score(right), "movement outside the area is ignored");

            whole = new MotionDetector(50);
            half = new MotionDetector(50, left);
            for (int i = 0; i < 5; i++)
            {
                whole.Score(still);
                half.Score(still);
            }

            double wholeScore = whole.Score(leftMoving);
            double halfScore = half.Score(leftMoving);
            Check.True(Math.Abs(wholeScore - (20.0 / 160)) < 0.001 && Math.Abs(halfScore - (20.0 / 80)) < 0.001, "the score is the share of the area: " + wholeScore + " and " + halfScore);

            Check.True(new MotionDetector(50, new string('0', MotionDetector.ZoneCells)).WatchedPixels == MotionDetector.FrameBytes, "an empty area watches the whole picture");
            Check.True(new MotionDetector(50, "garbage").WatchedPixels == MotionDetector.FrameBytes, "a malformed area watches the whole picture");

            // Production scores of false alarms were 0.02 to 0.03, and of people 0.29 to 0.73.
            Check.True(Math.Abs(new MotionDetector(1).Threshold - 0.25) < 1e-9 && Math.Abs(new MotionDetector(50).Threshold - 0.05) < 1e-9 && Math.Abs(new MotionDetector(100).Threshold - 0.005) < 1e-9, "thresholds");
            Check.True(new MotionDetector(50).Threshold > 0.03 && new MotionDetector(1).Threshold < 0.29, "the default ignores the false alarms seen, and the least sensitive still sees a person");
            Check.True(new MotionDetector(1).PixelThreshold > new MotionDetector(50).PixelThreshold && new MotionDetector(50).PixelThreshold == new MotionDetector(100).PixelThreshold, "pixels must change more at low sensitivity");

            Check.Equal(3, MotionDetector.FramesToStart(2), "at 2 frames a second, motion must be seen in 3 frames in a row, one second");
            Check.Equal(2, MotionDetector.FramesToStart(1), "at least 2 frames");
            Check.Equal(11, MotionDetector.FramesToStart(10), "one second at 10 frames a second");
            return Task.CompletedTask;
        }

        private static Task StorageEstimateAsync(CancellationToken ct)
        {
            CameraVideoRate all = new CameraVideoRate { CameraId = "a", BytesPerHour = 1000, MotionBytesPerHour = 100 };
            CameraVideoRate still = new CameraVideoRate { CameraId = "b", BytesPerHour = 1000, MotionBytesPerHour = 100, StillHours = 24 };
            CameraVideoRate motionOnly = new CameraVideoRate { CameraId = "c", BytesPerHour = 1000, MotionBytesPerHour = 100, StillHours = 0 };
            Check.Equal(168000.0, all.BytesFor(168), "all video for the full week");
            Check.Equal(24000.0 + 14400.0, still.BytesFor(168), "a day of everything, then motion only");
            Check.Equal(16800.0, motionOnly.BytesFor(168), "motion only");
            Check.Equal(0.0, still.BytesFor(-1), "no history");
            Check.Equal(100L, new CameraVideoRate { BytesPerHour = 100, MotionBytesPerHour = 500 }.MotionBytesPerHour, "motion is part of all video");

            StorageEstimate estimate = new StorageEstimate();
            Check.True(estimate.BytesPerHour == null && estimate.HoursFor(1000, 168) == null, "no rate yet");
            estimate.Cameras.Add(all);
            estimate.Cameras.Add(still);
            Check.Equal(2000L, estimate.BytesPerHour ?? 0, "arriving");
            Check.Equal(168000L + 38400L, estimate.BytesFor(168), "needed");
            Check.Equal(168.0, estimate.HoursFor(Int64.MaxValue, 168) ?? 0, "everything fits");
            Check.True(Math.Abs((estimate.HoursFor(48000, 168) ?? 0) - 24) < 0.01, "a day fits at 2000 an hour");
            Check.True(Math.Abs((estimate.HoursFor(48000 + 11000, 168) ?? 0) - 34) < 0.01, "after a day, 1100 an hour");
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
