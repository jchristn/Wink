# Testing

## Run from source

For development only. You need the .NET 10 SDK, Node 24, and [ffmpeg](https://ffmpeg.org) on the `PATH`.

```bash
dotnet run --project src/Wink.Server       # http://127.0.0.1:8800

cd dashboard
npm ci
npm run dev                                # http://127.0.0.1:8801
```

The server writes `wink.json`, `data/`, `media/`, and `logs/` in the folder where you start it. It listens only on this computer
until you set `Rest.Hostname` to `*` in `wink.json`.

## The relay

The Wink relay runs on its own, on port 8900:

```bash
WINK_RELAY_ADMIN_KEY=local-admin-key dotnet run --project src/Wink.Relay.Server -- --settings data/relay.json
curl -fsS http://127.0.0.1:8900/v1.0/api/health
```

It reads its settings from the file named by `--settings`, else from `WINK_RELAY_SETTINGS_FILE`, else from `relay.json` in
the folder where you start it. When the file is missing, the relay writes one with the defaults and a new encryption key, so
keep it in an ignored folder such as `data/`, as above. The database goes to `data/relay.db` and the log to `logs/`. It
listens on `127.0.0.1` only. Without an admin key (`Security.AdminKey` or `WINK_RELAY_ADMIN_KEY`), the admin routes are off.

The relay sends pushes to `Expo.BaseUrl`, which is the real `https://exp.host` unless you change it, and a push token that
belongs to a real phone makes that phone buzz. Without `Expo.AccessToken` (or `WINK_RELAY_EXPO_ACCESS_TOKEN`), Expo takes
pushes only for projects that do not require a token. [RELAY_REST_API.md](RELAY_REST_API.md) has the routes and how to sign
a request. To point a Wink server at this relay, set `WINK_RELAY_URL=http://127.0.0.1:8900`. Plain HTTP is accepted only for
`127.0.0.1`.

## Server

The cases are in `src/Test.Shared` and run in three hosts. They need ffmpeg on the `PATH`.

```bash
dotnet run --project src/Test.Automated -c Release
dotnet test src/Test.Xunit3 -c Release
dotnet test src/Test.Nunit -c Release
```

The same hosts run the relay's suites after Wink's. The suites start real servers on free ports with a temporary folder,
and use small fakes in `src/Test.Shared` instead of the outside world:

| Fake | Stands in for |
|---|---|
| `FakeCamera`, `FakeNetworkCamera` | An ONVIF camera |
| `FakeExpoPush` | Expo's push service, for the relay. The push token decides the answer: `Gone` in it gives `DeviceNotRegistered`, `Rate` gives `MessageRateExceeded`, `Creds` gives `InvalidCredentials`, and `Late` gives an ok ticket whose receipt says the phone is gone. |
| `FakeNtfy` | An ntfy server, which refuses a request without the access token it was given |
| `FakeWebhook` | A webhook receiver that checks the signature as REST_API.md says to |
| `RelayFixture` | Not a fake: the real relay, in the same process, on a free `127.0.0.1` port, with its own database and `FakeExpoPush` |

With `RelayFixture`, a Wink test talks to the real relay rather than to a fake one, so the relay's API is tested from both
sides. The suites use SQLite unless you name other databases:

```bash
docker run -d -p 127.0.0.1:5432:5432 -e POSTGRES_PASSWORD=Wink_Test_1 postgres:17.6
WINK_TEST_DATABASES=Postgresql dotnet run --project src/Test.Automated -c Release
```

| Variable | Default |
|---|---|
| `WINK_TEST_DATABASES` | None. Any of `Mysql,Postgresql,SqlServer` |
| `WINK_TEST_DB_HOST` | `127.0.0.1` |
| `WINK_TEST_DB_PASSWORD` | `Wink_Test_1` |
| `WINK_TEST_MYSQL_PORT`, `WINK_TEST_POSTGRESQL_PORT`, `WINK_TEST_SQLSERVER_PORT` | `3306`, `5432`, `1433` |

## Relay SDK

The C# relay client in `sdk/csharp` has its own harness. It starts a relay in the same process, with `FakeExpoPush`, and
calls every method of the client, including signing, paging with `skip` and with a continuation token, errors, and rotation:

```bash
dotnet run --project sdk/csharp/Wink.Relay.Sdk.Test -c Release
```

## Relay benchmark

`src/Test.Relay.Benchmark` measures the relay image against a stand-in for Expo, for correct delivery under load and when
Expo is slow or down. [BENCHMARKING.md](BENCHMARKING.md) says how to run it and how to read the results.

## A camera without a camera

MediaMTX and ffmpeg make an RTSP stream that you can add to Wink as `rtsp://127.0.0.1:8554/cam`:

```bash
docker run -d --name rtsp -p 127.0.0.1:8554:8554 bluenviron/mediamtx
ffmpeg -re -f lavfi -i testsrc2=size=1280x720:rate=15 -c:v libx264 -preset ultrafast -tune zerolatency -g 15 \
  -pix_fmt yuv420p -f rtsp -rtsp_transport tcp rtsp://127.0.0.1:8554/cam
```

## Docker

Build the images under the names in `docker/compose.yaml`. Compose then uses them without pulling.

```bash
docker build -t jchristn77/wink-server:v0.2.0 -f src/Wink.Server/Dockerfile .
docker build -t jchristn77/wink-dashboard:v0.2.0 dashboard
docker build -t jchristn77/wink-relay:v0.2.0 -f src/Wink.Relay.Server/Dockerfile .
cd docker
docker compose up -d --pull never --wait
curl -fsS http://127.0.0.1:8801/v1.0/api/health      # through nginx to the server
```

To publish, build both images on the cloud builder for amd64 and arm64, push the tag and `latest` to Docker Hub, and
pull them back:

```bash
./build-all.sh v0.2.0          # or build-all.bat on Windows; build-server, build-dashboard, and build-relay build one image
```

Check the scripts and files with `shellcheck docker/*.sh docker/factory/*.sh src/Wink.Server/docker-entrypoint.sh`, `actionlint`,
and `docker compose -f compose.yaml -f compose.host.yaml config -q`.

## Dashboard

```bash
cd dashboard
npm run lint        # ESLint, missing or unused translations, and text that is not translated
npm run typecheck   # the code shared with the mobile app
npm test
npm run build
```

## Mobile app

```bash
cd src/Wink.Mobile
npm run typecheck && npm run lint && npm run test:ci && npm run export
```

Bundling does not prove that the app starts. Also run it in a simulator with the
[end-to-end test](src/Wink.Mobile/README.md#end-to-end-test).

## API documents

After an API change, start the server and refresh the reference and the Postman collection:

```bash
python3 assets/postman/generate.py http://127.0.0.1:8800
```
