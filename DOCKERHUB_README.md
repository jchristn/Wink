<p align="center"><img src="https://raw.githubusercontent.com/jchristn/Wink/main/assets/brand/logos/wink-logo-for-light-background.png" alt="Wink" width="280"></p>

Wink is a home security base station for PoE cameras. It finds the cameras on your network, records them, and lets you look
back at any of them from a browser or a phone. Video stays on your computer.

Website: [usewink.net](https://usewink.net). Source: [github.com/jchristn/Wink](https://github.com/jchristn/Wink).

This is an alpha release (v0.1.0). It has been tested with simulated cameras only, not with physical ones.

## Use it for

- Recording ONVIF and RTSP cameras all day or on motion, without a cloud subscription.
- Finding what happened at a certain time, and saving it as a clip.
- An alert on your phone when a camera sees motion or goes offline: in the Wink app, in the ntfy app, or by a signed
  webhook to your own service. Alerts in the Wink app go through the Wink relay, which is off until you turn it on in the
  dashboard, under Settings, then Alerts. It carries the alert text, never pictures or video. ntfy and webhooks do not use
  it.

## Images

| Image | Port | Contents |
|---|---|---|
| `jchristn77/wink-server` | 8800 | REST server, camera search, recorder, and motion detection |
| `jchristn77/wink-dashboard` | 8801 | Web dashboard. Also passes the API on port 8801 to the server. |
| `jchristn77/wink-relay` | 8900 | The Wink notification relay, which passes alerts on to Expo, Apple, and Google. Not for households. |

You need the first two. `jchristn77/wink-relay` is the service the publisher of the Wink app runs at `relay.usewink.net`.
Your Wink server talks to that one when you turn on alerts for the app, so you do not run it yourself. Its runbook is
[`docker/relay/README.md`](https://github.com/jchristn/Wink/blob/main/docker/relay/README.md).

## Start

Put [`compose.yaml`](https://raw.githubusercontent.com/jchristn/Wink/main/docker/compose.yaml) in an empty folder and run:

```bash
docker compose up -d
```

Open port 8801 at the network address of that computer, for example `http://192.168.1.10:8801`, so that Wink learns which
network to search. Sign in as `admin@wink` with the password `password`, and change it.

## Folders

| Path in `wink-server` | In the compose file | Contents |
|---|---|---|
| `/app/data` | `./data` | `wink.json` (settings and encryption key) and `wink.db`. Back up both. |
| `/app/media` | `./media`, or `WINK_MEDIA_PATH` | Recordings, clips, and pictures |
| `/app/logs` | `./logs` | Logs |

Recordings are kept for 7 days and clips for 30. Change `Recording.RetentionHours` and `Clips.RetentionDays` in
`data/wink.json`, then run `docker compose restart wink-server`. A 4 Mbit/s camera uses about 43 GB a day.

## Environment variables

Put these in a file named `.env` next to `compose.yaml`.

| Variable | Purpose |
|---|---|
| `WINK_MEDIA_PATH` | Folder on your computer for video. Read by Compose. |
| `PUID`, `PGID` | User and group that the server runs as and that own its files. Default 1000. |
| `WINK_DISCOVERY_SUBNETS` | Networks to search for cameras, such as `192.168.1.0/24,192.168.20.0/24` |
| `WINK_ADMIN_EMAIL`, `WINK_ADMIN_PASSWORD` | First sign-in, read only while there are no users |

The server also reads `WINK_ENCRYPTION_KEY`, in place of the key in `wink.json`. Add it to the `environment` of `wink-server`
to use it.

Wink uses plain HTTP. Do not open it to the internet without a VPN or an HTTPS reverse proxy.

Source, documentation, and issues: https://github.com/jchristn/Wink
