<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/brand/logos/wink-logo-for-dark-background.png">
    <img src="assets/brand/logos/wink-logo-for-light-background.png" alt="Wink" width="420">
  </picture>
</p>

<p align="center"><strong>v0.3.0</strong> · Alpha · <a href="https://usewink.net">usewink.net</a> · <a href="https://apps.apple.com/us/app/wink-base-station/id6846924989">App Store</a> · <a href="LICENSE.md">MIT License</a> · <a href="https://discord.gg/tRAN8HgvK5">Discord</a></p>

Wink is a home security base station for PoE cameras. It runs on a computer you own, finds the cameras on your network,
records them all day, and lets you look back at any of them from a browser or a phone. Video stays on your computer.

> **Alpha (v0.3.0).** Settings and the API may change between versions. Do not rely on it as your only security system.

## What it does

- Finds ONVIF cameras on your network and shows their make and model when the camera gives them. You name them.
- Records all day, only on motion, or not at all, per camera. Video is deleted after 7 days unless you choose another time,
  and video without motion can go sooner, per camera.
- Shows any camera at any time of a recorded day, and saves a part of it as a clip that you can download or share with a
  public link.
- Notices motion in the parts of the picture you choose, and keeps a video of each event.
- Shows the events of every camera on a timeline or a heatmap of the last hour, day, or week, and motion as pictures,
  each playing its video and marked reviewed when you have seen it.
- Shows which cameras are online, and shows live video in the browser and in the mobile app.
- Tells your phone when a camera sees motion or goes offline: in the Wink app, in the ntfy app, or by a webhook to your own
  service.
- Has a REST API for everything the dashboard does.

Not included yet: arming and disarming, moving PTZ cameras, and two-way audio.

## Start

New to PoE cameras? [GETTING_STARTED.md](GETTING_STARTED.md) walks through everything: cameras, a PoE switch, cables, the
computer, installing Docker and Wink, and opening Wink to the internet. No cameras yet? [`docker/demo`](docker/demo/README.md)
runs Wink with four simulated cameras.

You need [Docker](https://docs.docker.com/get-docker/) with Compose 2. Wink runs only in Docker, and keeps its data in a
SQLite file.

The images are on Docker Hub (`jchristn77/wink-server` and `jchristn77/wink-dashboard`, for amd64 and arm64), and
`docker/compose.yaml` is the only file you need:

```bash
mkdir wink && cd wink
curl -fsSLO https://raw.githubusercontent.com/jchristn/Wink/main/docker/compose.yaml
docker compose up -d
```

1. Open the dashboard at the network address of the computer that runs Wink, for example `http://192.168.1.10:8801`. Wink
   learns from that address which network to search. `http://127.0.0.1:8801` works too, but tells Wink nothing.
2. Sign in as `admin@wink` with the password `password`.
3. Change the password. The dashboard reminds you until you do. Changing it signs you out everywhere.

Docker starts Wink again after a restart of the computer. To install a new version, run `docker compose pull` and
`docker compose up -d`, or `docker/update.sh` (`update.bat` on Windows) in the full `docker` folder.

## Cameras

### How Wink finds them

Every 60 seconds, Wink tries each address of your network and asks the devices that answer whether they are cameras. It
searches the network you open the dashboard on, taken as the 256 addresses around it, such as 192.168.1.0/24. You can also
enter networks yourself in the dashboard, in `wink.json` (`Discovery.Subnets`), or as `WINK_DISCOVERY_SUBNETS` in
`docker/.env`. Enter them if:

- you only open Wink as 127.0.0.1, by name, or through a VPN or reverse proxy,
- the cameras are on another network or VLAN than your computer. The router must let the Wink computer reach them.
- your network is larger than 256 addresses. One entry can be as large as a /20.

Wink searches only private addresses. It remembers the networks it learned in `docker/data/networks.json`, also after a restart.

Cameras also announce themselves by multicast, but Docker does not pass that on, which is why Wink tries the addresses. On
a Linux computer you can give Wink the host's network, so that it hears the announcements and knows the networks by itself.
See [`docker/compose.host.yaml`](docker/compose.host.yaml).

Docker Desktop (Windows and macOS) reaches the cameras through its own virtual machine. Trying addresses works there, host
networking does not help, and macOS may ask whether Docker may find devices on the local network. Allow it.

### Name them and sign in

A new camera appears on the Cameras page as new. Give it a name, and enter the user name and password that you set on the
camera itself. Wink then reads the video addresses from the camera and starts recording. Until you sign in, the camera is
listed but has no video.

Some cameras ship with ONVIF turned off, or need a separate ONVIF user. Look for it in the camera's own settings. A camera
without ONVIF can be added by the address of its stream, such as `rtsp://192.168.1.50:554/stream1`.

Wink stores the camera's address. Reserve the address in your router so that it does not change.

### Motion

Each camera has a motion area and a sensitivity, in the camera's Motion tab in the dashboard and in its settings in the app.
Paint the parts of the picture to watch, and leave out trees, a busy street, or a neighbour's door. Movement counts as a share
of the area you paint, so a smaller area makes movement in it count for more. A higher sensitivity notices smaller or farther
movement, and also more leaves, rain, and changes of light. Motion has to last about a second before Wink records an event.

### The name and time on the picture

Most cameras write a name and the time on their own video. The camera page in the dashboard and the app shows what the
camera says about itself, a link to its own web page, and what Wink can change on it:

- **Text on the picture.** Wink changes it over ONVIF, or over the manufacturer's interface: Hikvision ISAPI (also HiLook,
  Annke, LTS), the Dahua HTTP API (also Amcrest, Lorex, and older FLIR), or Axis VAPIX. These need the camera's own user
  name and password, so sign in to the camera in Wink first.
- **Clock.** Choose the time zone of the household on a camera page, or in Settings under Camera clocks. Wink sets every
  camera to it, tries the ways cameras write a time zone until the camera shows the right time, and puts back what it had
  when none works. It then checks the clocks every few hours. Cameras that set their clock from the network keep doing so.

When a camera allows neither, open its web page from the camera page and change it there.

### Keep video without motion for less time

Recording all day fills a disk fast. Under Keep video without motion, a camera can delete its video without motion after a
few hours or a day, and keep the minutes around each event for the full retention. Only video that motion detection watched
is deleted this way, and saved clips are never touched. The storage estimate on the Home page counts it.

## Look back, save, and delete

Choose a camera, a day, and a time to watch what was recorded. The newest minute is missing, because Wink writes video in
files of one minute. The video of an event does not wait for that: it starts 10 seconds before the motion, plays as soon as
the motion was recorded, and goes on while the rest is being recorded.

To keep something longer, save the range as a clip. Clips can be up to 60 minutes long and are kept for 30 days. They
can be renamed and downloaded as MP4. A clip may start a few seconds early, because video can only be cut at certain
pictures. To select a range, drag across the timeline, or press Select a part.

Share link saves the range as a clip and gives you a public link to it. Anyone with the link can watch and download the clip
without signing in, until you stop sharing it on the Clips page or the clip is deleted. People outside your home can open the
link only if the dashboard can be reached from the internet, for example with `docker/compose.https.yaml`.

You can delete the recordings of a camera, a period, or both. Clips made from them stay until you delete them too.

## Settings

Wink writes its settings to `docker/data/wink.json` on the first start. Most of them are also on the Settings page. These are
the ones for retention and storage:

```json
{
  "Media": {
    "StorageDirectory": "/app/media"
  },
  "Recording": {
    "RetentionHours": 168,
    "MaxStorageGigabytes": 0,
    "MinimumFreeGigabytes": 5
  },
  "Clips": {
    "RetentionDays": 30,
    "MaxMinutes": 60
  }
}
```

| Setting | Meaning |
|---|---|
| `Recording.RetentionHours` | Hours to keep recordings. 168 is 7 days. |
| `Recording.MaxStorageGigabytes` | Most space for recordings. The oldest are deleted first. 0 means no limit. |
| `Recording.MinimumFreeGigabytes` | Space to leave free on the disk. The oldest recordings are deleted to keep it. |
| `Recording.LowQuality` | Also record each camera's smaller stream, so recorded video plays on a slow connection. On by default. It usually adds less than a tenth to the space video takes, and is deleted with the main recording. |
| `Clips.RetentionDays` | Days to keep clips. 0 keeps them until you delete them. |
| `Media.StorageDirectory` | Folder for video inside the container. Normally left alone, see below. |

Change only the values you need and leave the rest of the file. Then restart the server:

```bash
cd docker
docker compose restart wink-server
```

If it does not come back, `docker compose logs wink-server` names the mistake in the file. (`docker/wink.json` is the
template that goes into the image. Changing it does nothing to a running Wink.)

### Put video on another disk

`/app/media` in the container is the folder `docker/media` on your computer. To use another folder, create `docker/.env`:

```bash
WINK_MEDIA_PATH=/mnt/cameras
```

Run `docker compose down`, move the contents of `docker/media` there, and run `docker compose up -d`. Give Wink a folder of its
own. `Media.StorageDirectory` must stay in `/app/media`: video in any other place in the container is lost when the container
is replaced.

On Linux, Wink runs as user 1000. If your user has another number (`id -u`), set `PUID` and `PGID` in `docker/.env` before the
first start. The other options are in [`docker/.env.example`](docker/.env.example).

### How much space

A camera that sends 4 Mbit/s and records all day uses about 43 GB a day, so about 300 GB for the 7 days that Wink keeps by
default. Four of those cameras need 1.2 TB. The camera's own settings decide the bit rate.

## AI connections

You can store connections to AI providers, with their addresses and keys, and to AI command-line tools. They are there
for later features. The one use today is optional and off: describing the picture of a motion event in a sentence
(`Analysis` in the settings). When it is on, the picture is sent to the connection you chose. The command-line tools are not in
the Wink image, so testing such a connection reports that the program was not found.

## Mobile app

The app for iPhone and iPad is on the App Store as [Wink Base Station](https://apps.apple.com/us/app/wink-base-station/id6846924989), free. The Android app is on its way to
Google Play; until then, build it from [`src/Wink.Mobile`](src/Wink.Mobile) as its [README](src/Wink.Mobile/README.md)
describes. On the sign-in screen, enter the address of the dashboard, such as `http://192.168.1.10:8801`.

## Alerts on your phone

When the driveway camera sees someone at 2:14 a.m., Wink can make your phone buzz with "Motion at Driveway". Tap the alert
and the Wink app opens that event, with the picture and the video loaded from your own Wink server. Wink can also tell you
when a camera goes offline and when it comes back. The alert goes out as soon as the event starts. It does not wait for the
picture or an AI description.

An iPhone does not let an app keep a connection open in the background, so an alert in the Wink app has to come through
Apple, and on Android through Google. Only the publisher of the app can send those, which is why the Wink app gets its
alerts through the Wink relay, a small service we run at `relay.usewink.net`. **The relay is off until you turn it on.** If
you would rather nothing leave your home but the alert itself, use ntfy or a webhook instead, which need no relay. Both are
described below.

### In the Wink app

1. In the dashboard, open **Settings**, then **Alerts**, and turn on the switch for the Wink relay. Before it turns on, the
   dashboard says what will leave your home and asks whether alerts may name the camera. Wink then registers with the relay.
2. On each phone, open the Wink app, then **More**, then **Alerts**, and turn on alerts. The phone asks once whether Wink may
   show notifications. The app never asks anywhere else.
3. Choose the cameras, and whether motion, a camera going offline, or both send an alert. Then **Send a test alert**. It
   takes the same path as a real one and should arrive within a few seconds.

Each phone keeps its own choices. **Quiet hours** hold alerts between two times, such as 22:00 to 07:00, in the time zone
of the household (`Cameras.TimeZone`), and **Pause alerts** stops them for an hour, eight hours, or until 07:00. A burst of
motion at one camera sends one alert, and the next comes two minutes later at the earliest (`Notifications.CooldownSeconds`).
The alert is in the language of the app, one of the 12 that Wink speaks.

The dashboard shows all of this under **Alerts**. **Phones** lists every phone that gets alerts, whose it is, its cameras,
its last alert, and whether it is receiving, paused, failing, or has a token that Apple or Google no longer accept, and lets
you change or remove any of them. **Recent alerts** lists what was sent, what was skipped, and why. Signing out of the app
removes the phone. A phone removed in the dashboard comes back the next time the app opens on it, unless notifications for
Wink are turned off in the phone's settings.

Alerts need a copy of the app built with them. An older copy has no Alerts screen until it is updated from the store. A copy
built with a personal Apple team, or run in a simulator, shows the screen but says that it cannot get alerts.

### ntfy and webhooks, without the relay

Under **Alerts**, then **Other ways**, Wink can send the same alerts to [ntfy](https://ntfy.sh), a free app for phones and
computers, or to any service of your own with a webhook. Neither uses the relay, and both work while it is off.

- **ntfy.** Pick a topic (the dashboard can make a random one), subscribe to it in the ntfy app, and Wink publishes each
  alert to it. ntfy can carry the event's picture. Anyone who knows a topic on `ntfy.sh` can read it, and the alert passes
  through ntfy.sh's servers, so keep the topic hard to guess, or point Wink at an ntfy server you run yourself.
- **Webhook.** Wink sends a signed `POST` with the event as JSON, for example to Home Assistant. The body and how to check
  the signature are in [REST_API.md](REST_API.md#webhooks).

Set `Notifications.PublicUrl` to the address where you open the dashboard, such as `https://wink.example.com`, and ntfy
alerts link to the event, and webhooks get a link to its picture.

### What leaves your home

With the relay on, an alert goes from your Wink server to the relay, then to Expo's push service, then to Apple or Google,
and then to the phone. Each of them sees the phone's push token, the text of the alert ("Motion at Driveway"), and the
IDs of the event and the camera. The relay also sees the address your server calls from, and the name and version it sends
when it registers. Nobody on that path sees pictures, video, recordings, your cameras' addresses or passwords, your account,
or your street address. To keep camera names out of it too, turn off **Camera names in alerts**, and alerts say "Motion
detected".

The relay keeps each phone's push token, encrypted, until the phone is removed or you tell the relay to forget your server.
It keeps a record of each push (which phone, and whether it arrived) for 7 days, and never the text. [PRIVACY.md](PRIVACY.md)
says the same for the apps, and the relay's code is in this repository, in `src/Wink.Relay.Core` and `src/Wink.Relay.Server`.

## Reach Wink from the internet

Everything goes through the dashboard: pages, the API, live video, and downloads. Only the dashboard needs to be reachable.
The server's own port, 8800, is open only on the computer that runs Wink. Never forward it.

### First, choose how

| | Good for | Open ports |
|---|---|---|
| **VPN** (recommended) | You and your family, on devices where you can install an app | None, or one for the VPN |
| **HTTPS with port forwarding** | Any browser, without an app | 80 and 443 |

Anyone on the internet can try to sign in to an address that is open to the internet, and everyone who signs in can see all
cameras and delete video. With a VPN, strangers do not even reach the sign-in page. If you can use one, do.

Whichever you choose, **change the default password first**. Use a long one that you use nowhere else.

Do not forward a port straight to 8801 without HTTPS. Besides sending your password in the clear, it makes video worse on
a phone: browsers open at most 6 connections to a plain HTTP address, which video and the rest of the page then share,
while over HTTPS they share one connection that carries everything at once.

### With a VPN

Many home routers have a VPN server built in (WireGuard or OpenVPN). Turn it on, add your phone or laptop, and open Wink at the
same address as at home, such as `http://192.168.1.10:8801`. [Tailscale](https://tailscale.com/download) does the same without
changes to the router: install it on the Wink computer and on your phone, and open `http://` followed by the Tailscale
address of the Wink computer and `:8801`. A VPN encrypts the traffic, so HTTPS is not needed.

### With HTTPS and port forwarding

Do not forward port 8801 itself. It is plain HTTP, so your password and video could be read on the way. Use
[`docker/compose.https.yaml`](docker/compose.https.yaml) instead, which adds [Caddy](https://caddyserver.com), a web server that
gets a free certificate and renews it.

1. **Keep the address of the Wink computer the same.** In the router, reserve its address (often called DHCP reservation or
   static lease), such as 192.168.1.10.

2. **Get a name.** Use a domain you own, or a free one from a dynamic DNS service. Point it at the public address of your home,
   which `curl -4 https://ifconfig.me` prints. Most home connections change address now and then, so set up dynamic DNS in the
   router or with the program of the DNS service.

3. **Forward two ports in the router.** The page is usually called Port forwarding, NAT, or Virtual server:

   | Outside port | Protocol | To | Inside port |
   |---|---|---|---|
   | 80 | TCP | 192.168.1.10 | 80 |
   | 443 | TCP | 192.168.1.10 | 443 |
   | 443 | UDP (optional, for HTTP/3) | 192.168.1.10 | 443 |

   Port 80 is used to get the certificate, and sends browsers on to HTTPS.

4. **Open the same ports in the firewall of the Wink computer**, see below.

5. **Turn on HTTPS.** Add this to `docker/.env`, with your own name. On Windows, separate the two files with `;` instead of `:`.

   ```bash
   WINK_DOMAIN=wink.example.com
   COMPOSE_FILE=compose.yaml:compose.https.yaml
   ```

   ```bash
   cd docker
   docker compose up -d
   docker compose logs -f wink-https     # "certificate obtained successfully" means that it works
   ```

6. **Try it** with Wi-Fi turned off on your phone: `https://wink.example.com`. At home, `http://192.168.1.10:8801` keeps working.

Keep the folder `docker/https`. It holds the certificate.

### Firewall on the Wink computer

**Linux, the normal setup.** Docker opens the ports of its containers itself, in front of `ufw` and `firewalld`. So ports 80, 443,
and 8801 are open without a rule, and **a `ufw deny` rule does not close them**. At home that is usually fine, because the
router blocks what you do not forward. To let only your own network reach 8801, for example on a computer with a public
address, add a rule to the chain that Docker keeps for this:

```bash
sudo iptables -I DOCKER-USER -p tcp -m conntrack --ctorigdstport 8801 --ctdir ORIGINAL ! -s 192.168.1.0/24 -j DROP
```

The rule is gone after a restart unless you save it, for example with the package `iptables-persistent`.

**Linux, with `compose.host.yaml`.** Here the firewall of the host does apply:

```bash
# ufw (Ubuntu, Debian)
sudo ufw allow from 192.168.1.0/24 to any port 8801 proto tcp

# firewalld (Fedora, RHEL)
sudo firewall-cmd --permanent --add-rich-rule='rule family=ipv4 source address=192.168.1.0/24 port port=8801 protocol=tcp accept'
sudo firewall-cmd --reload
```

Leave 8800 closed. `compose.https.yaml` does not work together with `compose.host.yaml`: run a web server for HTTPS on the host
and send it to `http://127.0.0.1:8801`.

**Windows.** In PowerShell, as administrator:

```powershell
New-NetFirewallRule -DisplayName "Wink" -Direction Inbound -Protocol TCP -LocalPort 80,443,8801 -Action Allow
```

**macOS.** When the firewall is on, allow incoming connections for Docker in System Settings, Network, Firewall.

### If it does not work

- **Works at home, not from outside:** compare the WAN address in the router with `curl -4 https://ifconfig.me`. If they differ,
  your provider shares one address between customers (CGNAT), and port forwarding cannot work. Ask for a public address, or use
  Tailscale.
- **No certificate:** the name must lead to your home and port 80 must be reachable. Some providers block port 80.
- **Works outside, not at home:** some routers do not lead you back to your own public address. Use the home address at home.
- **Cameras are no longer found:** a public name does not tell Wink which network to search. Open Wink once at its home address,
  or set `WINK_DISCOVERY_SUBNETS`.

Docker Desktop (Windows and macOS) hides where visitors come from. The audit log then shows Docker's own address, and the limit on
failed sign-ins counts everyone together, so a stranger who keeps guessing can also keep you out for a minute at a time. For
access from the internet without a VPN, a Linux computer is the better choice.

### Your own web server

With nginx, Traefik, or another proxy that you already have, send the name to `http://192.168.1.10:8801`. Pass the `Host` header
on, set `X-Forwarded-For`, turn off response buffering, and allow connections of an hour, for long videos. Add the address from
which the proxy reaches the dashboard to `WINK_TRUSTED_PROXIES` in `docker/.env`, after `wink-dashboard`, so that the limit on
failed sign-ins counts per visitor:

```bash
WINK_TRUSTED_PROXIES=wink-dashboard,192.168.1.5
```

## Security

- Change the default password before you do anything else. Until then, anyone on your network can sign in and watch.
- Everyone who can sign in can do everything: see all cameras, delete video, and change settings.
- Without `compose.https.yaml`, Wink uses plain HTTP. Anyone who can read your network traffic can read passwords. Do not
  forward ports 8800 or 8801 on your router. See [Reach Wink from the internet](#reach-wink-from-the-internet).
- A link to a video or picture works without a sign-in until it expires (4 hours by default). Do not share it.
- A shared clip link (Share link on Footage, Share on Clips) works without a sign-in for anyone who has it, and shows only that
  clip. It works until you stop sharing it on the Clips page or the clip is deleted.
- Camera passwords and AI keys are encrypted in the database. The key is in `wink.json`. Back up `docker/data` as a whole, with
  Wink stopped: without the key, you must enter every password again.
- While a camera records, its password is visible in the process list of the computer that runs Docker.
- Video files are not encrypted.

### The Wink relay

The relay is off by default, and while it is off Wink never contacts it. Anyone who can sign in can turn it on, because Wink
has no roles. When it is turned on, Wink registers with the relay and gets an access key and a secret key, which it keeps in
`wink.json` (`Notifications.Relay`). The API shows the secret key masked. Every request to the relay is signed with
HMAC-SHA256 over the request, the time, and a nonce used once, so the secret key itself never crosses the network, and a
request recorded on the way cannot be sent again.

Whoever has the secret key can act as your server at the relay: send alerts to your household's phones, and add or remove
phones there. The relay never lets one server reach another's phones. Keep `wink.json` as private as the rest of
`docker/data`. If it gets out, use **Forget this server at the relay** in Settings, then **Register again** for new keys.
Forgetting also deletes your phones at the relay, and registering again puts them back.

Push tokens are encrypted in Wink's database and at the relay, and neither ever returns one. The keys can also come from the
environment, as `WINK_RELAY_ACCESS_KEY` and `WINK_RELAY_SECRET_KEY`, and `WINK_RELAY_URL` points Wink at another relay. The
relay's API is in [RELAY_REST_API.md](RELAY_REST_API.md).

## Start over

`docker/factory/reset.sh` (`reset.bat` on Windows) deletes all video, clips, cameras, users, and logs after asking. It keeps
`wink.json`, unless you add `--settings`.

## Monitoring

Prometheus, Tempo, Loki, and Grafana are included but not started. Add `COMPOSE_PROFILES=telemetry` to `docker/.env` and run
`docker compose up -d` in the full `docker` folder. Grafana is then at http://127.0.0.1:3800 (`admin` / `admin`), only on that
computer.

## Layout

| Folder | Contents |
|---|---|
| `src/Wink.Core` | Models, database, ONVIF, ffmpeg, recording, clips, motion, and alerts |
| `src/Wink.Server` | REST server (C#, Watson) |
| `src/Wink.Mobile` | Mobile app (React Native, Expo) |
| `src/Wink.Relay.Core`, `src/Wink.Relay.Server` | The Wink relay, which carries alerts to the app. Run by the publisher only |
| `src/Test.*` | Tests (Touchstone) with console, xUnit, and NUnit hosts, for Wink and the relay |
| `sdk/csharp` | `Wink.Relay.Sdk`, the C# client of the relay, and its test harness |
| `dashboard` | Web dashboard (React, Vite) |
| `docker` | Compose files, update script, and factory reset |
| `docker/relay` | The relay's compose file, Caddy, monitoring, and the publisher's runbook |

## More

- [REST API](REST_API.md) and the [Postman collection](assets/postman/Wink.postman_collection.json)
- [Relay REST API](RELAY_REST_API.md), for clients of the Wink relay, and the [C# relay SDK](sdk/csharp/README.md)
- [Privacy policy](PRIVACY.md)
- [Testing](TESTING.md), including how to run Wink from source
- [Benchmarks](benchmarks/README.md) of the Wink relay, and how they are run ([BENCHMARKING.md](BENCHMARKING.md))
- [Dashboard development](dashboard/README.md)
- [Changelog](CHANGELOG.md)
- Website: [usewink.net](https://usewink.net)
- Questions: [Discord](https://discord.gg/tRAN8HgvK5)

## AOT support

Not supported, for the server, the relay, or the relay SDK. The server and the relay use reflection for JSON, settings, and
the OpenAPI document, and the SDK uses reflection for JSON. None of them is tested as a native AOT binary.

## License

Wink is available under the [MIT License](LICENSE.md).
