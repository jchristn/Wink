# Changelog

All notable changes to Wink are recorded in this file. Wink follows [Semantic Versioning](https://semver.org).

## v0.3.0 (alpha)

The server, dashboard, app, and relay share this version. Only the version of the relay changed.

- Video holds up on weak and changing connections, such as a phone on cellular, in the dashboard and the app, for live,
  recorded, and event video. Players wait through short drops instead of failing, nudge video that stands still, ask for
  a new link from where they stood when that does not help, and never give up while the network is down: they start
  again as soon as it is back, still playing if they were. Live video reconnects when the page or app comes back after
  20 seconds. A request for a link gives up after 20 seconds (45 for live video) instead of waiting forever. Safari on
  iPhone and iPad plays with its own player, and the dashboard uses hls.js elsewhere with retries and the right buffer
  for live and recorded video. Live playlists keep 20 parts instead of 8.
- Picture quality for recorded and event video, as for live video: Auto, High, or Low, in the dashboard (Footage, events,
  and the camera page) and the app (Footage, events, and the camera screen). Auto plays high, switches to low while the
  video keeps waiting for data, and goes back to high after a few minutes without trouble. A change goes on from the same
  moment. The choice is kept on each device.
- The server also records each camera's smaller stream, for low-quality playback, when the camera has one.
  `Recording.LowQuality` (on by default) turns this off. These files have no database rows: they sit in `low/` next to the
  recordings and are deleted with the main recording that covers them, by retention, by `StillRetentionHours`, by the
  storage limits, and when video or a camera is deleted. They count towards `Recording.MaxStorageGigabytes`.
  `POST /api/v1/cameras/{id}/playback` takes `Quality` (`high` or `low`) and answers `Quality` and `Qualities`. Where the
  smaller stream is missing, the main one fills in.
- The dashboard fits phones and tablets better. Safari on iPhone no longer stays zoomed in after sign-in, because fields
  have text of 16 pixels on touch screens. From and To in Events, Audit Log, and Request History no longer run over each
  other. Pages and windows use the height that Safari's bars leave free, the controls of Footage wrap instead of squeezing,
  and small buttons are larger on touch screens. On phones, the links to GitHub and Discord are in the menu, and the
  account button is in the top bar.
- Recorded video in Safari on iPhone starts at the moment picked. Before, it could freeze when Play was tapped, or start
  up to a minute early, because Safari cannot seek a video that has not played yet. It also no longer says "Loading..."
  until Play is tapped.
- Over the internet, `docker/compose.https.yaml` is recommended over a plain forwarded port for video: browsers open at
  most 6 connections to a plain HTTP address, and HTTPS lets them share one.

## Mobile app v0.2.1 (alpha)

Only the mobile app changed. The server, dashboard, and relay stay at v0.2.0.

- A saved password is filled in again on the sign-in screen, and when changing the password. The cover that hides the app
  while it is not in front opened during the face or finger check and took the focus from the password field.

## v0.2.0 (alpha, not released)

- The video of an event plays within seconds of its alert, in the dashboard and the app, and goes on while the rest is
  being recorded. Before, it waited for the recording file and for the end of the event, up to two minutes.
  `POST /api/v1/cameras/{id}/playback` takes `Follow` for a playlist that grows and answers `Growing`; without it, the
  playlist now includes the recording in progress as far as it is written.
- Events play from 10 seconds before the motion instead of 5 (3 in the list of events on Footage), and
  `Recording.MotionPaddingSeconds` is 30 by default instead of 10. A settings file that has the old value keeps it.
- `wink.json` and the relay's `relay.json` are written back after they are loaded, so settings that a new version adds
  appear in them with their defaults. Values from environment variables are still never written. Comments and unknown
  settings in the file are removed by this.
- The app shows its version at the bottom of Live and More.
- Alerts. Motion, a camera going offline, and a camera coming back can send an alert to phones with the Wink app, to an
  ntfy topic, and to a webhook.
  - The server decides every alert. Each phone and channel chooses its cameras and whether it wants motion or offline
    alerts; phones also have quiet hours in the household time zone and a pause. Alerts for the same camera and kind wait
    `Notifications.CooldownSeconds` (120 by default), are retried when the failure may pass, and are kept with their
    outcome as deliveries for `Notifications.DeliveryRetentionDays`. The server writes each phone's alert in the phone's
    language (12 languages), and `Notifications.IncludeCameraNames` set to false says "Motion detected" instead of naming
    the camera.
  - Webhooks are signed: `X-Wink-Timestamp` holds the Unix time in seconds, and `X-Wink-Signature` the lowercase
    hexadecimal HMAC-SHA256, keyed with the channel secret, of the timestamp, a period, and the body. ntfy alerts can carry
    the event's picture. Neither uses the relay.
  - The Wink app (More, then Alerts) asks for permission only there, registers the phone with an Expo push token in the
    app's language (again when the token or the language changes), and removes it at sign-out. Each phone chooses its
    cameras, motion and offline alerts, quiet hours, and a pause (1 hour, 8 hours, or until 07:00), and can send a test
    alert. A tapped alert opens its event, or Alerts for a test alert. The screen says when the household admin needs to
    turn on the relay, and when a build cannot get alerts. New native package `expo-notifications`; Android builds read
    `google-services.json` from the `GOOGLE_SERVICES_JSON` EAS file variable. New Maestro flow `e2e/05-alerts.yaml`.
  - The dashboard has Alerts under Setup. Phones lists every phone that gets alerts, with its cameras, quiet hours, last
    alert, and whether it is receiving, paused, failing, or has an expired token, and edits each one, sends it a test alert,
    or removes it. Other ways adds ntfy topics and signed webhooks, with a sample of the body and of checking the
    signature. Recent alerts shows every alert sent and its outcome, and opens its event. Settings has an Alerts section
    with the Wink relay switch, which says what leaves the house before it turns on, and registers or forgets this server.
  - The Wink notification relay (`src/Wink.Relay.Core` and `src/Wink.Relay.Server`, image `jchristn77/wink-relay`) is run
    only by the publisher, at `relay.usewink.net`, and is off in every Wink server until someone turns it on. It sends
    phone alerts through Expo's push service. A Wink server registers anonymously, signs every request with HMAC-SHA256,
    registers its phones' Expo push tokens (stored encrypted), and sends alerts whose title and body are never stored,
    logged, or traced. Limits per server, per device, and per registering address; lockout after repeated bad signatures;
    Expo receipts mark gone phones; admin routes for the publisher; Docker Compose with Caddy, a runbook, and three Grafana
    dashboards in `docker/relay`. Its API is in `RELAY_REST_API.md`.
  - The C# relay client `Wink.Relay.Sdk` is in `sdk/csharp`, with a test harness and the signing scheme documented for
    other languages. The Wink server uses it to register with the relay, register its phones, and send their alerts.
  - Through the relay, a Wink server sends each alert in batches of up to 50 phones, grouped by language. A phone joins the
    relay when the app registers it, or when it is first needed. A phone whose push token Expo no longer accepts is turned
    off with the reason TokenExpired, and comes back when the app opens. Leaving the relay deletes this server and its
    phones there and clears the keys; deleting a phone deletes it at the relay too. The relay routes answer 409 while the
    relay is off, 429 when the relay limits registrations, and 502 with the reason when it cannot be reached.
  - New settings block `Notifications` (with `PublicUrl` for links in ntfy and webhook alerts, and `Relay` for the relay),
    the variables `WINK_RELAY_URL`, `WINK_RELAY_ACCESS_KEY`, and `WINK_RELAY_SECRET_KEY`, endpoints under
    `/api/v1/notifications`, schema migration 4, and the Grafana dashboard "Wink Alerts".
  - Each delivery says why it did not arrive with `Reason`, a fixed word such as `QuietHours`, `RelayOff`, or
    `HttpStatus`, and `ReasonUntilUtc` for the end of a pause or of quiet hours, beside the English `Error`; phones and
    channels keep `LastFailureReason`. The dashboard (Recent alerts, Phones, Other ways, and the test alert) and the app's
    test alert show the reason in the person's language, with times in the household time zone. A phone or channel with
    `AllCameras` false and no camera in `CameraIds` is refused with `400`, since it could never get an alert.
  - The README explains alerts under "Alerts on your phone", `GETTING_STARTED.md` has a step for them, and `PRIVACY.md`
    says what the relay, Expo, Apple, and Google receive and how long the relay keeps it.

## v0.1.0 (alpha)

- Finds ONVIF cameras on the network, reads their make and model, and shows which are online.
- Records all day or on motion, and deletes recordings after `Recording.RetentionHours` (7 days by default).
- Playback of any camera at any recorded time, saved clips with their own retention, downloads, and deleting video by camera
  and period.
- Drag across the timeline to select a part of the day, and share it as a public link that anyone can watch and download
  without signing in, until it is no longer shared.
- Motion events with pictures, and optional AI descriptions.
- Every page of the dashboard and every screen of the app with data from the server has an auto-refresh choice: None, or
  every 15, 30, 60, 120, 180, or 300 seconds. Each page keeps its own choice, and starts at the rate it used before. A
  hidden browser tab or a phone app in the background waits, and catches up once when it is shown again. Settings are not
  replaced while they have changes that are not saved.
- A page opened in a new tab or window is signed in when another tab of the dashboard is, and the tabs follow each other
  when the session is renewed or signed out.
- A motion area per camera, painted over its picture in the dashboard and the app. Sensitivity 50 now needs 5% of the area to
  change (it was 1.4% of the picture) and motion to last about a second, which removes most false alarms from compression,
  leaves, and light.
- The motion grid is now "Areas to ignore": the whole picture is watched, and the parts marked dark are ignored, with
  buttons to watch or ignore everything. The sensitivity help gives examples: 50 for balance, 75 or more for small or
  distant movement, 25 or less for only large, obvious movement.
- Video without motion can be deleted sooner than the rest, per camera (`StillRetentionHours`), and the storage estimate
  counts it. Schema migration 3 adds the motion area, the hours, and `MotionWatched` on recordings.
- The storage estimate measures a camera that records only with motion over the last 24 hours, counting only video with
  motion, so short bursts of motion are not mistaken for a constant stream.
- Footage in the dashboard has the tabs Timeline, Events, Recordings, and Clips. Timeline shows every camera over the last
  hour, day, or week, as a mark per event coloured by review, or as a heatmap of motion lined up with the local clock;
  selecting a heatmap cell shows the motion in it. Events is a table, or motion as pictures, newest first. An event's
  window plays its video. The app's Events tab has the same views. New endpoint `GET /api/v1/events/heatmap`. The
  address `/dashboard/motion` leads to the matching view.
- The camera page in the dashboard and the app reads the camera itself: make, model, firmware, serial number, hardware
  version, network address, ONVIF services, the interfaces Wink can use, the text on its picture, and its clock, with a
  link to the camera's own web page (`WebUrl` on cameras). Wink changes the text over ONVIF, Hikvision ISAPI, the Dahua
  HTTP API, or Axis VAPIX, and sets the time zone of every camera to the one of the household, checking that the camera
  shows the right time. New settings `Cameras.TimeZone` and `Cameras.KeepClocksSet`, and new endpoints
  `GET/PUT /api/v1/cameras/{id}/device` and `POST /api/v1/cameras/clocks`.
- In the app, marking an event reviewed goes back to the list or timeline it was opened from.
- Connections to AI providers and command-line tools, stored for later features.
- One household: everyone who signs in can do everything. The first sign-in is `admin@wink` / `password`.
- Dashboard in 12 languages, with light and dark mode.
- Mobile app for iOS and Android, with the dashboard's live wall, camera preview, storage estimate, and public clip links.
  Not in the app stores yet: `src/Wink.Mobile/APP_STORE_SUBMISSION.md` is the submission checklist, with screenshots in
  `src/Wink.Mobile/store`.
- A demo server with four simulated cameras in `docker/demo`, for trying Wink without cameras and for app store review.
- The apps no longer ask which network the cameras are on while the camera search is turned off.
- Privacy policy in `PRIVACY.md`, linked from the mobile app.
- Runs in Docker with SQLite. Settings, database, video, and logs are in folders next to `compose.yaml`. Prometheus, Tempo, Loki,
  and Grafana are optional.
