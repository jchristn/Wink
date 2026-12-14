# Wink demo server

A Wink server with four simulated cameras: a front door, a driveway, a backyard, and a garage. Use it to try Wink without
cameras, to make screenshots that do not show a real home, and to give app store reviewers a server to sign in to.

The cameras are drawings in [`art`](art) (edit the `.svg` files, then render them to `.png` at the same size). Each one is
sent as a live video stream by an ffmpeg container to an RTSP server, and Wink records it as it would record a real camera.
Something moves now and then, so the timeline shows motion events:

| Camera | Moves | Records |
|---|---|---|
| Front door | A person walks to the door every 2 minutes | All day |
| Driveway | A car drives past every 90 seconds | All day |
| Backyard | A cat crosses the lawn every 3 minutes | All day |
| Garage | Nothing | On motion only |

## Run it on this computer

```
cd docker/demo
docker compose up -d
./seed.sh
```

Open `http://127.0.0.1:8811` and sign in as `admin@wink` with the password `password`. The mobile app connects to
`http://<this computer's address>:8811`. `seed.sh` turns off the camera search and adds the cameras. Run it again at any
time: it puts back the cameras that someone deleted and leaves the others alone.

The demo uses ports 8810 (server, this computer only) and 8811 (dashboard), so it can run next to a real Wink.

## Run it for app store review

Reviewers sign in from outside your network, so the demo needs a domain name and HTTPS. Use a computer or a small rented
server that is not your home Wink: the reviewer can do everything that an owner can do.

1. Point a domain name, such as `demo.example.com`, at the server, and open ports 80 and 443 to it.
2. Copy this folder to the server. Next to `compose.yaml`, create `.env`:

   ```
   WINK_ADMIN_EMAIL=reviewer@example.com
   WINK_ADMIN_PASSWORD=<a long password>
   WINK_DOMAIN=demo.example.com
   COMPOSE_PROFILES=https
   ```

   The account is created on the first start only. To change it later, sign in and change it in the app or dashboard.
3. Run `docker compose up -d`, then `./seed.sh`.
4. Check it from a phone that is not on the same network: the app connects to `https://demo.example.com`, and the Live tab
   shows four cameras.
5. Give the store reviewers the address, email, and password (see
   [`src/Wink.Mobile/APP_STORE_SUBMISSION.md`](../../src/Wink.Mobile/APP_STORE_SUBMISSION.md)).

Video is kept for 7 days, as on every Wink. The four cameras record about 6 GB a day, so the server needs about 50 GB
of free disk space.

## Stop it

```
docker compose down
```

The `data`, `media`, and `logs` folders stay. Delete them to start again from nothing.
