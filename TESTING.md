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

## Server

The cases are in `src/Test.Shared` and run in three hosts. They need ffmpeg on the `PATH`.

```bash
dotnet run --project src/Test.Automated -c Release
dotnet test src/Test.Xunit3 -c Release
dotnet test src/Test.Nunit -c Release
```

The suites start real servers on free ports with a temporary folder, and use a small fake ONVIF camera. They use SQLite
unless you name other databases:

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
docker build -t jchristn77/wink-server:v0.1.0 -f src/Wink.Server/Dockerfile .
docker build -t jchristn77/wink-dashboard:v0.1.0 dashboard
cd docker
docker compose up -d --pull never --wait
curl -fsS http://127.0.0.1:8801/v1.0/api/health      # through nginx to the server
```

To publish, build both images on the cloud builder for amd64 and arm64, push the tag and `latest` to Docker Hub, and
pull them back:

```bash
./build-all.sh v0.1.0          # or build-all.bat on Windows; build-server and build-dashboard build one image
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
