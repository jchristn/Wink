# Wink server image. Build from the repository root:
#   docker build -f src/Wink.Server/Dockerfile -t jchristn77/wink-server:v0.3.0 .
#
#   /app          published server and the first-start settings (wink.default.json), read only for the server
#   /app/data     settings (wink.json) and database
#   /app/media    recordings, clips, and pictures
#   /app/logs     log files
#
# The entrypoint starts as root only to give those three folders to PUID:PGID, then runs the server as that user.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY src/Directory.Build.props src/
COPY src/Wink.Core/Wink.Core.csproj src/Wink.Core/
COPY src/Wink.Server/Wink.Server.csproj src/Wink.Server/
COPY sdk/csharp/Wink.Relay.Sdk/Wink.Relay.Sdk.csproj sdk/csharp/Wink.Relay.Sdk/
RUN dotnet restore src/Wink.Server/Wink.Server.csproj
COPY src/Wink.Core/ src/Wink.Core/
COPY src/Wink.Server/ src/Wink.Server/
COPY sdk/csharp/Wink.Relay.Sdk/ sdk/csharp/Wink.Relay.Sdk/
RUN dotnet publish src/Wink.Server/Wink.Server.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
# ffmpeg reads the cameras; curl backs the healthcheck. setpriv comes with the base image.
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg curl ca-certificates \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
RUN mkdir -p /app/data /app/media /app/logs && chown 1000:1000 /app/data /app/media /app/logs
COPY --from=build /app/publish/ /app/
COPY --chmod=644 docker/wink.json /app/wink.default.json
COPY --chmod=755 src/Wink.Server/docker-entrypoint.sh /usr/local/bin/wink-entrypoint

ENV WINK_SETTINGS_FILE=/app/data/wink.json PUID=1000 PGID=1000 DOTNET_CLI_TELEMETRY_OPTOUT=1 TERM=xterm
VOLUME ["/app/data", "/app/media", "/app/logs"]
EXPOSE 8800 9465

HEALTHCHECK --interval=5s --timeout=3s --retries=2 --start-period=20s CMD ["curl", "-fsS", "http://127.0.0.1:8800/v1.0/api/health"]
ENTRYPOINT ["wink-entrypoint"]
