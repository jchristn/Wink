<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/brand/logos/wink-logo-for-dark-background.png">
    <img src="assets/brand/logos/wink-logo-for-light-background.png" alt="Wink" width="420">
  </picture>
</p>

<p align="center"><strong>v0.1.0</strong> · Alpha · <a href="LICENSE.md">MIT License</a> · <a href="https://discord.gg/tRAN8HgvK5">Discord</a></p>

Wink is a home security base station for PoE cameras. It runs on a computer you own, records your cameras, tells you when
something moved, and lets you watch from a browser or a phone. Video stays on your computer.

> **Alpha (v0.1.0).** Settings and the API may change between versions. Wink has been tested with a simulated RTSP camera,
> and has not yet been tested with physical cameras. Do not rely on it as your only security system.

> **Work in progress.** Wink is being changed to a single household without tenants or roles, with automatic camera
> discovery, a timeline, and saved clips. Until that is finished, the server on this branch does not build, the dashboard and
> the mobile app still expect the old API, and the instructions below describe the earlier design.

## What it does

- Finds cameras on your network with ONVIF, or adds any RTSP, RTSPS, or HTTP stream by address.
- Records all the time, only on motion, or not at all, per camera, and deletes old video after the number of days you set.
- Detects motion and saves a picture for each event. It can describe the picture with an AI model, either on your own
  computer (Ollama) or from a cloud provider. This is off until you turn it on.
- Shows live video and recordings in the browser and in the mobile app.
- Has a REST API for everything the dashboard does.

Not included yet: arming and disarming, push notifications, moving PTZ cameras, and two-way audio.

## Start with Docker

You need Docker with Compose 2.

The images `jchristn77/wink-server:v0.1.0` and `jchristn77/wink-dashboard:v0.1.0` are not on Docker Hub yet, so build them first:

```bash
git clone https://github.com/jchristn/Wink.git
cd Wink
docker build -t jchristn77/wink-server:v0.1.0 -f src/Wink.Server/Dockerfile .
docker build -t jchristn77/wink-dashboard:v0.1.0 dashboard
cd docker
docker compose up -d
docker compose exec wink-server cat data/initial-admin.txt
```

The last command prints the first administrator's email address and password. Open http://127.0.0.1:8801, sign in, and
follow the setup steps on the home page. Click your name at the top to change the password, then delete the file:

```bash
docker compose exec wink-server rm data/initial-admin.txt
```

To choose the first sign-in yourself, set `WINK_ADMIN_EMAIL` and `WINK_ADMIN_PASSWORD` in `docker/.env` before the first
start.

This also starts Prometheus, Tempo, Loki, and Grafana (http://127.0.0.1:3800, `admin` / `admin`). To run only Wink, use
`docker compose up -d wink-dashboard`.

Automatic camera discovery does not work from inside Docker, because it uses multicast. Add cameras by address, or run the
server directly.

## Run from source

You need the .NET 10 SDK, Node 24, and [ffmpeg](https://ffmpeg.org) on the `PATH`.

```bash
dotnet run --project src/Wink.Server       # http://127.0.0.1:8800

cd dashboard
npm ci
npm run dev                                # http://127.0.0.1:8801
```

The server writes `wink.json`, `data/`, `media/`, and `logs/` in the folder where you start it. The first password is in
`data/initial-admin.txt`.

## Mobile app

The iPhone, iPad, and Android app is in [`src/Wink.Mobile`](src/Wink.Mobile). It shows live video, events, and recordings.
It is not in the app stores yet. See its [README](src/Wink.Mobile/README.md) to build it.

A phone must be able to reach the server. From source, set `Rest.Hostname` to `*` in `wink.json` and restart. The Docker
setup already listens on your network.

## Security

- Wink serves plain HTTP. On your home network, anyone who can read the traffic can read passwords. To use Wink from outside,
  connect through a VPN, or put it behind a reverse proxy with HTTPS. Do not forward port 8800 on your router.
- Camera passwords are encrypted in the database. The key is in `wink.json`, or in `WINK_ENCRYPTION_KEY`. Back up the key with
  the database: without it, you must enter every camera password again.
- On the server itself, camera passwords are visible in the process list while ffmpeg runs. Do not share the computer with
  people you do not trust.
- With a cloud AI provider turned on, a picture of each motion event is sent to that provider.

## Storage

Recordings use most of the space. A 4 Mbit/s camera that records all the time uses about 43 GB a day. Wink removes:

- recordings older than the camera's retention (14 days by default),
- the oldest recordings above `Recording.MaxStorageGigabytes`, when you set it,
- the oldest recordings when the disk has less than `Recording.MinimumFreeGigabytes` free (5 GB by default).

Recordings that you protect are never removed automatically.

## Layout

| Folder | Contents |
|---|---|
| `src/Wink.Core` | Models, databases (SQLite, MySQL, PostgreSQL, SQL Server), ONVIF, ffmpeg, recording, and motion |
| `src/Wink.Server` | REST server (C#, Watson) |
| `src/Wink.Mobile` | Mobile app (React Native, Expo) |
| `src/Test.*` | Tests (Touchstone) with console, xUnit, and NUnit hosts |
| `dashboard` | Web dashboard (React, Vite) |
| `docker` | Compose stack, update script, and factory reset |

## More

- [REST API](REST_API.md) and the [Postman collection](assets/postman/Wink.postman_collection.json)
- [Testing](TESTING.md)
- [Dashboard development](dashboard/README.md)
- [Changelog](CHANGELOG.md)

## AOT support

Not supported. The server uses reflection for JSON, settings, and the OpenAPI document.

## License

Wink is available under the [MIT License](LICENSE.md).
