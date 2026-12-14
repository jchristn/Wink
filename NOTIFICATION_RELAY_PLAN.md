# Phone alerts and the Wink notification relay: plan

Status: proposed. Nothing in this plan is built yet. Version numbers stay at 0.1.0 throughout; nothing here changes them.

## 1. What we are building

When the driveway camera sees someone at 2:14 a.m., the phone on the nightstand should buzz within a few seconds with
"Motion at Driveway". Tapping it should open that event in the Wink app, with the picture and the video, loaded straight
from the house. Today Wink has no way to tell anyone anything. The dashboard and the app only show what happened once
someone looks.

An iPhone gives an app no way to keep a connection open in the background, so a real-time alert on iOS has to come through
Apple's push service (APNs). Android is similar in practice: Firebase Cloud Messaging (FCM) is the only delivery path a
store app can count on without running a permanent foreground service. Both services only accept pushes signed with the
keys of the developer account that published the app. Those keys live with EAS, Expo's build service, and reach Apple and
Google through Expo's push service: the team's one APNs key cannot be downloaded again, and the Firebase key is uploaded to
EAS beside it. Every household's Wink server therefore needs a way to ask the publisher to send a push on its behalf,
without ever holding the publisher's credentials.

That is the notification relay: a small C# service the publisher runs on one EC2 instance. A household's Wink server
registers with it once, registers each phone's push token through it, and asks it to deliver an alert to those phones. The
relay adds the publisher's Expo access token and passes the alert to Expo's push service, which hands it to Apple or
Google. It stores device tokens and the server each belongs to,
and nothing else about the household. No pictures, no video, no camera list.

The relay is not the only way to get alerts. The same work gives every Wink server two channels that need no relay at all:
[ntfy](https://ntfy.sh) and a signed webhook. A household that wants nothing outside its own network can use those and
never turn the relay on. The relay is off until someone with the dashboard turns it on and accepts what it sends.

### What a person sees when this ships

- In the app, More > Alerts asks once for permission to show notifications, then lists the cameras with a switch each, a
  quiet-hours range, and "Pause alerts" for an hour, eight hours, or until morning. "Send a test alert" proves the path
  works end to end.
- Motion on a chosen camera, outside quiet hours, sends one alert per camera per cooldown (two minutes by default). Tapping
  it opens the event. A camera that goes offline can alert too, when chosen.
- In the dashboard, Settings > Alerts shows every phone that receives alerts (whose it is, which cameras, when it last got
  one, whether its last alert failed), the ntfy and webhook channels, the relay switch with a plain explanation of what
  leaves the house, and the recent alerts with their outcome.
- The publisher's relay has no user interface. It has health and metrics endpoints, an admin API behind a key, Grafana
  dashboards reachable only through SSH, and a runbook.

### What is out of scope for this plan

- Pictures inside the notification. On iOS that needs a Notification Service Extension, a second native target that fetches
  the picture from the house after the push arrives. It is planned as a follow-up (section 14) because it changes the iOS
  build, and the first version is useful without it.
- End-to-end encrypted alert text. Also a follow-up, for the same reason (it also needs the extension on iOS).
- Actions on the notification itself, such as "Mark reviewed". The app has to call the house with its stored session from
  the background, which is a separate piece of work.
- Alerts by SMS, email, or phone call.
- Arming and disarming. Alerts follow the per-phone camera choices and quiet hours, not a security mode.

## 2. Decisions this plan makes, and the ones it needs from you

The plan takes positions so that it can be built. D3, D4, D5, and D11 were answered by the owner on 2026-12-14.

| # | Decision | Choice in this plan |
|---|---|---|
| D1 | Where the relay code lives | In this repository, as `src/Wink.Relay.Core` and `src/Wink.Relay.Server`. One repo keeps the Wink server, its SDK for the relay, and the relay in one change when the contract moves. The repository is public, so people can read exactly what the relay keeps. |
| D2 | Hosting | One EC2 instance (t4g.micro, arm64, about $10 a month with its IPv4 address), Docker Compose, Caddy for HTTPS. |
| D3 | Relay address | **Decided:** `relay.usewink.net`. The apex `usewink.net` is the Wink website on GitHub Pages (`jchristn/usewink.net`); the `relay` name gets an A record to the relay's Elastic IP. Caddy needs the name for the certificate. `Relay.Url` in Wink's settings defaults to `https://relay.usewink.net`. |
| D4 | Apple key | **Decided:** the team's existing APNs key, held by EAS. Apple shows a `.p8` only once, and EAS does not give it back, so the relay cannot sign APNs requests itself. It sends through Expo's push service (`https://exp.host/--/api/v2/push/send`), which holds the key, and the app registers Expo push tokens. The relay holds one secret, an Expo access token for a robot user, and "Enhanced security for push notifications" is turned on for the project so that nobody without that token can push to a Wink phone even with its push token. |
| D5 | Firebase | **Decided:** created through the Firebase Management API, not by hand: a Google Cloud project for Wink, Firebase added to it, the Android app `ai.latticetech.wink`, its `google-services.json`, and a service account whose key is uploaded to EAS as the FCM V1 key. The relay never holds a Google credential. The key file stays in the private ops folder (mode 600). |
| D6 | Relay database | SQLite only. This is a declared divergence from BACKEND_ARCHITECTURE (section 11). |
| D7 | Alert text language | Written by the household's Wink server in the phone's language, which the app sends when it registers and again when the language changes. Expo's push API has no `loc-key`, so the phone cannot localize the text itself. The strings live only on the server, in `src/Wink.Core/Notifications/Strings/<locale>.json` for all 12 languages; the app ships none. The relay passes `Title` and `Body` through and never stores them. |
| D8 | What the alert says | "Motion at {camera name}" by default. A setting replaces the camera name with a generic "Motion detected" for households that do not want names to pass through Apple, Google, and the relay. |
| D9 | AOT | Not supported for the relay in this version. Stated under `AOT support` in the README, with the reason (section 10). |
| D10 | Relay on by default | No. Off until turned on in the dashboard, with what it sends spelled out beside the switch. ntfy and webhooks work with it off. |
| D11 | New native package in the app | **Approved:** `expo-notifications`, the only new native package. |
| D12 | Store builds | Two (iOS and Android production) at the end. `expo-notifications` is native code, so it cannot reach phones through an over-the-air update; it needs new binaries, reviewed by both stores. Each build uses EAS build credits, so each one is started only after you say so. |

## 3. How it fits together

```
 Phone (Wink app)                Home (Wink server)                     Publisher (EC2)                Apple / Google
 ----------------                ------------------                     ---------------                --------------
 asks permission
 gets push token  ---- token --> registers device (ntd_)
                                 registers token with relay ---------> relay device (rdv_)
                                                                        bound to this server
 ...
 camera sees motion              CameraWorker creates event (evt_)
                                 NotificationService decides:
                                   camera chosen? quiet hours?
                                   cooldown? paused?
                                 sends to relay (signed) ------------> checks server, device,
                                                                        rate limits; adds Expo token
                                                                        --> Expo push --> APNs / FCM --> phone
                                 sends to ntfy / webhook (direct) -----------------------------------------------> ntfy app
 taps alert
 opens /event/evt_... ---------> GET /api/v1/events/evt_...
```

The household server owns every decision about whether to alert. The relay only answers "may this server push to this
device right now" and does the delivery. That split keeps rules, quiet hours, and camera names in the house, and keeps the
relay small enough to audit.

### Components and where each lives

| Component | Path | New or changed |
|---|---|---|
| Alert rules, dispatch, alert text in 12 languages, ntfy and webhook senders | `src/Wink.Core/Notifications/` | New |
| Alert routes | `src/Wink.Server/Routes/NotificationDeviceRoutes.cs`, `NotificationChannelRoutes.cs`, `NotificationDeliveryRoutes.cs`, `RelayRoutes.cs` | New |
| Relay client SDK (C#) | `sdk/csharp/Wink.Relay.Sdk/` and `sdk/csharp/Wink.Relay.Sdk.Test/` | New |
| Relay domain, database, Expo push sender, receipt checker | `src/Wink.Relay.Core/` | New |
| Relay HTTP host | `src/Wink.Relay.Server/` | New |
| Relay deployment | `docker/relay/` (compose, Caddyfile, telemetry, `update.sh`/`.bat`, README runbook) | New |
| Shared client and types | `dashboard/src/shared/client.ts`, `types.ts` | Changed |
| Dashboard Alerts pages | `dashboard/src/views/AlertsView.jsx` and components | New |
| App alerts | `src/Wink.Mobile/src/notifications/`, `src/screens/AlertsScreen.tsx` | New |
| Tests | `src/Test.Shared` (Wink and relay suites), SDK harness, dashboard and app tests, `src/Test.Relay.Benchmark` | New and changed |
| Documents | README, REST_API.md, RELAY_REST_API.md, PRIVACY.md, GETTING_STARTED.md, DOCKERHUB_README.md, TESTING.md, CHANGELOG.md, Postman collections | New and changed |

## 4. The Wink server

### 4.1 Where alerts start

There is no event bus today. `CameraWorker.DetectMotionOnceAsync` creates the motion event and calls
`ICameraHost.OnMotionStarted(camera, event)`, whose only implementer is `CameraManager`, which starts the snapshot. Offline
and online events come from `CameraWorker.SetStatusAsync`.

The plan adds one method to `ICameraHost`, `OnCameraEvent(Camera camera, CameraEvent cameraEvent)`, called for every event
`CameraWorker` creates (motion, offline, online). `CameraManager` forwards it to `NotificationService.Enqueue`. Keeping the
call in `CameraWorker` and the decision in `NotificationService` means the worker never waits on the network.

The alert does not wait for the snapshot or the AI description. Motion alerts are about speed, and the description can take
up to `Analysis.TimeoutMs` (two minutes by default) or never arrive. The app shows both when the event opens.

### 4.2 NotificationService

`src/Wink.Core/Notifications/NotificationService.cs` (with `INotificationService`) follows the `AuditService` pattern: a
bounded `Channel<NotificationRequest>` (capacity 500, `DropOldest`, with a dropped-alerts counter), one reader loop, and
`Start()`, `StopAsync(CancellationToken)`, `Dispose()`. `WinkServer.StartAsync` starts it after `Cameras` and stops it
before them.

For each request the service:

1. Reads `Settings.Notifications` live. If `Enable` is false, it records nothing and returns.
2. Applies the cooldown per camera and per event type: one alert per `CooldownSeconds` (default 120, 0 to 3600). A burst of
   motion at the front door becomes one alert.
3. Lists the active devices and channels whose camera set includes the camera (`AllCameras` or a row in the child table).
4. Skips each target that is paused (`PausedUntilUtc` in the future) or inside its quiet hours. Quiet hours are minutes of
   the day in the household time zone (`Cameras.TimeZone`, falling back to the server's zone), and a range such as 22:00 to
   07:00 wraps midnight.
5. Sends to each target through its sender, with a per-attempt timeout (`SendTimeoutMs`, default 10000) and up to
   `MaxAttempts` (default 3) with backoff of 2 and 8 seconds for errors the sender marks as temporary.
6. Writes one `NotificationDelivery` row per target with the outcome, and updates the target's `LastDeliveredUtc` or
   `LastFailureUtc` and `LastFailure`.
7. When the relay reports a device as gone (Expo's `DeviceNotRegistered`, at once or from a later receipt), sets the
   device inactive with the reason `TokenExpired`. The app registers again the next time it opens.

Senders implement `INotificationSender` with `NotificationTargetTypeEnum Type { get; }` and
`Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token)`:

- `RelayNotificationSender` uses the SDK (section 6). It groups devices by locale, writes the title and body for each
  group from the string files (D7), with the camera name or without it per `IncludeCameraNames`, and sends up to 50
  devices per relay request.
- `NtfyNotificationSender` posts to `{ServerUrl}/{Topic}` with the title, the message, `Click` set to the dashboard event
  URL, `Tags` set to `rotating_light` for offline alerts, and an optional access token. When `AttachSnapshot` is on and the
  snapshot is ready within `SnapshotWaitSeconds` (default 5), it attaches the JPEG.
- `WebhookNotificationSender` posts JSON (`EventId`, `EventType`, `CameraId`, `CameraName`, `StartUtc`, `DashboardUrl`,
  `SnapshotUrl` as a media ticket link valid for `WebhookLinkMinutes`, default 60) with headers `X-Wink-Timestamp` and
  `X-Wink-Signature` (HMAC-SHA256 of timestamp, a period, and the body, with the channel secret). REST_API.md documents how
  to check the signature.

A test alert goes through the same path with `EventType` `Test`, skipping cooldown, quiet hours, and pause, so that
"Send a test alert" proves exactly what a real alert would do.

### 4.3 Data

Schema migration 4, in all four providers (`Sqlite`, `Mysql`, `Postgresql`, `SqlServer`), adds these tables. Each entity
gets an `I{X}Methods` interface, a `{X}MethodsBase` in `Database/Common` with typed columns and `ApplyFilters`, a thin class
per provider, and a property on `DatabaseDriverBase`. IDs come from `IdGenerator.Generate` with the prefixes added to
`Constants.cs`.

| Table | Prefix | Columns (besides `id`, `createdutc`, `lastupdateutc`) |
|---|---|---|
| `notificationdevices` | `ntd_` | `userid`, `name`, `platform` (`Ios`, `Android`), `pushtokenencrypted`, `pushtokenhash` (SHA-256, unique, for upsert), `tokenlastfour`, `appversion`, `locale`, `allcameras`, `motionalerts`, `offlinealerts`, `quietstartminute`, `quietendminute` (both null for none), `pauseduntilutc`, `relaydeviceid`, `lastdeliveredutc`, `lastfailureutc`, `lastfailure`, `active`, `inactivereason` |
| `notificationdevicecameras` | none | `deviceid`, `cameraid` (primary key on both) |
| `notificationchannels` | `nch_` | `name`, `type` (`Ntfy`, `Webhook`), `url`, `topic`, `secretencrypted`, `secretlastfour`, `allcameras`, `motionalerts`, `offlinealerts`, `attachsnapshot`, `lastdeliveredutc`, `lastfailureutc`, `lastfailure`, `active` |
| `notificationchannelcameras` | none | `channelid`, `cameraid` |
| `notificationdeliveries` | `ntf_` | `eventid` (null for tests), `cameraid`, `eventtype`, `targettype` (`Device`, `Channel`), `targetid`, `sender` (`Relay`, `Ntfy`, `Webhook`), `outcome` (`Delivered`, `Failed`, `Gone`, `RateLimited`, `Skipped`), `statuscode`, `error`, `attempts`, `durationms` |

Secrets are encrypted with `SecretProtector` under two new purposes, `notification-push-token` and
`notification-channel-secret`. Responses never include a push token or a channel secret, only the last four characters.

Cascades: `UserAccountMethodsBase` deletes the user's devices and their camera rows. `CameraMethodsBase` deletes the
camera's rows from both camera child tables. Deleting a device or channel deletes its camera rows. Deliveries are kept and
pruned by `MaintenanceService` after `DeliveryRetentionDays` (default 30).

A device belongs to a user, not a session. The app refreshes its session token every time it comes to the front, and
`/v1.0/token/refresh` replaces the session, so a device keyed by session would be orphaned many times a day.

### 4.4 Settings

A new `NotificationSettings` class in `src/Wink.Core/Settings/`, a `Notifications` property on `WinkSettings`, and a
`Notifications` block in `docker/wink.json`. Numbers use backing fields with `Math.Clamp` and XML docs that state default,
minimum, and maximum, as the other settings classes do.

| Setting | Default | Range | Applies |
|---|---|---|---|
| `Enable` | `true` | | Live |
| `CooldownSeconds` | `120` | 0 to 3600 | Live |
| `IncludeCameraNames` | `true` | | Live |
| `SendTimeoutMs` | `10000` | 1000 to 60000 | Live |
| `MaxAttempts` | `3` | 1 to 5 | Live |
| `SnapshotWaitSeconds` | `5` | 0 to 30 | Live |
| `WebhookLinkMinutes` | `60` | 5 to 1440 | Live |
| `DeliveryRetentionDays` | `30` | 1 to 365 | Live |
| `Relay.Enable` | `false` | | Live |
| `Relay.Url` | `https://relay.usewink.net` (D3) | https URL | Live |
| `Relay.AccessKey` | `null` | | Live, read-only in the form, set by registration |
| `Relay.SecretKey` | `null` | | Live, secret |
| `PublicUrl` | `null` | http or https URL | Live, used for links in ntfy and webhook alerts |

`SettingsManager` changes: `Notifications.Relay.SecretKey` joins `_SecretPaths`, `GetMasked`, `Restore` in `UpdateAsync`,
and the mask check in `Validate`. `Relay.AccessKey` joins `_ReadOnlyPaths`. Environment overrides `WINK_RELAY_URL`,
`WINK_RELAY_ACCESS_KEY`, and `WINK_RELAY_SECRET_KEY` join `_OverrideVariables`. `Validate` rejects a relay URL that is not
https (except `http://127.0.0.1` for tests) and a `PublicUrl` that is not http or https.

### 4.5 Routes

Every route is registered through `RouteRegistrar` with OpenAPI metadata, under a new `Alerts` tag added in
`WinkServer.BuildWebserver`. Every list takes `EnumerationQuery` (through a typed query class) and returns
`EnumerationResult<T>`, with both `GET` and `POST .../enumerate`. All routes are `Authenticated`; Wink has no roles.

| Method and path | What it does |
|---|---|
| `POST /api/v1/notifications/devices/register` | Called by the app after sign-in and on every token change. Upserts by token hash for the signed-in user. Registers or refreshes the token with the relay when the relay is on and this server is registered. A relay failure does not fail the registration: it becomes the phone's `LastFailure`, and the phone joins the relay when it is next needed for an alert. Returns the device. |
| `GET /api/v1/notifications/devices`, `POST .../enumerate` | Lists devices. Filters: `userId`, `platform`, `active`. |
| `GET /api/v1/notifications/devices/{id}` | One device. |
| `PUT /api/v1/notifications/devices/{id}` | Name, cameras, motion and offline switches, quiet hours, pause. |
| `DELETE /api/v1/notifications/devices/{id}` | Removes the device here and at the relay (a 404 or any other failure at the relay does not stop it). The app calls it at sign-out. |
| `POST /api/v1/notifications/devices/{id}/test` | Sends a test alert and returns the delivery. |
| `GET /api/v1/notifications/devices/{id}/cameras`, `POST .../enumerate` | The device's chosen cameras, paged, so a device record never embeds an unbounded list. |
| `GET`, `POST`, `PUT`, `DELETE /api/v1/notifications/channels[/{id}]`, `POST .../enumerate` | ntfy and webhook channels, the same shape as AI connections (secrets set or not set, never echoed). |
| `POST /api/v1/notifications/channels/{id}/test` | Sends a test alert to the channel. |
| `GET /api/v1/notifications/channels/{id}/cameras`, `POST .../enumerate` | The channel's chosen cameras. |
| `GET /api/v1/notifications/deliveries`, `POST .../enumerate` | Recent alerts. Filters: `eventId`, `cameraId`, `targetId`, `outcome`, created range. |
| `GET /api/v1/notifications/relay` | Relay status: on or off, registered or not, server ID at the relay, last contact, last error, device count. While the relay is on and this server is registered, the relay's record of the server is asked for at most every 30 seconds and gives `ServerId` and `DeviceCount`. A relay that cannot be reached shows in `LastError`; the route still answers 200. |
| `POST /api/v1/notifications/relay/register` | Registers this server with the relay, stores the credential, and registers every active phone the relay does not know. Idempotent: a stored credential is kept and the status is read again. 409 while the relay is off, 429 when the relay limits registrations (with the wait), 502 when the relay cannot be reached, does not answer in time, or refuses (with the reason). |
| `DELETE /api/v1/notifications/relay/register` | Tells the relay to forget this server and its devices (401 and 404 from the relay are not errors), clears the credential, and clears every phone's relay link. Idempotent. 502 when the relay cannot be reached, with the credential kept so the call can be repeated. |

Audit records (`AuditService`) are written for device and channel changes, relay registration and removal (successes and
failures), relay status reads that reach the relay (not cached ones), and test alerts, with a new `ResourceTypeEnum` value `Notification`. Request history redacts the `PushToken` and `Secret` fields
of request bodies, not only headers. `RequestHistoryCaptureService` gets a field-name list for that.

### 4.6 Telemetry

New instruments in `WinkMetrics`, named in `TelemetryNames`, with low-cardinality tags only (`sender`, `outcome`,
`event_type`, `stage`). No device, camera, or household identifiers in labels.

| Instrument | Type | Tags |
|---|---|---|
| `wink.notifications.total` | Counter | `sender`, `outcome`, `event_type` |
| `wink.notifications.duration` | Histogram (seconds) | `sender` |
| `wink.notifications.dropped` | Counter | |
| `wink.notifications.stage.duration` | Histogram (seconds) | `stage` (`queued`, `rules`, `send`) |
| `wink.notifications.devices` | ObservableGauge | `platform` |

Each request gets a root activity `notification dispatch` with child activities `stage:rules` and one
`<sender> send` per target. Span status is set on caught failures. A new Grafana dashboard,
`assets/grafana/wink-notifications.json`, mirrored to `docker/grafana/dashboards/`, shows alerts by sender and outcome,
p95 send time per sender, drops, and active devices.

## 5. The relay

### 5.1 Projects

`src/Wink.Relay.Core` holds models, requests, responses, the database layer, services, the Expo push sender, and the
receipt checker.
`src/Wink.Relay.Server` holds the Watson host, route registrars, authentication, settings loading, telemetry, and
`Program.cs`. Both target `net10.0`, reference only what they need (no `Wink.Core`), and are added to `src/Wink.sln`. The
image is built from `src/Wink.Relay.Server/Dockerfile` and published as `jchristn77/wink-relay`. New scripts
`build-relay.sh` and `build-relay.bat` mirror `build-server.sh`, and `build-all.sh` and `.bat` call them.

The layout follows BACKEND_ARCHITECTURE: `Models/`, `Requests/`, `Responses/`, `Enums/`, `Settings/`, `Database/` with
`Interfaces/`, `Common/`, and `Sqlite/Implementations` and `Sqlite/Queries`, `Services/`, `Helpers/IdGenerator.cs`,
`Constants.cs`. One type per file, `using` inside the namespace, no `var`, no tuples, `_PascalCase` private fields,
`CancellationToken` and `ConfigureAwait(false)` on every await, XML docs on every public member, specific exceptions, and
nullable reference types on.

### 5.2 Data

| Table | Prefix | Columns (besides `id`, `createdutc`, `lastupdateutc`) |
|---|---|---|
| `servers` | `srv_` | `accesskey` (`access_` plus 32 alphanumerics, unique), `secretencrypted` (AES-GCM with the relay's key; see 5.3), `secretlastfour`, `previoussecretencrypted` and `previoussecretexpiresutc` (the secret before the last rotation, accepted until then), `name` (sent by the server, for example "Wink 0.1.0"), `version`, `sourceip` at registration, `lastusedutc`, `lastsourceip`, `active`, `disabledreason` |
| `devices` | `rdv_` | `serverid`, `platform`, `tokenencrypted` (AES-GCM with the relay's key; an Expo push token), `tokenhash` (unique per server), `lastpushutc`, `lastfailureutc`, `lastfailure`, `active` |
| `pushes` | `psh_` | `serverid`, `deviceid`, `platform`, `outcome`, `providerstatus`, `providerreason`, `ticketid` (Expo's), `receiptcheckedutc`, `durationms` (no alert text, no event ID, no camera name) |
| `nonces` | none | `accesskey`, `nonce`, `expiresutc` (replay protection, pruned every minute) |
| `auditrecords` | `aud_` | as in Wink: `eventtype`, `principal`, `sourceip`, `requestid`, `resourceid`, `result`, `detail` |
| `requesthistory` | `req_` | the standard table, with capture off by default (section 11) |
| `schema_migrations` | | the standard tracking table |

`pushes` rows are kept for `PushRetentionDays` (default 7) and exist for rate limiting, abuse review, and metrics. The text
of an alert is never written to disk, never logged, and never put in a span attribute.

### 5.3 Authentication

Three kinds of caller, each with one scheme:

- **Anonymous**, for `POST /v1.0/servers` (registration) and `GET /v1.0/api/health`. Registration is rate limited per
  source IP (`RegistrationsPerIpPerHour`, default 5) and returns 429 past it.
- **A Wink server**, signed requests as in AUTHENTICATION "Access Key And Secret Key Authentication": headers
  `x-access-key`, `x-date` (RFC 3339 UTC), `x-nonce` (at least 16 random bytes, base64url), and `x-signature`, the
  base64url HMAC-SHA256 of `METHOD\nPATH\nCANONICAL_QUERY\nx-date\nx-nonce\nSHA256_HEX(BODY)` with the secret key. Skew is
  limited to 300 seconds (`ClockSkewSeconds`), nonces are unique per key within that window, and the comparison is
  constant time. The secret is returned once at registration. Checking an HMAC needs the secret itself, so the relay
  keeps it encrypted (AES-GCM with the relay's key, as for push tokens) with its last four characters, not a one-way
  hash. After a rotation the previous secret is accepted for `RotationGraceSeconds` (default 300). Sending the secret
  directly (`x-secret-key`) is not accepted.
- **The publisher**, `x-api-key` on `/api/v1/...` admin routes only, compared in constant time, never accepted on data
  routes, and every use audited. The key comes from `WINK_RELAY_ADMIN_KEY` and is rotated by changing the variable and
  restarting.

A request that carries more than one scheme is rejected with 400. A disabled server gets 401 with reason
`ServerDisabled`. Every lookup of a device is filtered by the calling server's ID, so one server can never push to,
read, or delete another's device even with a guessed ID.

### 5.4 Routes

Data routes (signed):

| Method and path | What it does |
|---|---|
| `POST /v1.0/servers` | Anonymous. Body: `Name`, `Version`. Returns `ServerId`, `AccessKey`, `SecretKey` (once). 201. |
| `GET /v1.0/servers/self` | This server's record without secrets, and its device count. |
| `POST /v1.0/servers/self/rotate` | Returns a new secret; the old one stops working after `RotationGraceSeconds` (default 300), so a server can switch without dropping alerts. |
| `DELETE /v1.0/servers/self` | Deletes this server and all its devices. 204. |
| `POST /v1.0/devices` | Body: `Platform`, `Token` (an Expo push token, checked for the `ExponentPushToken[...]` form). Upserts by token for this server. Returns `DeviceId`. |
| `GET /v1.0/devices`, `POST /v1.0/devices/enumerate` | This server's devices, paged, without tokens. |
| `DELETE /v1.0/devices/{id}` | 204. |
| `POST /v1.0/notifications` | Body: up to 50 `DeviceIds`, `Title` (up to 64 characters), `Body` (up to 178), `Data` (`EventId`, `CameraId`, `EventType`, only IDs and an enum), `TimeToLiveSeconds` (0 to 3600). Returns one result per device: `Accepted` (Expo took it; a later receipt can still say the device is gone), `Gone`, `RateLimited`, `Failed`, `NotFound`. A bounded batch, not a list endpoint. |

Admin routes (`x-api-key`), with `EnumerationResult<T>` on every list:

| Method and path | What it does |
|---|---|
| `GET /api/v1/servers`, `POST .../enumerate` | Servers, with filters `active`, `search` (name), created range. |
| `GET /api/v1/servers/{id}` | One server and its counts. |
| `PUT /api/v1/servers/{id}` | `Active`, `DisabledReason`. Disabling revokes immediately. |
| `DELETE /api/v1/servers/{id}` | Deletes the server and its devices (cascade). |
| `GET /api/v1/pushes`, `POST .../enumerate` | Pushes with filters `serverId`, `outcome`, created range. |
| `GET /api/v1/audit`, `POST .../enumerate`, `DELETE /api/v1/audit?before=` | Audit records. |
| `GET /v1.0/api/request-history` and the standard set | Present and empty while capture is off. |
| `GET /v1.0/settings`, `PUT /v1.0/settings`, `POST /v1.0/restart` | Settings with secrets masked, as in Wink. |
| `GET /openapi.json` | OpenAPI document. |

### 5.5 Limits

Every limit is a setting with a default, because the right numbers will only be known from real traffic.

| Setting | Default | Meaning |
|---|---|---|
| `PushesPerServerPerHour` | 600 | A busy house with eight cameras and four phones stays far below this with a two-minute cooldown. |
| `PushesPerDevicePerHour` | 120 | |
| `DevicesPerServer` | 25 | |
| `RegistrationsPerIpPerHour` | 5 | |
| `MaxBatch` | 50 | Devices per `POST /v1.0/notifications`. |

Past a limit the relay answers 429 with `Retry-After` for the whole request (server and registration limits) or
`RateLimited` per device (device limit). Limits are counted in memory per process and checked against `pushes` on start,
which is enough for one instance.

### 5.6 Delivery

`ExpoPushSender`, behind `IPushSender`, posts one request per batch to `{BaseUrl}/--/api/v2/push/send` with
`Authorization: Bearer <Expo access token>`, `Accept-Encoding: gzip`, and one message per device:
`{"to":"ExponentPushToken[...]","title":"...","body":"...","data":{...Data},"sound":"default","priority":"high",
"channelId":"motion","ttl":<TimeToLiveSeconds>}`. Expo answers with one ticket per message. A ticket with status `ok`
gives `Accepted` and its ticket ID is stored on the push row. A ticket error `DeviceNotRegistered` marks the device
inactive and gives `Gone`. `MessageRateExceeded` and HTTP 429 give `RateLimited` with backoff, and other errors give
`Failed` with Expo's message as the reason.

Apple and Google answer Expo after the ticket, so the final word comes from a receipt. `ReceiptService` runs every minute,
takes push rows older than `ReceiptDelaySeconds` (default 900, as Expo advises) that have a ticket and no check yet, asks
`{BaseUrl}/--/api/v2/push/getReceipts` for up to 1000 IDs at a time, and records the outcome. A receipt with
`DeviceNotRegistered` marks the device inactive, so the next push to it returns `Gone` to the Wink server, which deactivates
its own record. Receipts that Expo no longer has after 24 hours are recorded as `Unknown`.

The sender takes its base URL from settings so that tests point it at a fake, and records the outcome, duration, and
Expo's reason. Expo sees the push token and the alert text in transit, as Apple and Google do; the privacy texts say so
(section 12).

### 5.7 Settings

`relay.json` (template in `docker/relay/relay.json`, copied into the image as the first-start default, like
`docker/wink.json`):

| Section | Settings |
|---|---|
| `Rest` | `Hostname` `0.0.0.0`, `Port` 8900, `TrustForwardedHeaders` `true` only because Caddy is the declared proxy, `TrustedProxies` |
| `Database` | `Filename` `/app/data/relay.db` |
| `Security` | `EncryptionKey` (env `WINK_RELAY_ENCRYPTION_KEY`), `AdminKey` (env `WINK_RELAY_ADMIN_KEY`), `ClockSkewSeconds`, `RotationGraceSeconds` |
| `Expo` | `AccessToken` (env `WINK_RELAY_EXPO_ACCESS_TOKEN`, masked in responses), `BaseUrl` `https://exp.host`, `ReceiptDelaySeconds` 900, `ReceiptBatchSize` 1000 |
| `Limits` | the table in 5.5 |
| `Retention` | `PushRetentionDays` 7, `AuditRetentionDays` 90 |
| `RequestHistory` | `Enabled` `false`, the standard size limits, `RetentionDays` 30 |
| `Logging`, `Telemetry` | as in Wink |

The Expo access token comes only from `.env` on the host. It is never baked into the image or committed, and `.env` is
listed in `.gitignore` and `.dockerignore`.

### 5.8 Telemetry

Watson 8.0.4 (the version Wink uses; the standard asks for 7.1 or later) with `Settings.Telemetry` metrics, traces, and context propagation on, plus a `WinkRelay` meter and
activity source:

| Instrument | Type | Tags |
|---|---|---|
| `wink_relay.pushes.total` | Counter | `platform`, `outcome` |
| `wink_relay.provider.duration` | Histogram (seconds) | `operation` (`send`, `receipts`) |
| `wink_relay.provider.requests` | Counter | `operation`, `outcome` |
| `wink_relay.rate_limited.total` | Counter | `limit` |
| `wink_relay.registrations.total` | Counter | `outcome` |
| `wink_relay.auth.requests` | Counter | `scheme`, `outcome` |
| `wink_relay.servers`, `wink_relay.devices` | ObservableGauge | `platform` for devices |

Spans: `expo send` and `expo receipts` with `server.address`, `http.response.status_code`, and the outcome. Server and
device IDs may appear on spans, never on metric labels. Three dashboards, `assets/grafana/wink-relay-overview.json`,
`wink-relay-http.json`, and `wink-relay-providers.json`, mirrored identically to `docker/relay/grafana/dashboards/`, with a
CI `diff -r` like the existing one.

## 6. The relay SDK

`sdk/csharp/Wink.Relay.Sdk` is the only code that speaks the relay's protocol: `RelayClient` with `RegisterAsync`,
`GetSelfAsync`, `RotateAsync`, `DeleteSelfAsync`, `RegisterDeviceAsync`, `EnumerateDevicesAsync`, `DeleteDeviceAsync`, and
`SendAsync`, the request signer, typed requests and responses, and `RelayException` with `StatusCode` and `Reason`. It
uses one `HttpClient` passed in or created per client, `127.0.0.1` in every example and test, and no dependency on
`Wink.Core`. `Wink.Core` references it as a project reference.

`sdk/csharp/Wink.Relay.Sdk.Test` is its harness: a console runner over Touchstone suites that starts an in-process relay on
a free `127.0.0.1` port with a fake Expo push service, and covers signing, every call, paging through devices with `skip` and with
`continuationToken`, error mapping (401, 404, 409, 429), and rotation. `sdk/csharp/README.md` documents installation,
every call with an example, and the signing scheme for anyone writing a client in another language.

There is no TypeScript or other SDK for the relay. The dashboard and the app never talk to it; they talk to the Wink server,
through the shared client that already exists.

## 7. The dashboard

### 7.1 Route inventory

| Route | Job | Resources | Actions and modals | Empty and error states |
|---|---|---|---|---|
| `/dashboard/alerts` (tab "Phones") | See who gets alerts and fix one that stopped | `notifications/devices`, `notifications/deliveries` | Edit (name, cameras, quiet hours, pause), Send a test alert, Remove (confirm), View JSON | Empty: "No phones get alerts yet. Open the Wink app on a phone, sign in, and turn on Alerts in More." Error with retry. |
| `/dashboard/alerts/channels` (tab "Other ways") | Send alerts to ntfy or a webhook | `notifications/channels` | + Add, Edit, Send a test alert, Delete (confirm), View JSON | Empty with what ntfy is and a link to it. |
| `/dashboard/alerts/history` (tab "Recent alerts") | See what was sent and what failed | `notifications/deliveries` | Open the event, View JSON | Empty: "No alerts yet." |
| Settings > Alerts section | Turn alerts on, cooldown, names in alerts, the relay | `/v1.0/settings`, `notifications/relay` | Relay switch with a confirm that lists what is sent, Register again, Forget this server at the relay (confirm) | Relay unreachable shown inline with the last error. |

Alerts joins the `setup` navigation group in `routes.js` as its own workspace with the three tabs. Every page uses
`PageHeader` with the auto-refresh choice (default 30 seconds on Phones and Recent alerts, None on Other ways).

### 7.2 Pages

- **Phones** is a `ResourceView` with columns Name, Person, Platform, Cameras ("All" or a count with the names in a
  tooltip, joined with `Intl.ListFormat`), Quiet hours, Last alert (relative time), and Status (`StatusBadge`: Receiving,
  Paused until, Failing with the reason, Token expired). Rows open an edit modal with a camera checklist, motion and offline
  switches, quiet-hours start and end (`<input type="time">`, validated so that both or neither are set), and pause choices.
- **Other ways** is a `ResourceView` with a form that changes with the type: ntfy (server URL, default `https://ntfy.sh`,
  topic with a "Make a random topic" button, optional access token as a secret field, attach the picture) and webhook (URL,
  secret with "Make one", a copyable sample of the JSON and of how to check the signature). Both have the camera checklist
  and the motion and offline switches.
- **Recent alerts** is a `ResourceView` over deliveries with filters for outcome, camera, and time, and rows that open the
  event in `EventModal`.
- **Settings > Alerts** is a new `SETTINGS_SECTIONS` entry `notifications`, added to the `settings.groups` list in
  `check-i18n.mjs`. The relay is a panel inside it, not plain fields: status, the switch, and the explanation "When this is
  on, each alert goes from this computer to the Wink relay, which passes it to Apple or Google. The relay sees the phone's
  push address and the alert text ('Motion at Driveway'), and so does Expo's push service on the way to Apple or Google.
  Neither sees pictures, video, or your address." Turning it on
  opens a confirm modal with the same text and the setting for camera names, then calls register.

Every string is in all 12 catalogs, including `aria-label`, `title`, and toast text. Times go through `formatTime`,
`formatRelativeTime`, and `formatDuration`. Destructive actions use `ConfirmModal`. Secret fields show set or not set and
are only sent when changed. The pages are checked at 1280, 768, and 390 pixels, light and dark, Arabic right to left, and
in loading, empty, error, and populated states, with Playwright screenshots attached to the pull request.

### 7.3 Shared client

`dashboard/src/shared/client.ts` gains `registerNotificationDevice`, `updateNotificationDevice`, `testNotificationDevice`,
`listNotificationDeviceCameras`, the channel equivalents, `listNotificationDeliveries`, `getRelayStatus`, `registerRelay`,
and `forgetRelay`, and the `Collection` union gains `notifications/devices`, `notifications/channels`, and
`notifications/deliveries`. `types.ts` gains `NotificationDevice`, `NotificationChannel`, `NotificationDelivery`,
`RelayStatus`, and the enums. The shared-module test in the app keeps them free of browser globals.

## 8. The mobile app

### 8.1 Package and build

- Add `expo-notifications` at the version that matches Expo SDK 57 (`npx expo install`), with its config plugin in
  `app.config.ts`: Android default channel `motion` (importance high, the Wink icon in white as `notification_icon`), and
  `"enableBackgroundRemoteNotifications": false`.
- iOS keeps `aps-environment` from the build. `withoutPersonalTeamEntitlements` already removes it for personal-team
  builds, which cannot receive pushes; the Alerts screen says so on those builds instead of failing.
- Android needs `google-services.json` from the Firebase project (D5). It is not committed: EAS gets it as a file
  environment variable (`GOOGLE_SERVICES_JSON`), and `app.config.ts` reads the path from that variable. Local builds read
  `secrets/google-services.json`, which is already ignored.
- Nothing else changes in the build. The APNs key already sits with EAS, the FCM V1 key joins it in M0, and
  `extra.eas.projectId` is already set, which `getExpoPushTokenAsync` needs.

### 8.2 Code

- `src/notifications/registration.ts`: asks for permission only from the Alerts screen (never at launch), gets the Expo
  push token with `getExpoPushTokenAsync({ projectId })` (Expo routes it to the sandbox or production APNs on its own), and
  calls `registerNotificationDevice` with platform, token, app version, and locale. The locale is sent again whenever the
  app's language changes, because the server writes the alert in it. It listens for token changes and
  registers again. Sign-out calls `DELETE` for this device before the session ends.
- `src/notifications/NotificationsProvider.tsx`, mounted inside `HomeProvider`: handles a tap on an alert, both while
  running (`addNotificationResponseReceivedListener`) and from a cold start (`getLastNotificationResponseAsync`), and opens
  `/event/{EventId}`. A test alert opens the Alerts screen. While the app is in front, an alert shows as a banner
  (`setNotificationHandler`) and refreshes the events list.
- `src/screens/AlertsScreen.tsx`, route `(more)/alerts`, row in More: the permission state (with a link to the system
  settings when it was refused), cameras with switches, motion and offline switches, quiet hours with two time pickers,
  pause (1 hour, 8 hours, until 7:00), Send a test alert, and a short note on what leaves the house. When the server has no
  way to deliver (relay off and no other channel), the screen says that the household admin needs to turn the relay on in
  the dashboard.
- Strings go in `src/i18n/mobile/<locale>.json` under `mobile.alerts.*`, in all 12 languages, including the text the
  system shows with the permission prompt. The alert texts are not in the app; the server writes them (D7).

## 9. Hosting the relay on EC2

### 9.1 What to create (one time)

1. An EC2 instance: t4g.micro, Ubuntu 24.04 LTS arm64, 8 GB gp3, in the region nearest most users. A security group with
   443 and 80 open (80 only for the certificate challenge and the redirect), and 22 open only to the publisher's address.
   IMDSv2 required.
2. An Elastic IP and a DNS A record `relay.usewink.net` pointing at it (D3), at the registrar that holds `usewink.net`,
   beside the GitHub Pages records for the website.
3. A CloudWatch billing alarm at $15 a month and a status-check alarm that emails the publisher.
4. A Data Lifecycle Manager policy that snapshots the volume daily and keeps 7.
5. Docker Engine and the Compose plugin, unattended security upgrades, and the non-root `ubuntu` user, which owns `~/relay` (mode 700) and is in the `docker` group.
6. `~/relay/.env` (mode 600) with `WINK_RELAY_ENCRYPTION_KEY`, `WINK_RELAY_ADMIN_KEY`, `WINK_RELAY_EXPO_ACCESS_TOKEN`,
   `RELAY_DOMAIN` (`relay.usewink.net`), and `GF_SECURITY_ADMIN_PASSWORD`.

### 9.2 The stack

`docker/relay/compose.yaml` works when it is the only file downloaded (with `.env` beside it):

- `wink-relay`: image `jchristn77/wink-relay:v0.1.0`, `restart: unless-stopped`, port 8900 on the internal network only,
  `./data:/app/data`, the environment from `.env`, and a healthcheck
  `["CMD", "curl", "-f", "http://127.0.0.1:8900/v1.0/api/health"]` with `interval: 5s`, `timeout: 5s`, `retries: 2`. The
  image installs `curl`.
- `caddy`: pinned version, ports 80 and 443, `Caddyfile` mounted read-only (`{$RELAY_DOMAIN} { reverse_proxy wink-relay:8900 }`
  with a block on `/api/v1/*` and `/v1.0/settings*` and `/v1.0/restart` from anything but `127.0.0.1`, so admin calls are
  made over SSH), a volume for certificates, `depends_on: wink-relay: condition: service_healthy`, and its own healthcheck.
- A `telemetry` profile with the collector, Prometheus, Tempo, and Grafana, pinned, bound to `127.0.0.1` only, with
  `GF_USERS_ALLOW_SIGN_UP=false` and the admin password from `.env`. The publisher reaches Grafana with
  `ssh -L 3000:127.0.0.1:3000`.

`docker/relay/update.sh` and `update.bat` run `docker compose pull`, `down`, `up -d`, and `ps -a`.
`docker/relay/factory/reset.sh` and `.bat` delete `data/` after a typed confirmation. `docker/relay/README.md` is the
runbook: first install, updates, rotating the admin key and the Expo access token, disabling an
abusive server, restoring from a snapshot, and reading the dashboards.

## 10. Tests

### 10.1 Server and relay (Touchstone)

The relay suites live in `src/Test.Shared` beside Wink's, in a new provider `RelaySuites` (static `All`, fresh descriptors on
each access), and `Test.Automated`, `Test.Xunit3`, and `Test.Nunit` run `WinkSuites.All` and `RelaySuites.All` together.
Each suite follows the `DeviceSuite` pattern: a static class, an `_Id`, and cases that take the case's `CancellationToken`,
create their own data, use `127.0.0.1`, and throw specific exceptions.

New fakes in `src/Test.Shared`:

- `FakeExpoPush`: an in-process host with `push/send` and `push/getReceipts`, checking the bearer token and answering
  `ok` tickets, ticket errors (`DeviceNotRegistered`, `MessageRateExceeded`, `InvalidCredentials`), 429, and 500 on
  request, and receipts that are `ok`, `DeviceNotRegistered`, or missing.
- `FakeNtfy` and `FakeWebhook`: record what arrived, including attachments and signature headers.
- `FakeRelay` is not needed: Wink's tests start the real relay in process against the fake providers, which tests the
  contract from both sides at once.

| Suite | Cases (each is one Touchstone case) |
|---|---|
| `NotificationSuite` (Wink) | Rules: camera chosen, all cameras, motion and offline switches. Cooldown per camera. Quiet hours inside, outside, across midnight, and in the household zone (Asia/Kolkata, as in `DeviceSuite`). Pause. Disabled setting sends nothing. Test alert ignores cooldown and quiet hours. Retry on temporary failures, none on permanent ones. Gone token deactivates the device. Dropped requests are counted when the queue is full. |
| `NotificationRouteSuite` (Wink) | Register upserts by token for the signed-in user; another user registering the same token moves it. Device and channel CRUD, camera child lists paged with `skip` and `continuationToken`, deliveries filters, every list's `GET` equal to its `POST .../enumerate`, `maxResults` clamped at 1000, secrets never echoed and set or not set shown, masked secrets not overwritten on update, audit records written, request history redacts tokens. |
| `NotificationSenderSuite` (Wink) | ntfy message, click link, attachment, access token. Webhook body and a signature checked the way REST_API.md says to. Relay sender batches over 50 devices and groups by locale. Alert text in each of the 12 languages, with and without camera names, and English for an unknown locale. |
| `NotificationEndToEndSuite` (Wink and relay) | A camera from `FakeCamera` moves, Wink sends through the in-process relay to `FakeExpoPush`, and the right device gets the right title, body, and IDs in its language. A receipt with `DeviceNotRegistered` ends with the device inactive at the relay and in Wink. Relay off sends only to channels. |
| `DatabaseSuite` additions (all providers) | Migration 4 applies on an empty and a version-3 database. Paging, ordering, and filters on the new tables. Cascades from users and cameras. |
| `RelayAuthSuite` | Registration and its rate limit. Signature checks: wrong secret, skew, reused nonce, changed body, changed query, two schemes at once. Disabled server. Admin key on admin routes only, and audited. Rotation with grace. |
| `RelayDeviceSuite` | Upsert by token, isolation (server A cannot read, push to, or delete server B's device), device limit, paging. |
| `RelayPushSuite` | Expo message shape and bearer token, ticket outcomes, receipts checked after the delay and in batches, gone and malformed tokens, Expo 429 and 500, server and device rate limits, batch and text length limits, the alert text is absent from the database and logs. |
| `RelayOperationsSuite` | Settings masked, update, restart. Retention pruning. Health. Request history empty while off. |

The relay does not support native AOT in this version (D9): it shares the reflection-based JSON and the SQLite provider
with Wink, which does not support it either. The README's `AOT support` section says so for both. If that changes,
`Test.Aot` for the relay follows BACKEND_TEST_ARCHITECTURE in full.

### 10.2 SDK

`sdk/csharp/Wink.Relay.Sdk.Test` as in section 6, run by CI as its own step.

### 10.3 Dashboard

Vitest, through `renderWithProviders`: Phones list and edit (quiet hours validation, camera checklist, pause), Remove with
confirm, Send a test alert with its toast, Other ways form switching by type and secret handling, Recent alerts filters and
opening an event, the Settings relay panel (confirm text, register, forget, unreachable error), and right-to-left rendering
of the Phones table. `check-i18n` catches missing and orphaned keys.

### 10.4 App

Jest, in `app.test.tsx` style with `renderRouter` and the fetch fake: permission refused, granted then registered (and the
right locale), language change and token change registers again, sign-out removes the device, tapping an alert from a cold start and
while running opens the event, a test alert opens Alerts, the screen's switches and quiet hours save, and the "admin needs to
turn on the relay" state. `expo-notifications` is mocked in `jest.setup.js`. A Maestro flow `e2e/05-alerts.yaml` covers the
screen on a simulator.

### 10.5 Benchmark

The relay is a networking service, so BENCHMARKING applies. `src/Test.Relay.Benchmark` (process name
`Wink.Relay.Benchmark`, `IsTestProject` false, no product references, one pooled `HttpClient` to `127.0.0.1`) runs against
`benchmarks/docker/compose.yaml` (project `wink-relay-bench`, the shipping relay image, a deterministic Expo push stub, and
non-default ports). Commands: `validate`, `delivery` (correct device and payload for every push, negative probes for bad
signatures, unknown devices, and gone tokens), `load` (closed and open loop at 10, 50, and 200 pushes a second), `resilience`
(provider slow, provider down), `compare`, and `history`, with exit codes 0, 1, 2, 3, and 130. `BENCHMARKING.md` states the
hypothesis to test first: one t4g.micro sustains 50 pushes a second at p95 under 200 ms of relay time with providers
stubbed. `ci-gate.sh` and `.bat` check delivery correctness against a committed baseline in a workflow that runs on every
push and pull request.

### 10.6 Continuous integration

`.github/workflows/tests.yml` gains: the relay suites (through the existing runners), the SDK harness, a relay image build,
`docker compose -f docker/relay/compose.yaml config`, the `diff -r` of the relay Grafana folders, and shellcheck over the new
scripts. The benchmark gate is `.github/workflows/relay-benchmark.yml`. Existing gap, fixed in the same change because the
standard forbids it: the workflow runs `dotnet test` on `Test.Xunit3` and `Test.Nunit`, where it should only build them and
run `Test.Automated`.

### 10.7 Simulated user testing

After the feature is complete, one session under SIMULATED_USER_TESTING, compose project `wink-usertest`, with every
provider stubbed (no push to a real phone without asking first). Personas: a first-time household turning alerts on from
the README; the person who gets the alerts (rules, pause, quiet hours, test); a developer wiring the webhook; the household
admin; the publisher running the relay on a fresh instance from `docker/relay/README.md`; and a hostile caller (forged
signatures, replayed requests, another server's device IDs, floods). "Restricted user" does not apply because Wink has no
roles, and the report says so. The report goes in `user-testing/<date>-alerts.md` with evidence under
`user-testing/evidence/`, which is ignored by git. You choose which findings to fix.

## 11. Where this plan departs from the standards, and why

| Standard | Rule | What this plan does | Why |
|---|---|---|---|
| BACKEND_ARCHITECTURE, Database | Four providers; must not become SQLite-only | Relay is SQLite only, behind the same `I{X}Methods` and `Database/Sqlite` layout, so another provider is a folder away | One instance, one small file, and a daily snapshot is the simplest thing that keeps it running. Four providers would quadruple the migration and test work for no user of the relay. |
| BACKEND_ARCHITECTURE, Request capture | Request history on | On the relay it exists but `Enabled` is `false` by default | Captured bodies would hold push tokens and alert text, which the relay promises not to keep. The standard allows turning it off. |
| AUTHENTICATION, Multi-tenant model, RBAC | Tenants, users, roles, permissions | The relay's tenant is a registered server; there are no users or roles. The publisher is one admin key. | The relay has one operator and many machine callers. Isolation by server ID keeps the isolation rules that matter. |
| AUTHENTICATION, Lockout | No rule given | Registration is rate limited per IP; bad signatures are rate limited per access key (20 a minute, then 429 for 10 minutes) | Fills the gap the standard leaves for machine callers. |
| AUTHENTICATION, Passwords | SHA-256 | Server secrets are stored encrypted (AES-GCM with the relay's key), not hashed | Signed requests need the secret to check the HMAC, so a one-way hash cannot work. The encryption key is only in the environment, never in the database or the image. |
| FRONTEND_ARCHITECTURE | A dashboard per service | The relay has none | Admin work is rare and done over SSH with the API and Grafana. A public admin page would be one more thing to attack. |
| INSTALLERS, GitHub Releases | Native installers for daemons | None for the relay | It is a Docker service run only by the publisher. |
| BACKEND_ARCHITECTURE, CORS | Preflight and PostRouting handlers | Registered, with no allowed origins | No browser ever calls the relay. |

## 12. Documents and assets

- **README.md**: a new section "Alerts on your phone" after "Mobile app" (what it does, turning it on, ntfy and webhooks,
  what the relay sees), the "Not included yet" line without push notifications, a "The Wink relay" subsection under
  Security, and the `AOT support` section covering the relay.
- **REST_API.md**: the hand-written part gains "Alerts" (registering a phone, the webhook body, checking the signature).
  The generated part comes from `python3 assets/postman/generate.py` against a running server.
- **RELAY_REST_API.md** (new): signing explained with a worked example, then every relay route with parameters, bodies,
  status codes, authentication, and examples, generated from the relay's `/openapi.json`.
- **Postman**: `generate.py` gains `--relay <url>`, writing `assets/postman/Wink.Relay.postman_collection.json` with
  variables `relayBaseUrl`, `relayAccessKey`, `relaySecretKey`, and `relayAdminKey`, a collection-level pre-request script
  that signs requests, folders Servers, Devices, Notifications, Admin, and Operations, and paging requests with `skip` and
  `continuationToken`. The Wink collection gains the Alerts folder.
- **PRIVACY.md**: rewrite "What the apps send and where". The current sentence "We do not run a service that the apps or
  the server send your data to" stops being true when the relay is on. New text says what goes to the relay (the push
  token, the alert text, the IDs of the event and camera, the server's address), how long it keeps it (tokens until removed,
  push outcomes 7 days, no alert text), that Expo's push service (650 Industries), Apple, and Google carry the alert
  onward and see the same text, that the relay is off by default, and that ntfy and webhooks bypass it. Plus a section on
  notifications permission.
- **usewink.net** (`jchristn/usewink.net`): the privacy page mirrors PRIVACY.md, and the home page gains alerts in "What it
  does". The store listings' privacy policy and marketing URLs move to the site.
- **GETTING_STARTED.md**: a step "Get alerts on your phone" after the app step.
- **DOCKERHUB_README.md**: the relay image under Images, with a pointer to `docker/relay/README.md` and a note that
  households do not run it.
- **TESTING.md**: running the relay locally, the SDK harness, the fakes, and the benchmark.
- **CHANGELOG.md**: entries under v0.1.0 for alerts, channels, the relay, the SDK, migration 4, and the settings.
- **Store listings**: App Store privacy answers gain Device ID (push token) used for App Functionality and not linked to
  identity; Play Data safety gains Device or other IDs, collected, not shared, for App functionality. App Review notes say
  how to trigger a test alert with the demo server.
- **Private ops notes** (not in the repository): the Firebase and Google Cloud project IDs, the service account's email,
  the location of its key file, the Expo robot user's name (never the token), the EC2 instance ID, and the location of the
  relay's `.env`.

## 13. Order of work

Each milestone ends with everything green (tests, lint, typecheck, build) and is useful on its own. Commits go to main.

| # | Milestone | Done when |
|---|---|---|
| M0 | Accounts and keys: Firebase project, Android app, `google-services.json`, FCM V1 key uploaded to EAS, Expo robot token, enhanced push security on | `eas credentials` shows the FCM V1 key for Android and the existing APNs key for iOS, and the private ops notes list them. |
| M1 | Wink server: data, settings, `NotificationService`, ntfy and webhook senders, routes, telemetry, tests | A real ntfy topic on a phone buzzes when a camera at home sees motion, and the Wink suites pass on all four databases. |
| M2 | Dashboard: Alerts workspace, Settings section without the relay panel, shared client, tests, translations | You add an ntfy channel, test it, and see it in Recent alerts. |
| M3 | Relay: projects, data, auth, routes, Expo push sender and receipts, settings, telemetry, tests | Relay suites pass against the fakes. |
| M4 | SDK and Wink integration: SDK and harness, relay sender, register and forget, relay panel in the dashboard | End-to-end suite passes with the in-process relay. |
| M5 | EC2: instance, DNS, compose, Caddy, alarms, snapshots, runbook | `curl https://relay.usewink.net/v1.0/api/health` answers from the internet, and the runbook has been followed once from an empty instance. |
| M6 | App: `expo-notifications`, Firebase config, registration, Alerts screen, tap handling, tests | A development build on a real iPhone and a real Android phone receives a test alert through the production relay. |
| M7 | Documents, Postman, privacy texts, store answers | Every document in section 12 is updated and the collections run green against local servers. |
| M8 | Benchmark and simulated user testing | Benchmark report committed, user-testing report delivered, chosen findings fixed. |
| M9 | Store builds (D12, with your go-ahead for each) | Production builds submitted with the new privacy answers. |

M1 and M2 can ship before the relay exists. That gives the household alerts through ntfy within days, and the relay work
then only adds a delivery path.

## 14. After this plan

Pictures in the alert and end-to-end encrypted alert text both need a Notification Service Extension on iOS, a small
native target that runs when a push arrives, fetches the snapshot from the house with a short-lived media ticket, and
decrypts the text with a key the app agreed with its server at registration. On Android the same work happens in a
`FirebaseMessagingService`. Expo's push API passes `mutableContent` through, so the extension works on this path. When
that ships, the relay and Expo see only an opaque blob and a device ID, and the privacy text gets shorter. It is the right next step once alerts have been in use long enough to show which cameras people actually choose.
