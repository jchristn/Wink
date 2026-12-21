# Getting started with Wink

This guide takes you from an empty box to cameras that record all day and that you can watch from home and, if you want,
from anywhere. It takes about an hour, most of it running cables. The [README](README.md) has the details behind each step.

> Wink is alpha software (v0.3.0). Do not rely on it as your only security system yet.

## 1. What you need

### Cameras

- **PoE IP cameras with ONVIF.** Most cameras from Reolink, Amcrest, Hikvision, Dahua, Axis, Hanwha, FLIR/Lorex, and
  Uniview have it. Look for "ONVIF Profile S" in the specifications. Wink finds these cameras by itself.
- A camera without ONVIF also works if it has an RTSP or HTTP stream address, such as `rtsp://192.168.1.50:554/stream1`. You
  then enter that address yourself.
- **H.264 video** plays in every browser. H.265 (HEVC) records fine but does not play in every browser, so set the camera to
  H.264 if it offers both.
- Cameras that work only with their own cloud app (most battery and Wi-Fi cameras, baby monitors, doorbells sold with a
  subscription) cannot be added.

### A PoE switch

PoE (Power over Ethernet) sends power and network over one cable, so each camera needs only one cable and no power outlet.

- **One PoE port per camera**, plus one normal port for the cable to your router.
- **Enough power for all cameras together.** The switch's specifications give a "PoE budget" in watts. Add up the power of
  your cameras (on their specification sheet) and keep 20% spare:

  | Camera | Usually needs | PoE standard |
  |---|---|---|
  | Fixed bullet or dome camera | 4 to 8 W, up to 12 W at night with infrared on | 802.3af (PoE) |
  | Camera with a heater, spotlight, or zoom | 13 to 25 W | 802.3at (PoE+) |
  | PTZ camera (pan, tilt, zoom) | 25 to 60 W | 802.3at or 802.3bt (PoE++) |

  Example: 4 dome cameras at 8 W each need 32 W, so a switch with a budget of 60 W or more is comfortable.
- An unmanaged switch is enough. A managed switch lets you put the cameras on a VLAN of their own, see
  [Optional: a separate camera network](#optional-a-separate-camera-network).
- If you already have an NVR with PoE ports, it is not a switch: the cameras behind it are usually not reachable from the
  rest of the network. Use a PoE switch instead.

### Cables

- Cat5e or Cat6 Ethernet cable, at most **100 m (328 ft)** from switch to camera. Longer runs need a PoE extender.
- Use cable rated for outdoor use (UV resistant, "direct burial" if it goes in the ground) where it runs outside, and seal
  the connector at the camera against water.

### A computer that runs all the time

Wink copies the video as the camera sends it and does not convert it, so it needs little processing power.

- **Any 64-bit computer** that runs Docker: a mini PC, an old laptop or desktop, a NAS that runs Docker, or a Raspberry Pi 5
  (amd64 and arm64 are both supported). Linux is the best choice. Windows and macOS work with Docker Desktop.
- **4 GB of memory** is enough for a few cameras. Add 1 GB for every 8 cameras or so.
- **Disk space** decides how many days of video you keep. One camera at 4 Mbit/s uses about 43 GB a day. Wink keeps 7 days
  by default:

  | Cameras at 4 Mbit/s | 7 days | 30 days |
  |---|---|---|
  | 2 | 600 GB | 2.6 TB |
  | 4 | 1.2 TB | 5.2 TB |
  | 8 | 2.4 TB | 10.4 TB |

  A hard disk made for video recording or a NAS (such as WD Purple or Seagate SkyHawk) lasts longest under constant
  writing. The Storage card on the dashboard's home page estimates what your own cameras need once they record.
- **A wired connection** to the same switch or router as the cameras. Wi-Fi is too slow and unreliable for several video
  streams.
- Optional, but recommended: a **UPS** (battery backup) for the computer, the PoE switch, and the router, so that a power cut
  does not end the recording at the moment it matters.

### Your router

- It must let you **reserve addresses** (often called DHCP reservation or static lease), so that the cameras and the Wink
  computer keep the same address.
- For access from outside your home, see [step 9](#9-reach-wink-from-outside-your-home).

## 2. Connect everything

```
Internet ── Router ── PoE switch ─┬─ Camera 1
                        │         ├─ Camera 2
                        │         └─ Camera 3
                        └──────────── Wink computer (or on a normal port of the PoE switch)
```

1. Connect a normal (uplink) port of the PoE switch to your router.
2. Plug each camera into a PoE port. Its lights come on within a minute.
3. Connect the Wink computer to the router or to the switch with a cable.
4. In the router, find the cameras in the list of connected devices and **reserve their addresses**. Reserve one for the
   Wink computer too.

## 3. Prepare the cameras

Do this once for each camera, in its own web page (open its address in a browser) or its app:

1. **Set a strong password** for the admin user. Never leave the factory password.
2. **Turn on ONVIF** if it is a separate setting. Some cameras need a separate ONVIF user: create one, and use it in Wink.
3. Set the main stream to **H.264**, the resolution you want, and 15 to 20 frames per second. A bit rate of 2 to 6 Mbit/s is
   usual. A lower bit rate means more days fit on the disk.
4. Set the camera's clock to update from the internet (NTP), so that the times of recordings are right.
5. Optional: turn off the camera's own cloud service and its UPnP, if you will only use it with Wink.

## 4. Install Docker

**Linux** (Ubuntu, Debian, Fedora, and others):

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker $USER      # use Docker without sudo; sign out and in again afterwards
docker compose version             # must print version 2 or later
```

**Windows and macOS:** install [Docker Desktop](https://docs.docker.com/get-docker/) and start it. Turn on "Start Docker
Desktop when you sign in" in its settings, so that Wink comes back after a restart. On macOS, allow Docker to find devices on
the local network when it asks.

## 5. Install Wink

Make a folder for Wink, on the disk where the video should go, and start it:

```bash
mkdir wink && cd wink
curl -fsSLO https://raw.githubusercontent.com/jchristn/Wink/main/docker/compose.yaml
docker compose up -d
```

Docker downloads the images and starts two containers. Check that both are `healthy` after a minute:

```bash
docker compose ps
```

Wink now keeps everything in this folder: `data` (settings and database), `media` (video and pictures), and `logs`.
Docker starts Wink again after the computer restarts.

**Video on another disk.** To keep the video somewhere else, create a file named `.env` next to `compose.yaml` before the
first start:

```bash
WINK_MEDIA_PATH=/mnt/cameras
```

On Linux, Wink runs as user 1000. If `id -u` prints another number, add `PUID` and `PGID` with your numbers to `.env` too.
All options are in [`docker/.env.example`](docker/.env.example).

## 6. Sign in and add the cameras

1. On a computer or phone at home, open the dashboard at the **network address** of the Wink computer, for example
   `http://192.168.1.10:8801`. Wink learns from that address which network to search for cameras.
2. Sign in as `admin@wink` with the password `password`.
3. **Change the password at once:** click your name at the top, then Change password.
4. Open **Cameras**. Within a minute or two the cameras appear as new, with a **Set up** button. Set up shows the camera's
   live video, so you can tell which one it is. Give it a name, enter the user name and password from step 3, and save. Wink
   reads the stream addresses from the camera and starts recording.
5. A camera that does not appear: check that ONVIF is on, or add it by hand with its stream address. If the cameras are on
   another network than the Wink computer, enter that network under Cameras (for example `192.168.20.0/24`).

## 7. Check that it works

- **Home** shows the cameras online and, after a few minutes, the Storage card shows how fast video arrives and whether
  the disk is big enough for the days you want to keep.
- **Live** shows every camera at once. Full screen turns it into a camera wall.
- **Footage** shows a day of one camera. Video appears there a minute after it was recorded. Drag across the timeline to
  select a part, then save it as a clip, download it, or share it with a link.
- How long video and clips are kept is under **Settings**. If the disk is too small for the time you chose, Wink deletes
  the oldest video first, so the disk never fills up.

## 8. Get alerts on your phone

Install the Wink app: on iPhone and iPad it is [Wink Base Station](https://apps.apple.com/us/app/wink-base-station/id6846924989)
on the App Store, free. The Android app is coming to Google Play. Sign in with the address you open the dashboard at, such as
`http://192.168.1.10:8801`. At home that is all it needs. Away from home, the app needs step 9.

For alerts in the app, Wink needs the Wink relay, a service run by the makers of the app that passes each alert on to Apple
or Google. It is off until you turn it on:

1. In the dashboard, open **Settings**, then **Alerts**, and turn on the Wink relay. Read what it says leaves your home: the
   text of each alert, such as "Motion at Driveway", and the phone's push address. Pictures and video never do. If you would
   rather the alert not name the camera, turn that off in the same window.
2. In the app, open **More**, then **Alerts**, and tap **Turn on alerts**. Allow notifications when the phone asks.
3. Choose the cameras, and set quiet hours if you do not want alerts at night. Tap **Send a test alert**. It should arrive
   within a few seconds.

Do steps 2 and 3 on every phone that should get alerts. In the dashboard, **Alerts** lists them all.

Alerts reach the phone wherever it is. Tapping one opens the event in the app, and to load its picture and video away from
home, the app has to reach Wink, which is step 9.

Prefer that nothing goes through the relay? Leave it off, and under **Alerts**, then **Other ways**, send alerts to the free
[ntfy](https://ntfy.sh) app or to a service of your own instead. The [README](README.md#alerts-on-your-phone) has the details.

## 9. Reach Wink from outside your home

At home, everything works without changes to the router. To watch from anywhere, or to send someone a shared clip, Wink has
to be reachable from the internet. There are two ways:

| | Good for | Changes to the router |
|---|---|---|
| **VPN** (recommended) | You and your family, on devices where you can install an app | None, or one port for the VPN |
| **HTTPS with port forwarding** | Any browser without an app, and shared clip links that anyone can open | Forward ports 80 and 443 |

Anyone on the internet can try to sign in to an address that is open to the internet. With a VPN, strangers do not even
reach the sign-in page. Whichever you choose, change the default password first, and use a long one.

**Never forward port 8800 or 8801.** 8800 is the server's own port and 8801 is plain HTTP, so passwords and video would cross
the internet unencrypted.

### Option A: a VPN

The easiest is [Tailscale](https://tailscale.com/download): install it on the Wink computer and on your phone, sign in to the
same account on both, and open `http://<Tailscale address of the Wink computer>:8801`. Nothing changes on the router.

Many routers also have a WireGuard or OpenVPN server built in. Turn it on, add your phone, and open Wink at its home address,
such as `http://192.168.1.10:8801`, while the VPN is connected.

Shared clip links work for people who are on your VPN. For links that anyone can open, use option B.

### Option B: HTTPS and a hole in the firewall

This opens Wink to the internet through [Caddy](https://caddyserver.com), a web server that gets a free HTTPS certificate and
renews it. You need the full `docker` folder of the repository, or at least
[`compose.https.yaml`](docker/compose.https.yaml) next to `compose.yaml`.

1. **Check that your home has a public address.** Compare the WAN or internet address on the router's status page with what
   `curl -4 https://ifconfig.me` prints. If they differ, your provider shares one address between customers (CGNAT) and
   port forwarding cannot work: ask the provider for a public address, or use option A.

2. **Get a name for your home.** Use a domain you own, or a free one from a dynamic DNS service (many routers have one built
   in, such as DuckDNS, No-IP, or the router maker's own). Point it at the public address, and keep it up to date with the
   router's dynamic DNS setting, because most home addresses change now and then.

3. **Forward the ports in the router** ("punch the hole"). The page is usually called Port forwarding, NAT, Virtual server, or
   Applications. Send these to the reserved address of the Wink computer:

   | Outside port | Protocol | To | Inside port |
   |---|---|---|---|
   | 80 | TCP | 192.168.1.10 | 80 |
   | 443 | TCP | 192.168.1.10 | 443 |
   | 443 | UDP (optional, for HTTP/3) | 192.168.1.10 | 443 |

   Port 80 is needed to get the certificate and sends browsers on to HTTPS. Forward nothing else.

4. **Open the same ports on the Wink computer, if it has a firewall:**

   - **Linux:** Docker opens the ports of its containers itself, in front of `ufw` and `firewalld`, so normally there is
     nothing to do. Note that a `ufw deny` rule does **not** close a Docker port. See the README, "Firewall on the Wink
     computer", to limit a port to your home network.
   - **Windows** (PowerShell as administrator):

     ```powershell
     New-NetFirewallRule -DisplayName "Wink HTTPS" -Direction Inbound -Protocol TCP -LocalPort 80,443 -Action Allow
     ```

   - **macOS:** if the firewall is on, allow incoming connections for Docker in System Settings, Network, Firewall.

5. **Turn on HTTPS.** Add this to `.env` next to `compose.yaml`, with your own name. On Windows, separate the two files with
   `;` instead of `:`.

   ```bash
   WINK_DOMAIN=wink.example.com
   COMPOSE_FILE=compose.yaml:compose.https.yaml
   ```

   ```bash
   docker compose up -d
   docker compose logs -f wink-https     # "certificate obtained successfully" means that it works
   ```

6. **Test from outside:** turn off Wi-Fi on your phone and open `https://wink.example.com`. At home,
   `http://192.168.1.10:8801` keeps working. Shared clip links now use the address you opened the dashboard on, so open it at
   `https://wink.example.com` before you share a clip with someone outside.

Keep the folder `https` next to `compose.yaml`: it holds the certificate.

**If it does not work:** no certificate usually means the name does not lead to your home yet or port 80 is blocked (some
providers block it). Works outside but not at home: some routers cannot lead you back to your own public address, so use
the home address at home. More in the README, "If it does not work".

## 10. Keep it running

- **Update:** in the Wink folder, run `docker compose pull` and then `docker compose up -d`. Settings, video, and the database
  stay.
- **Back up** the `data` folder, with Wink stopped (`docker compose stop`, copy, `docker compose start`). It holds the settings,
  the database, and the key that encrypts the camera passwords. Without it, you set up every camera again. Video is usually
  not worth backing up: it is deleted after its days are up anyway.
- **Check now and then** that every camera shows online on Home, and that the Storage card still says the disk is big enough.

## Optional: a separate camera network

Cameras are small computers that rarely get updates. With a managed PoE switch and a router that supports VLANs, you can put
them on a network of their own:

1. Make a camera VLAN (for example `192.168.20.0/24`) and put the cameras' switch ports in it.
2. In the router, block the camera VLAN from the internet and from your other devices, but let the Wink computer reach it.
3. Tell Wink to search that network: under Cameras, or as `WINK_DISCOVERY_SUBNETS=192.168.20.0/24` in `.env`.

The cameras then cannot send video to their maker's cloud or be reached from your other devices, and Wink still records them.
