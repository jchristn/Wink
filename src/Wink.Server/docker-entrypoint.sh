#!/bin/sh
# Starts the Wink server in its container.
#
#   wink-entrypoint [server arguments]
#   wink-entrypoint factory-reset [--settings]     used by docker/factory/reset.sh and reset.bat
#
# Docker creates missing bind mount folders as root. When the container starts as root, the folders that PUID:PGID cannot
# write are given to that user, and everything after that runs as that user. With "user:" in the compose file, nothing is
# changed.
set -eu

data=/app/data
media=/app/media
logs=/app/logs
puid="${PUID:-1000}"
pgid="${PGID:-1000}"

fail() {
  echo "wink: $*" >&2
  exit 1
}

# Deletes only the files that Wink makes, and only inside the three mounted folders.
factory_reset() {
  for name in wink.db wink.db-wal wink.db-shm wink.db-journal; do
    rm -f -- "$data/$name"
  done

  storage="$media"
  if [ -f "$WINK_SETTINGS_FILE" ]; then
    storage="$(sed -n 's/.*"StorageDirectory"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$WINK_SETTINGS_FILE" | head -n 1)"
    storage="$(realpath -m -- "${storage:-$media}")"
  fi
  case "$storage/" in
    "$media"/*)
      for name in recordings clips snapshots incoming live; do
        rm -rf -- "${storage:?}/$name"
      done
      ;;
    *) echo "wink: Media.StorageDirectory is $storage, outside $media. Delete the video there yourself." >&2 ;;
  esac

  find "$logs" -maxdepth 1 -type f -name 'wink.log*' -delete

  if [ "${1:-}" = "--settings" ]; then
    rm -f -- "$WINK_SETTINGS_FILE"
    echo "wink: deleted the database, video, pictures, logs, and settings."
  else
    echo "wink: deleted the database, video, pictures, and logs. wink.json was kept."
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

  # Some network shares and Docker Desktop folders refuse chown but are writable anyway, so only the result counts.
  for directory in "$data" "$media" "$logs"; do
    as_user test -w "$directory" || chown "$puid:$pgid" "$directory" || true
  done

  # An editor that runs as root can leave the settings file owned by root.
  for file in "$WINK_SETTINGS_FILE" "$data/wink.db" "$data/wink.db-wal" "$data/wink.db-shm"; do
    if [ -f "$file" ] && [ ! -L "$file" ]; then
      as_user test -w "$file" || chown "$puid:$pgid" "$file" || true
    fi
  done

  exec setpriv --reuid "$puid" --regid "$pgid" --clear-groups --no-new-privs "$0" "$@"
fi

for directory in "$data" "$media" "$logs"; do
  if [ ! -w "$directory" ] || [ ! -x "$directory" ]; then
    fail "user $(id -u):$(id -g) cannot write to $directory. Change the owner of the folder on the host, or set PUID and PGID to its owner."
  fi
done

# The server adds its own encryption key to this file, so only its owner may read it.
if [ ! -f "$WINK_SETTINGS_FILE" ]; then
  install -m 600 /app/wink.default.json "$WINK_SETTINGS_FILE"
  echo "wink: wrote the default settings to $WINK_SETTINGS_FILE"
fi
[ -r "$WINK_SETTINGS_FILE" ] || fail "user $(id -u):$(id -g) cannot read $WINK_SETTINGS_FILE."

# Video is private: no access for other users of the computer.
umask 027
export HOME=/tmp
exec dotnet /app/Wink.Server.dll "$@"
