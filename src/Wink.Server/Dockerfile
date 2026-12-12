# Wink server image. Build from the repository root:
#   docker build -f src/Wink.Server/Dockerfile -t jchristn77/wink-server:v0.1.0 .
#
#   /app                    published server and the first-start settings (wink.default.json)
#   /app/data (volume)      settings (wink.json), database, and the first administrator's password
#   /app/media (volume)     recordings and snapshots
#   /app/logs (volume)      log files

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY src/Directory.Build.props src/
COPY src/Wink.Core/Wink.Core.csproj src/Wink.Core/
COPY src/Wink.Server/Wink.Server.csproj src/Wink.Server/
RUN dotnet restore src/Wink.Server/Wink.Server.csproj
COPY src/Wink.Core/ src/Wink.Core/
COPY src/Wink.Server/ src/Wink.Server/
RUN dotnet publish src/Wink.Server/Wink.Server.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
# ffmpeg reads the cameras; curl backs the healthcheck.
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg curl ca-certificates \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
RUN mkdir -p /app/data /app/media /app/logs && chown -R ${APP_UID}:${APP_UID} /app
COPY --from=build --chown=${APP_UID}:${APP_UID} /app/publish/ /app/
COPY --chown=${APP_UID}:${APP_UID} docker/wink.json /app/wink.default.json
COPY --chmod=755 src/Wink.Server/docker-entrypoint.sh /usr/local/bin/wink-entrypoint

ENV WINK_SETTINGS_FILE=/app/data/wink.json DOTNET_CLI_TELEMETRY_OPTOUT=1 TERM=xterm
VOLUME ["/app/data", "/app/media", "/app/logs"]
EXPOSE 8800 9465
USER ${APP_UID}

HEALTHCHECK --interval=5s --timeout=3s --retries=2 --start-period=20s CMD ["curl", "-fsS", "http://127.0.0.1:8800/v1.0/api/health"]
ENTRYPOINT ["wink-entrypoint"]
