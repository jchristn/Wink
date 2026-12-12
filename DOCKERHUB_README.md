<p align="center"><img src="https://raw.githubusercontent.com/jchristn/Wink/main/assets/brand/logos/wink-logo-for-light-background.png" alt="Wink" width="280"></p>

Wink is a home security base station for PoE cameras. It records your cameras, notices motion, and lets you watch from a
browser or a phone. Video stays on your computer. This is an alpha release (v0.1.0).

## Use it for

- Recording RTSP cameras all the time or on motion, without a cloud subscription.
- Watching live video and recordings in the browser.

## Images

| Image | Port | Contents |
|---|---|---|
| `jchristn77/wink-server` | 8800 | REST server, recorder, and motion detection |
| `jchristn77/wink-dashboard` | 8801 | Web dashboard |

The browser talks to both, so both ports must be reachable from your computer.

## Start

```bash
git clone https://github.com/jchristn/Wink.git
cd Wink/docker
docker compose up -d
docker compose exec wink-server cat data/initial-admin.txt
```

Open http://127.0.0.1:8801 and sign in with the password that the last command printed.

## Volumes

| Path in `wink-server` | Contents |
|---|---|
| `/app/data` | Settings, encryption key, and database. Back this up. |
| `/app/media` | Recordings and pictures |
| `/app/logs` | Logs |

## Environment variables

| Variable | Purpose |
|---|---|
| `WINK_ADMIN_EMAIL`, `WINK_ADMIN_PASSWORD` | First administrator, read only on the first start |
| `WINK_ENCRYPTION_KEY` | Key for stored camera passwords, in place of the one in the settings file |
| `WINK_DATABASE_PASSWORD` | Password for MySQL, PostgreSQL, or SQL Server |
| `WINK_ANALYSIS_API_KEY` | Key for the AI provider, when descriptions are on |

Camera discovery uses multicast and does not work from inside Docker. Add cameras by address.

Wink serves plain HTTP. Do not expose it to the internet without a VPN or an HTTPS reverse proxy.

Source, documentation, and issues: https://github.com/jchristn/Wink
