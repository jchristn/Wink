#!/bin/sh
# Writes the container's default settings on the first start only. The server then adds its own encryption key, so the
# file stays in the data volume and is readable only by the server's user.
set -eu
if [ ! -f "$WINK_SETTINGS_FILE" ]; then
  install -m 600 /app/wink.default.json "$WINK_SETTINGS_FILE"
fi
exec dotnet /app/Wink.Server.dll "$@"
