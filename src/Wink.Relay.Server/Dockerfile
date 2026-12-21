# Wink notification relay image. Build from the repository root:
#   docker build -f src/Wink.Relay.Server/Dockerfile -t jchristn77/wink-relay:v0.3.0 .
#
#   /app          published relay and the first-start settings (relay.default.json), read only for the relay
#   /app/data     settings (relay.json) and database (relay.db)
#   /app/logs     log files
#
# The entrypoint starts as root only to give those two folders to PUID:PGID, then runs the relay as that user.
# Secrets (the encryption key, the admin key, and the Expo access token) come from the environment, never from the image.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY src/Directory.Build.props src/
COPY src/Wink.Relay.Core/Wink.Relay.Core.csproj src/Wink.Relay.Core/
COPY src/Wink.Relay.Server/Wink.Relay.Server.csproj src/Wink.Relay.Server/
RUN dotnet restore src/Wink.Relay.Server/Wink.Relay.Server.csproj
COPY src/Wink.Relay.Core/ src/Wink.Relay.Core/
COPY src/Wink.Relay.Server/ src/Wink.Relay.Server/
RUN dotnet publish src/Wink.Relay.Server/Wink.Relay.Server.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
# curl backs the healthcheck; ca-certificates lets the relay reach Expo over HTTPS. setpriv comes with the base image.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl ca-certificates \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
RUN mkdir -p /app/data /app/logs && chown 1000:1000 /app/data /app/logs
COPY --from=build /app/publish/ /app/
COPY --chmod=644 docker/relay/relay.json /app/relay.default.json
COPY --chmod=755 src/Wink.Relay.Server/docker-entrypoint.sh /usr/local/bin/relay-entrypoint

ENV WINK_RELAY_SETTINGS_FILE=/app/data/relay.json PUID=1000 PGID=1000 DOTNET_CLI_TELEMETRY_OPTOUT=1 TERM=xterm
VOLUME ["/app/data", "/app/logs"]
EXPOSE 8900 9466

HEALTHCHECK --interval=5s --timeout=5s --retries=2 --start-period=20s CMD ["curl", "-f", "http://127.0.0.1:8900/v1.0/api/health"]
ENTRYPOINT ["relay-entrypoint"]
