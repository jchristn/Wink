# Changelog

All notable changes to Wink are recorded in this file. Wink follows [Semantic Versioning](https://semver.org).

## v0.1.0 (alpha, not released)

- Finds ONVIF cameras on the network, reads their make and model, and shows which are online.
- Records all day or on motion, and deletes recordings after `Recording.RetentionHours` (7 days by default).
- Playback of any camera at any recorded time, saved clips with their own retention, downloads, and deleting video by camera
  and period.
- Drag across the timeline to select a part of the day, and share it as a public link that anyone can watch and download
  without signing in, until it is no longer shared.
- Motion events with pictures, and optional AI descriptions.
- Connections to AI providers and command-line tools, stored for later features.
- One household: everyone who signs in can do everything. The first sign-in is `admin@wink` / `password`.
- Dashboard in 12 languages, with light and dark mode.
- Mobile app for iOS and Android, with the dashboard's live wall, camera preview, storage estimate, and public clip links.
  Not in the app stores yet.
- Runs in Docker with SQLite. Settings, database, video, and logs are in folders next to `compose.yaml`. Prometheus, Tempo, Loki,
  and Grafana are optional.
