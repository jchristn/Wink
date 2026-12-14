namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// A database, the alert service with recording senders, and helpers.
    /// </summary>
    public sealed class NotificationHarness : IDisposable
    {
        /// <summary>
        /// Database.
        /// </summary>
        public DatabaseDriverBase Database { get; }

        /// <summary>
        /// Alert service.
        /// </summary>
        public NotificationService Service { get; }

        /// <summary>
        /// Editor for phones and channels.
        /// </summary>
        public NotificationEditor Editor { get; }

        /// <summary>
        /// Stands in for the relay sender.
        /// </summary>
        public RecordingSender Relay { get; } = new RecordingSender(NotificationSenderTypeEnum.Relay);

        /// <summary>
        /// Stands in for the ntfy sender.
        /// </summary>
        public RecordingSender Ntfy { get; } = new RecordingSender(NotificationSenderTypeEnum.Ntfy);

        /// <summary>
        /// Stands in for the webhook sender.
        /// </summary>
        public RecordingSender Webhook { get; } = new RecordingSender(NotificationSenderTypeEnum.Webhook);

        private readonly UserAccount _User;
        private int _Phones = 0;

        private NotificationHarness(DatabaseDriverBase database, NotificationService service, NotificationEditor editor, UserAccount user)
        {
            Database = database;
            Service = service;
            Editor = editor;
            _User = user;
        }

        /// <summary>
        /// Start a harness on a new SQLite database.
        /// </summary>
        public static async Task<NotificationHarness> StartAsync(Action<WinkSettings>? configure, CancellationToken ct, bool relay = true, int capacity = 500, bool start = true)
        {
            WinkSettings settings = TestEnvironment.CreateSettings();
            settings.Notifications.Relay.Enable = true;
            settings.Notifications.CooldownSeconds = 0;
            configure?.Invoke(settings);
            DatabaseDriverBase database = await DatabaseDriverFactory.CreateAndInitializeAsync(DatabaseTargets.Settings(DatabaseTypeEnum.Sqlite), ct).ConfigureAwait(false);
            SecretProtector protector = new SecretProtector(SecretProtector.GenerateKey());
            LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            NotificationService service = new NotificationService(database, protector, () => settings, logging, null, null, capacity);
            service.RetryDelays = new List<TimeSpan> { TimeSpan.FromMilliseconds(5) };
            UserAccount user = await database.Users.CreateAsync(new UserAccount { Email = "phone-owner@example.com", PasswordHash = "x" }, ct).ConfigureAwait(false);
            NotificationHarness harness = new NotificationHarness(database, service, new NotificationEditor(database, protector), user);
            if (relay) service.AddSender(harness.Relay);
            service.AddSender(harness.Ntfy);
            service.AddSender(harness.Webhook);
            if (start) service.Start();
            return harness;
        }

        /// <summary>
        /// Add a camera.
        /// </summary>
        public Task<Camera> CameraAsync(string name, CancellationToken ct)
        {
            return Database.Cameras.CreateAsync(new Camera { Name = name, Hostname = "127.0.0.1" }, ct);
        }

        /// <summary>
        /// Store an event.
        /// </summary>
        public Task<CameraEvent> EventAsync(Camera camera, CameraEventTypeEnum type, CancellationToken ct)
        {
            return Database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = type, StartUtc = DateTime.UtcNow }, ct);
        }

        /// <summary>
        /// Register a phone for the test user, with a German locale.
        /// </summary>
        public Task<NotificationDevice> DeviceAsync(string name, CancellationToken ct)
        {
            _Phones++;
            NotificationDeviceRegisterRequest request = new NotificationDeviceRegisterRequest
            {
                PushToken = "ExponentPushToken[test-" + name + "-" + _Phones + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "]",
                Platform = _Phones % 2 == 0 ? NotificationPlatformEnum.Android : NotificationPlatformEnum.Ios,
                Name = name,
                Locale = "de-DE"
            };
            return Editor.RegisterAsync(_User.Id, request, ct);
        }

        /// <summary>
        /// Choose a phone's cameras and switches.
        /// </summary>
        public Task ChooseAsync(NotificationDevice device, List<string>? cameras, bool motion, bool offline, CancellationToken ct)
        {
            NotificationDeviceUpdateRequest request = new NotificationDeviceUpdateRequest
            {
                Name = device.Name,
                AllCameras = cameras == null,
                CameraIds = cameras,
                MotionAlerts = motion,
                OfflineAlerts = offline
            };
            return Editor.UpdateDeviceAsync(device, request, ct);
        }

        /// <summary>
        /// Wait for the queue to empty.
        /// </summary>
        public async Task FlushAsync(CancellationToken ct)
        {
            Check.True(await Service.FlushAsync(10000, ct).ConfigureAwait(false), "queue emptied");
        }

        /// <summary>
        /// Deliveries, optionally for one target.
        /// </summary>
        public async Task<List<NotificationDelivery>> DeliveriesAsync(string? targetId, CancellationToken ct)
        {
            EnumerationResult<NotificationDelivery> page = await Database.NotificationDeliveries.EnumerateAsync(new NotificationDeliveryQuery { TargetId = targetId, MaxResults = 1000 }, ct).ConfigureAwait(false);
            return page.Objects;
        }

        /// <summary>
        /// Forget deliveries and sent alerts.
        /// </summary>
        public void Clear()
        {
            Database.ExecuteNonQueryAsync("DELETE FROM notificationdeliveries").GetAwaiter().GetResult();
            Relay.Clear();
            Ntfy.Clear();
            Webhook.Clear();
        }

        /// <summary>
        /// Stop and release everything.
        /// </summary>
        public void Dispose()
        {
            Service.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            Service.Dispose();
            Database.Dispose();
        }
    }
}
