# Wink relay: publisher runbook

The Wink relay passes phone alerts from households' Wink servers to Expo's push service, which hands them to Apple and
Google. The publisher of the Wink app runs exactly one relay, at `relay.usewink.net`. Households never run it: their Wink
server talks to the publisher's relay when its owner turns the relay on.

This folder is everything the relay needs:

| File | What it is |
|---|---|
| `compose.yaml` | The stack: the relay, Caddy for HTTPS, and an optional `telemetry` profile. With `.env` beside it, it is enough on its own. |
| `.env.example` | Every secret and option. Copy to `.env`, fill in, `chmod 600 .env`. |
| `Caddyfile` | The Caddy configuration. `compose.yaml` carries the same text inline, so this copy is for reading and for people who prefer to mount it. Keep both identical. |
| `relay.json` | The first-start settings, also built into the image. The running relay uses `data/relay.json`. |
| `update.sh`, `update.bat` | Pull new images and recreate the stack. Keeps all data. |
| `factory/reset.sh`, `.bat` | Delete the database and logs. Destructive. |
| `otel-collector.yaml`, `prometheus.yaml`, `tempo.yaml`, `grafana/` | Monitoring, used only with the `telemetry` profile. |

## What the relay keeps, and what it never keeps

It keeps, in `data/relay.db`:

- Each registered Wink server: an ID, its access key, its secret encrypted with the relay's key, the last four characters
  of the secret, the name and version it sent (for example "Wink 0.1.0"), and the address it registered and last called from.
- Each phone's Expo push token, encrypted, with a hash for finding duplicates, its platform, and when it last got a push or
  last failed.
- One row per push: which server, which device, the outcome, Expo's ticket ID and reason, and how long it took. Kept for
  `Retention.PushRetentionDays` (7 by default).
- Audit records of registrations, rotations, admin calls, lockouts, and settings changes, for
  `Retention.AuditRetentionDays` (90 by default).

It never keeps the text of an alert, the event or camera IDs inside it, pictures, video, or camera names. The alert text is
not written to the database, the log, or a trace. Request capture is off (`RequestHistory.Enable` is `false`), because
captured bodies would hold push tokens and alert text.

## First install

### 1. The instance

In the AWS console, in the region nearest most users:

1. Launch an EC2 instance: **t4g.micro**, **Ubuntu Server 24.04 LTS (arm64)**, an 8 GB gp3 volume. Under Advanced details,
   set **Metadata version** to **V2 only (token required)**.
2. Give it a security group with these inbound rules, and nothing else:
   - TCP 443 from anywhere (IPv4 and IPv6): the relay.
   - TCP 80 from anywhere: Caddy's certificate challenge and the redirect to HTTPS.
   - TCP 22 from your own address only (`<your address>/32`): SSH.
3. Allocate an **Elastic IP** and associate it with the instance.
4. At the registrar that holds `usewink.net`, add an **A record** `relay` pointing at the Elastic IP, beside the GitHub
   Pages records of the website. Wait until `dig +short relay.usewink.net` prints the Elastic IP.
5. In CloudWatch, create a **billing alarm** at $15 a month and a **status check alarm** on the instance
   (`StatusCheckFailed`, 2 of 2 periods), both notifying the publisher by email through SNS.
6. In **Data Lifecycle Manager**, create a policy that snapshots the instance's volume **daily** and **keeps 7**. Tag the
   volume (for example `backup=wink-relay`) and target the policy at that tag.

### 2. The host

SSH in as `ubuntu`, then:

```bash
sudo apt-get update && sudo apt-get -y upgrade
sudo apt-get install -y ca-certificates curl unattended-upgrades
sudo dpkg-reconfigure -f noninteractive unattended-upgrades

# Docker Engine and the Compose plugin, from Docker's repository.
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null
sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

# A non-root user that owns the relay.
sudo adduser --disabled-password --gecos "" wink
sudo usermod -aG docker wink
sudo -iu wink
```

As `wink`:

```bash
mkdir -p ~/relay && cd ~/relay
curl -fsSLO https://raw.githubusercontent.com/jchristn/Wink/main/docker/relay/compose.yaml
curl -fsSL -o .env https://raw.githubusercontent.com/jchristn/Wink/main/docker/relay/.env.example
chmod 600 .env
mkdir -p data logs
```

For monitoring, download the rest of this folder too (`otel-collector.yaml`, `prometheus.yaml`, `tempo.yaml`, and
`grafana/`), or clone the repository and copy `docker/relay`.

### 3. Expo

The relay sends through Expo's push service with the token of a robot user, so that nobody else can push to a Wink phone
even with its push token.

1. On expo.dev, in the account that owns the Wink project, create a **robot user** with access to the project, and create
   an **access token** for it. Copy it once; Expo does not show it again.
2. In the project, under **Credentials** (push notifications), turn on **Enhanced security for push notifications**. From
   then on Expo refuses pushes without an access token.
3. Write down the robot user's name in the private ops notes. Never write the token anywhere but `.env`.

### 4. Secrets

Edit `~/relay/.env`:

```bash
openssl rand -base64 32     # WINK_RELAY_ENCRYPTION_KEY
openssl rand -base64 32     # WINK_RELAY_ADMIN_KEY
```

Set `RELAY_DOMAIN=relay.usewink.net`, the two keys, `WINK_RELAY_EXPO_ACCESS_TOKEN`, and, for monitoring,
`COMPOSE_PROFILES=telemetry` and `GF_SECURITY_ADMIN_PASSWORD`. Keep a copy of the encryption key in the private ops notes:
a restored database cannot be read without it.

### 5. Start

```bash
cd ~/relay
docker compose up -d
docker compose ps
curl -fsS https://relay.usewink.net/v1.0/api/health
```

The health check answers with `"Status": "Healthy"` and the version. Caddy gets its certificate on the first request; if
it cannot, `docker compose logs caddy` says why (usually DNS or port 80).

## Updates

```bash
cd ~/relay && ./update.sh
```

It pulls the images named in `compose.yaml`, recreates the stack, and lists the containers. Data, settings, and certificates
are kept. To move to a new version, change the image tag in `compose.yaml` first (download the new `compose.yaml`).

## Admin calls

The admin routes (`/api/v1/...`, `/v1.0/settings`, `/v1.0/restart`, `/v1.0/api/request-history`) are refused by Caddy from
the internet. Make them over SSH, straight to the relay inside its container, with the admin key from the environment:

```bash
cd ~/relay
relay() {
  docker compose exec -T wink-relay sh -c 'curl -fsS -H "x-api-key: $WINK_RELAY_ADMIN_KEY" -H "Content-Type: application/json" "$@"' curl "$@"
}

relay http://127.0.0.1:8900/api/v1/servers                                   # registered servers, newest first
relay "http://127.0.0.1:8900/api/v1/servers?search=Wink&active=true&maxResults=50"
relay http://127.0.0.1:8900/api/v1/servers/srv_...                           # one server, with its device counts
relay "http://127.0.0.1:8900/api/v1/pushes?serverId=srv_...&outcome=Failed"  # push outcomes, never alert text
relay http://127.0.0.1:8900/api/v1/audit                                     # audit records
relay http://127.0.0.1:8900/v1.0/settings                                    # settings, secrets masked
```

Every list answers one page (`maxResults` up to 1000) with `ContinuationToken`; pass it back as `continuationToken` for the
next page. Every use of the admin key is audited.

### Disable an abusive server

```bash
relay -X PUT http://127.0.0.1:8900/api/v1/servers/srv_... -d '{"Active":false,"DisabledReason":"Flooding pushes"}'
```

It stops working at once: its next request gets 401 with the reason `ServerDisabled`. Send `{"Active":true}` to allow it
again. To remove it and all its devices for good:

```bash
relay -X DELETE http://127.0.0.1:8900/api/v1/servers/srv_...
```

### Change limits

Limits (`Limits` in `data/relay.json`) apply live. Read the settings, change the value, and send the whole object back;
masked secrets sent back unchanged keep their values:

```bash
relay http://127.0.0.1:8900/v1.0/settings | python3 -c 'import json,sys; print(json.dumps(json.load(sys.stdin)["Settings"], indent=2))' > settings.json
# edit settings.json, then:
relay -X PUT --data-binary @- http://127.0.0.1:8900/v1.0/settings < settings.json
rm settings.json
```

## Rotating secrets

- **Admin key**: put a new value in `WINK_RELAY_ADMIN_KEY` in `.env`, then `docker compose up -d` (it recreates the relay
  with the new environment). The old key stops working at once.
- **Expo access token**: create a new token for the robot user on expo.dev, put it in `WINK_RELAY_EXPO_ACCESS_TOKEN`, run
  `docker compose up -d`, send a test alert from a Wink server, then revoke the old token on expo.dev.
- **Encryption key**: avoid it. Changing `WINK_RELAY_ENCRYPTION_KEY` makes every stored push token and server secret
  unreadable, so every Wink server must register again and every phone must register again with it. If the key leaked,
  rotate it and run a factory reset (below), then tell households to register again.
- **A Wink server's own secret**: the server rotates it with `POST /v1.0/servers/self/rotate`; the old secret keeps working
  for `Security.RotationGraceSeconds` (300 by default).

## Snapshots and restoring

Data Lifecycle Manager keeps 7 daily snapshots of the volume. To restore:

1. In EC2, create a volume from the chosen snapshot in the instance's availability zone.
2. `docker compose down` on the instance, stop the instance, detach the root volume, attach the restored volume as the root
   device (`/dev/sda1`), and start the instance. The Elastic IP stays with the instance.
3. `cd ~/relay && docker compose up -d`, then check the health URL.

To restore only the database, attach the restored volume as a second disk, mount it, `docker compose down`, copy
`relay.db` (and `relay.db-wal` if present) over `~/relay/data/`, and `docker compose up -d`. The encryption key in `.env`
must be the one the snapshot was taken with.

## Factory reset

```bash
cd ~/relay && ./factory/reset.sh            # asks you to type RESET; --settings also deletes data/relay.json
```

It deletes the database and logs (and the monitoring data), keeps `.env` and Caddy's certificates, and starts again.

## Monitoring

With `COMPOSE_PROFILES=telemetry` in `.env`, the collector, Prometheus, Tempo, and Grafana start too, every one listening on
127.0.0.1 only. From your own computer:

```bash
ssh -L 3000:127.0.0.1:3000 wink@relay.usewink.net
```

Then open http://127.0.0.1:3000 and sign in as `admin` with `GF_SECURITY_ADMIN_PASSWORD`. The "Wink relay" folder has three
dashboards:

- **Wink Relay Overview**: pushes by outcome, the share Expo accepted, servers and devices, rate limits, registrations, and
  sign-in outcomes.
- **Wink Relay HTTP**: requests by status and route, and latency.
- **Wink Relay Providers**: Expo send and receipt timing, Expo requests and receipts by outcome, and recent traces.

Metric labels never carry server, device, or household identifiers. Traces of `expo send` and `expo receipts` carry the
server ID and Expo's status, never alert text.

## Logs

```bash
docker compose logs -f wink-relay        # console
ls ~/relay/logs                          # relay.log files
```
