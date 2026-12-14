#!/bin/sh
# Starts the Wink notification relay in its container.
#
#   relay-entrypoint [relay arguments]
#   relay-entrypoint factory-reset [--settings]     used by docker/relay/factory/reset.sh and reset.bat
#
# Docker creates missing bind mount folders as root. When the container starts as root, the folders that PUID:PGID cannot
# write are given to that user, and everything after that runs as that user. With "user:" in the compose file, nothing is
# changed.
set -eu

data=/app/data
logs=/app/logs
puid="${PUID:-1000}"
pgid="${PGID:-1000}"

fail() {
  echo "wink-relay: $*" >&2
  exit 1
}

# Deletes only the files that the relay makes, and only inside the two mounted folders.
factory_reset() {
  for name in relay.db relay.db-wal relay.db-shm relay.db-journal; do
    rm -f -- "$data/$name"
  done

  find "$logs" -maxdepth 1 -type f -name 'relay.log*' -delete

  if [ "${1:-}" = "--settings" ]; then
    rm -f -- "$WINK_RELAY_SETTINGS_FILE"
    echo "wink-relay: deleted the database, logs, and settings."
  else
    echo "wink-relay: deleted the database and logs. relay.json was kept."
  fi
}

if [ "${1:-}" = "factory-reset" ]; then
  factory_reset "${2:-}"
  exit 0
fi

if [ "$(id -u)" = "0" ] && [ "$puid" != "0" ]; then
  case "$puid$pgid" in
    *[!0-9]*) fail "PUID and PGID must be numbers, not '$puid' and '$pgid'." ;;
  esac

  as_user() {
    setpriv --reuid "$puid" --regid "$pgid" --clear-groups "$@"
  }

  for directory in "$data" "$logs"; do
    as_user test -w "$directory" || chown "$puid:$pgid" "$directory" || true
  done

  # An editor that runs as root can leave the settings file owned by root.
  for file in "$WINK_RELAY_SETTINGS_FILE" "$data/relay.db" "$data/relay.db-wal" "$data/relay.db-shm"; do
    if [ -f "$file" ] && [ ! -L "$file" ]; then
      as_user test -w "$file" || chown "$puid:$pgid" "$file" || true
    fi
  done

  exec setpriv --reuid "$puid" --regid "$pgid" --clear-groups --no-new-privs "$0" "$@"
fi

for directory in "$data" "$logs"; do
  if [ ! -w "$directory" ] || [ ! -x "$directory" ]; then
    fail "user $(id -u):$(id -g) cannot write to $directory. Change the owner of the folder on the host, or set PUID and PGID to its owner."
  fi
done

# The relay adds its own encryption key to this file when none comes from the environment, so only its owner may read it.
if [ ! -f "$WINK_RELAY_SETTINGS_FILE" ]; then
  install -m 600 /app/relay.default.json "$WINK_RELAY_SETTINGS_FILE"
  echo "wink-relay: wrote the default settings to $WINK_RELAY_SETTINGS_FILE"
fi
[ -r "$WINK_RELAY_SETTINGS_FILE" ] || fail "user $(id -u):$(id -g) cannot read $WINK_RELAY_SETTINGS_FILE."

umask 027
export HOME=/tmp
exec dotnet /app/Wink.Relay.Server.dll "$@"
