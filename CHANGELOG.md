# Changelog

All notable changes to Wink are recorded in this file. Wink follows [Semantic Versioning](https://semver.org).

## v0.1.0 (alpha, not released)

- Alerts. Motion, a camera going offline, and a camera coming back can send an alert to phones with the Wink app, to an
  ntfy topic, and to a webhook. Each phone and channel chooses its cameras and whether it wants motion or offline alerts;
  phones also have quiet hours in the household time zone and a pause. Alerts for the same camera and kind wait
  `Notifications.CooldownSeconds` (120 by default), are retried when the failure may pass, and are listed with their
  outcome under deliveries for `Notifications.DeliveryRetentionDays`. Phones get the text in their own language (12
  languages). Webhooks are signed: `X-Wink-Timestamp` holds the Unix time in seconds, and `X-Wink-Signature` the lowercase
  hexadecimal HMAC-SHA256, keyed with the channel secret, of the timestamp, a period, and the body. ntfy alerts can carry
  the event's picture. New settings block `Notifications` (with `PublicUrl` for links, and `Relay` for the Wink
  notification relay, which is not part of this build yet), the variables `WINK_RELAY_URL`, `WINK_RELAY_ACCESS_KEY`, and
  `WINK_RELAY_SECRET_KEY`, endpoints under `/api/v1/notifications`, schema migration 4, and the Grafana dashboard
  "Wink Alerts".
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
- Alerts in the dashboard, under Setup: Phones lists every phone that gets alerts in the Wink app, with its cameras, quiet
  hours, last alert, and whether it is receiving, paused, failing, or has an expired token, and edits each one (cameras,
  motion and offline alerts, quiet hours, a pause of an hour, eight hours, or until morning), sends a test alert, or
  removes it. Other ways adds ntfy topics and signed webhooks, with a sample of the body and of checking the signature.
  Recent alerts shows every alert sent and its outcome, and opens its event. Settings has an Alerts section with the
  Wink relay switch, which says what leaves the house before it turns on, and registers or forgets this server.
- Connections to AI providers and command-line tools, stored for later features.
- One household: everyone who signs in can do everything. The first sign-in is `admin@wink` / `password`.
- Dashboard in 12 languages, with light and dark mode.
- Mobile app for iOS and Android, with the dashboard's live wall, camera preview, storage estimate, and public clip links.
  Not in the app stores yet: `src/Wink.Mobile/APP_STORE_SUBMISSION.md` is the submission checklist, with screenshots in
  `src/Wink.Mobile/store`.
- Phone alerts in the app (More, then Alerts): the app asks for permission only there, registers this phone with an Expo
  push token in the app's language (again when the token or the language changes), and removes it at sign-out. Each phone
  chooses its cameras, motion and offline alerts, quiet hours, and a pause (1 hour, 8 hours, or until 07:00), and can send
  a test alert. A tapped alert opens its event, or Alerts for a test alert. The screen says when the household admin needs
  to turn on the relay, and when a build cannot get alerts. New native package `expo-notifications`; Android builds read
  `google-services.json` from the `GOOGLE_SERVICES_JSON` EAS file variable.
- A demo server with four simulated cameras in `docker/demo`, for trying Wink without cameras and for app store review.
- The apps no longer ask which network the cameras are on while the camera search is turned off.
- Privacy policy in `PRIVACY.md`, linked from the mobile app.
- Runs in Docker with SQLite. Settings, database, video, and logs are in folders next to `compose.yaml`. Prometheus, Tempo, Loki,
  and Grafana are optional.
- The Wink notification relay (`src/Wink.Relay.Server`, image `jchristn77/wink-relay`), run only by the publisher at
  `relay.usewink.net`, sends phone alerts through Expo's push service. A Wink server registers anonymously, signs every
  request with HMAC-SHA256, registers its phones' Expo push tokens (stored encrypted), and sends alerts whose title and
  body are never stored, logged, or traced. Limits per server, per device, and per registering address; lockout after
  repeated bad signatures; Expo receipts mark gone phones; admin routes for the publisher; Docker Compose with Caddy, a
  runbook, and three Grafana dashboards in `docker/relay`. The C# client `Wink.Relay.Sdk` is in `sdk/csharp`, with the
  signing scheme documented for other languages.
