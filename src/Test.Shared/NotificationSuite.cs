namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Touchstone.Core;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// The alert service: who gets an alert, cooldown, quiet hours, pause, the relay switch, retries, and test alerts.
    /// </summary>
    public static class NotificationSuite
    {
        private const string _Id = "Notification";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Alerts", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "QuietHours", "Quiet hours include the start, exclude the end, and wrap midnight", QuietHoursAsync),
                new TestCaseDescriptor(_Id, "Rules", "Alerts go to the phones and channels that chose the camera and the kind of event", RulesAsync),
                new TestCaseDescriptor(_Id, "Cooldown", "A second event of the same kind on the same camera waits for the cooldown", CooldownAsync),
                new TestCaseDescriptor(_Id, "QuietAndPause", "Quiet and paused phones get a skipped delivery instead of an alert", QuietAndPauseAsync),
                new TestCaseDescriptor(_Id, "Relay", "Phones are skipped when the relay is off or not in the build", RelayAsync),
                new TestCaseDescriptor(_Id, "Retries", "Temporary failures are retried, permanent ones are not, and a gone token turns the phone off", RetriesAsync),
                new TestCaseDescriptor(_Id, "TestAlerts", "A test alert ignores pause and the active switch", TestAlertsAsync),
                new TestCaseDescriptor(_Id, "Queue", "Alerts off queue nothing, and a full queue drops the oldest", QueueAsync)
            });
        }

        private static Task QuietHoursAsync(CancellationToken ct)
        {
            TimeZoneInfo utc = TimeZoneInfo.Utc;
            DateTime day = new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Utc);
            Check.True(QuietHours.IsQuiet(1320, 420, day.AddHours(23), utc), "23:00 in 22:00 to 07:00");
            Check.True(QuietHours.IsQuiet(1320, 420, day.AddHours(3), utc), "03:00 in 22:00 to 07:00");
            Check.True(QuietHours.IsQuiet(1320, 420, day.AddHours(22), utc), "start is quiet");
            Check.True(!QuietHours.IsQuiet(1320, 420, day.AddHours(7), utc), "end is not quiet");
            Check.True(!QuietHours.IsQuiet(1320, 420, day.AddHours(12), utc), "noon");
            Check.True(QuietHours.IsQuiet(60, 120, day.AddMinutes(90), utc), "inside a range in one day");
            Check.True(!QuietHours.IsQuiet(null, 120, day.AddMinutes(90), utc), "half set");
            Check.True(!QuietHours.IsQuiet(60, 60, day.AddMinutes(60), utc), "empty range");
            Check.Equal(day.AddDays(1).AddHours(7), QuietHours.EndUtc(420, day.AddHours(23), utc), "22:00 to 07:00 seen at 23:00 ends the next morning");
            Check.Equal(day.AddHours(7), QuietHours.EndUtc(420, day.AddHours(3), utc), "seen at 03:00 ends the same morning");
            TimeZoneInfo zone = QuietHours.Zone("Asia/Tokyo");
            Check.True(QuietHours.IsQuiet(1320, 420, day.AddHours(14), zone), "23:00 in Tokyo is 14:00 UTC");
            Check.Equal(day.AddHours(22), QuietHours.EndUtc(420, day.AddHours(14), zone), "07:00 in Tokyo is 22:00 UTC the day before");
            Check.Equal(TimeZoneInfo.Local, QuietHours.Zone("Not/AZone"), "unknown zone");
            return Task.CompletedTask;
        }

        private static async Task RulesAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(null, ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                Camera b = await h.CameraAsync("B", ct).ConfigureAwait(false);
                NotificationDevice every = await h.DeviceAsync("every", ct).ConfigureAwait(false);
                NotificationDevice onlyB = await h.DeviceAsync("onlyB", ct).ConfigureAwait(false);
                await h.ChooseAsync(onlyB, new List<string> { b.Id }, true, true, ct).ConfigureAwait(false);
                NotificationDevice noMotion = await h.DeviceAsync("noMotion", ct).ConfigureAwait(false);
                await h.ChooseAsync(noMotion, null, false, true, ct).ConfigureAwait(false);
                NotificationChannel ntfyA = await h.Editor.CreateChannelAsync(Channel("ntfy A", NotificationChannelTypeEnum.Ntfy, false, new List<string> { a.Id }), ct).ConfigureAwait(false);
                NotificationChannel hook = await h.Editor.CreateChannelAsync(Channel("hook", NotificationChannelTypeEnum.Webhook, true, null), ct).ConfigureAwait(false);
                NotificationChannel off = await h.Editor.CreateChannelAsync(Channel("off", NotificationChannelTypeEnum.Webhook, true, null), ct).ConfigureAwait(false);
                off.Active = false;
                await h.Database.NotificationChannels.UpdateAsync(off, ct).ConfigureAwait(false);

                CameraEvent motion = await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(h.Service.Enqueue(a, motion), "queued");
                await h.FlushAsync(ct).ConfigureAwait(false);

                Check.True(h.Relay.Targets.Select(t => t.Id).SequenceEqual(new string[] { every.Id }), "only the phone that wants motion on A");
                Check.Equal(ntfyA.Id, h.Ntfy.Targets.Single().Id, "ntfy for A");
                Check.Equal(hook.Id, h.Webhook.Targets.Single().Id, "webhook for every camera");
                NotificationMessage message = h.Relay.Messages.Single();
                Check.True(message.EventId == motion.Id && message.CameraName == "A" && message.EventType == NotificationEventTypeEnum.Motion, "message");
                Check.Equal("de", h.Relay.Targets.Single().Locale, "phone language");
                Check.True(h.Relay.Targets.Single().PushToken!.StartsWith("ExponentPushToken[", StringComparison.Ordinal), "token decrypted for the sender");

                List<NotificationDelivery> rows = await h.DeliveriesAsync(null, ct).ConfigureAwait(false);
                Check.Equal(3, rows.Count, "one delivery per target");
                Check.True(rows.All(r => r.Outcome == NotificationOutcomeEnum.Delivered && r.EventId == motion.Id && r.Attempts == 1), "delivered");
                NotificationDevice read = (await h.Database.NotificationDevices.ReadAsync(every.Id, ct).ConfigureAwait(false))!;
                Check.True(read.LastDeliveredUtc != null && read.LastFailure == null, "last delivery stored");

                h.Clear();
                CameraEvent offline = await h.EventAsync(b, CameraEventTypeEnum.CameraOffline, ct).ConfigureAwait(false);
                h.Service.Enqueue(b, offline);
                await h.FlushAsync(ct).ConfigureAwait(false);
                Check.Equal(3, h.Relay.Targets.Count, "offline on B goes to every phone that chose B");
                Check.Equal(0, h.Ntfy.Targets.Count, "ntfy chose only A");
                Check.Equal(NotificationEventTypeEnum.CameraOffline, h.Relay.Messages[0].EventType, "event type");

                CameraEvent recording = await h.EventAsync(b, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                recording.EventType = (CameraEventTypeEnum)999;
                Check.True(!h.Service.Enqueue(b, recording), "other events never alert");
            }
        }

        private static async Task CooldownAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Notifications.CooldownSeconds = 600, ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                Camera b = await h.CameraAsync("B", ct).ConfigureAwait(false);
                await h.DeviceAsync("phone", ct).ConfigureAwait(false);
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.CameraOffline, ct).ConfigureAwait(false));
                h.Service.Enqueue(b, await h.EventAsync(b, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                Check.Equal(3, h.Relay.Targets.Count, "the second motion on A waits");

                h.Service.ResetCooldowns();
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                Check.Equal(4, h.Relay.Targets.Count, "alerts again after the cooldown");
            }
        }

        private static async Task QuietAndPauseAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Cameras.TimeZone = "UTC", ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                NotificationDevice quiet = await h.DeviceAsync("quiet", ct).ConfigureAwait(false);
                NotificationDevice paused = await h.DeviceAsync("paused", ct).ConfigureAwait(false);
                NotificationDevice awake = await h.DeviceAsync("awake", ct).ConfigureAwait(false);
                DateTime now = DateTime.UtcNow;
                int minute = now.Hour * 60 + now.Minute;
                quiet.QuietStartMinute = (minute + 1440 - 10) % 1440;
                quiet.QuietEndMinute = (minute + 10) % 1440;
                await h.Database.NotificationDevices.UpdateAsync(quiet, ct).ConfigureAwait(false);
                paused.PausedUntilUtc = now.AddHours(1);
                await h.Database.NotificationDevices.UpdateAsync(paused, ct).ConfigureAwait(false);

                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                Check.True(h.Relay.Targets.Select(t => t.Id).SequenceEqual(new string[] { awake.Id }), "only the awake phone");
                NotificationDelivery q = (await h.DeliveriesAsync(quiet.Id, ct).ConfigureAwait(false)).Single();
                Check.True(q.Outcome == NotificationOutcomeEnum.Skipped && q.Error!.StartsWith("Quiet hours", StringComparison.Ordinal) && q.Attempts == 0, "quiet skipped");
                Check.True(q.Reason == NotificationReasonEnum.QuietHours && q.ReasonUntilUtc != null && q.ReasonUntilUtc.Value > now && q.ReasonUntilUtc.Value <= now.AddMinutes(11), "quiet reason and end: " + q.ReasonUntilUtc);
                NotificationDelivery p = (await h.DeliveriesAsync(paused.Id, ct).ConfigureAwait(false)).Single();
                Check.True(p.Outcome == NotificationOutcomeEnum.Skipped && p.Error!.StartsWith("Paused", StringComparison.Ordinal), "paused skipped");
                Check.True(p.Reason == NotificationReasonEnum.Paused && p.ReasonUntilUtc != null && Math.Abs((p.ReasonUntilUtc.Value - paused.PausedUntilUtc!.Value).TotalSeconds) < 1, "paused reason and end");
                NotificationDevice read = (await h.Database.NotificationDevices.ReadAsync(quiet.Id, ct).ConfigureAwait(false))!;
                Check.True(read.LastDeliveredUtc == null && read.LastFailureUtc == null, "a skip is neither a delivery nor a failure");
            }
        }

        private static async Task RelayAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Notifications.Relay.Enable = false, ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                NotificationDevice phone = await h.DeviceAsync("phone", ct).ConfigureAwait(false);
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                NotificationDelivery off = (await h.DeliveriesAsync(phone.Id, ct).ConfigureAwait(false)).Single();
                Check.True(off.Outcome == NotificationOutcomeEnum.Skipped && off.Sender == NotificationSenderTypeEnum.Relay && off.Error!.Contains("relay is off") && off.Reason == NotificationReasonEnum.RelayOff && off.ReasonUntilUtc == null, "relay off");
                Check.Equal(0, h.Relay.Targets.Count, "nothing sent");
            }

            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Notifications.Relay.Enable = true, ct, false).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                NotificationDevice phone = await h.DeviceAsync("phone", ct).ConfigureAwait(false);
                NotificationDelivery? test = await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, phone.Id, ct).ConfigureAwait(false);
                Check.True(test != null && test.Outcome == NotificationOutcomeEnum.Skipped && test.Error == "The relay is not available in this build." && test.Reason == NotificationReasonEnum.SenderUnavailable, "no relay sender in the build");
            }
        }

        private static async Task RetriesAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Notifications.MaxAttempts = 3, ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                NotificationDevice phone = await h.DeviceAsync("phone", ct).ConfigureAwait(false);

                h.Relay.Answer(NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "busy", 503, true), NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "busy", 503, true));
                await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, phone.Id, ct).ConfigureAwait(false);
                NotificationDelivery retried = (await h.DeliveriesAsync(phone.Id, ct).ConfigureAwait(false)).Single();
                Check.True(retried.Outcome == NotificationOutcomeEnum.Delivered && retried.Attempts == 3 && retried.Error == null && retried.Reason == null, "delivered on the third attempt");

                h.Clear();
                h.Relay.Answer(NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "bad", 400, false));
                NotificationDelivery permanent = (await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, phone.Id, ct).ConfigureAwait(false))!;
                Check.True(permanent.Outcome == NotificationOutcomeEnum.Failed && permanent.Attempts == 1 && permanent.StatusCode == 400 && permanent.Reason == NotificationReasonEnum.HttpStatus, "not retried");
                NotificationDevice failed = (await h.Database.NotificationDevices.ReadAsync(phone.Id, ct).ConfigureAwait(false))!;
                Check.True(failed.LastFailure == "bad" && failed.LastFailureReason == NotificationReasonEnum.HttpStatus && failed.LastFailureUtc != null, "failure stored");

                h.Relay.Answer(NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "x", 503, true), NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "x", 503, true), NotificationSendResult.Failed(NotificationReasonEnum.HttpStatus, "x", 503, true));
                NotificationDelivery exhausted = (await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, phone.Id, ct).ConfigureAwait(false))!;
                Check.True(exhausted.Outcome == NotificationOutcomeEnum.Failed && exhausted.Attempts == 3, "gives up after MaxAttempts");

                h.Relay.Answer(new NotificationSendResult { Outcome = NotificationOutcomeEnum.Gone, Error = "DeviceNotRegistered" });
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                NotificationDevice gone = (await h.Database.NotificationDevices.ReadAsync(phone.Id, ct).ConfigureAwait(false))!;
                Check.True(!gone.Active && gone.InactiveReason == NotificationInactiveReasonEnum.TokenExpired && gone.LastFailureReason == NotificationReasonEnum.TokenExpired, "phone turned off, with the reason picked from the outcome");

                int before = h.Relay.Targets.Count;
                h.Service.ResetCooldowns();
                h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false));
                await h.FlushAsync(ct).ConfigureAwait(false);
                Check.Equal(before, h.Relay.Targets.Count, "an inactive phone gets no alerts");
            }
        }

        private static async Task TestAlertsAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(null, ct).ConfigureAwait(false))
            {
                NotificationDevice phone = await h.DeviceAsync("phone", ct).ConfigureAwait(false);
                phone.PausedUntilUtc = DateTime.UtcNow.AddDays(1);
                phone.Active = false;
                await h.Database.NotificationDevices.UpdateAsync(phone, ct).ConfigureAwait(false);
                NotificationDelivery delivery = (await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, phone.Id, ct).ConfigureAwait(false))!;
                Check.True(delivery.Outcome == NotificationOutcomeEnum.Delivered && delivery.EventType == NotificationEventTypeEnum.Test && delivery.EventId == null && delivery.CameraId == null, "test delivered");
                Check.Equal(NotificationEventTypeEnum.Test, h.Relay.Messages.Single().EventType, "test message");

                NotificationChannel hook = await h.Editor.CreateChannelAsync(Channel("hook", NotificationChannelTypeEnum.Webhook, true, null), ct).ConfigureAwait(false);
                NotificationDelivery channel = (await h.Service.SendTestAsync(NotificationTargetTypeEnum.Channel, hook.Id, ct).ConfigureAwait(false))!;
                Check.True(channel.Sender == NotificationSenderTypeEnum.Webhook && channel.TargetId == hook.Id && channel.TargetName == "hook", "channel test");
                Check.True(await h.Service.SendTestAsync(NotificationTargetTypeEnum.Device, "ntd_missing", ct).ConfigureAwait(false) == null, "unknown phone");
            }
        }

        private static async Task QueueAsync(CancellationToken ct)
        {
            using (NotificationHarness h = await NotificationHarness.StartAsync(s => s.Notifications.Enable = false, ct).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                Check.True(!h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false)), "alerts off");
            }

            using (NotificationHarness h = await NotificationHarness.StartAsync(null, ct, true, 2, false).ConfigureAwait(false))
            {
                Camera a = await h.CameraAsync("A", ct).ConfigureAwait(false);
                for (int i = 0; i < 5; i++)
                {
                    Check.True(h.Service.Enqueue(a, await h.EventAsync(a, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false)), "queued " + i);
                }

                Check.Equal(3L, h.Service.Dropped, "oldest dropped");
            }
        }

        private static NotificationChannelSaveRequest Channel(string name, NotificationChannelTypeEnum type, bool all, List<string>? cameras)
        {
            return new NotificationChannelSaveRequest
            {
                Name = name,
                Type = type,
                Url = "https://hooks.example.com/" + name.Replace(" ", "-"),
                Topic = type == NotificationChannelTypeEnum.Ntfy ? "wink-test" : null,
                AllCameras = all,
                CameraIds = cameras,
                MotionAlerts = true,
                OfflineAlerts = true,
                Active = true
            };
        }
    }
}
