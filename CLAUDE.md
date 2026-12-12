# Wink

Home security base station for PoE cameras. See [README.md](README.md) for the layout and [TESTING.md](TESTING.md) for the
commands.

- The standards for this code are in `~/Code/Agents/requirements`, when that folder exists.
- C#: `using` inside the namespace, no `var`, no tuples, one type per file, `_PascalCase` private fields, XML comments on
  public members, `CancellationToken` and `ConfigureAwait(false)` on awaits.
- No em-dashes in code, comments, or documents. Use `127.0.0.1`, not `localhost`.
- Wink runs in Docker with SQLite, for one household. There are no tenants, roles, or permissions.
- `docker/compose.yaml` must work when it is the only file downloaded: no build contexts, and no files needed outside the
  `telemetry` profile.
- `docker/wink.json` is the first-start template in the server image. Update it when a settings class changes. A running Wink
  uses `docker/data/wink.json`.
- `assets/grafana` is the source of the Grafana dashboards. `docker/grafana/dashboards` must be identical.
- Do not change version numbers unless asked.
- Code in `dashboard/src/shared` also runs in the mobile app. Check both after a change.
- After an API change, run `python3 assets/postman/generate.py` against a running server.
- In `src/Wink.Mobile`, declare every Expo package that another package needs (such as `expo-font`). Otherwise npm can install
  one for the wrong SDK, and the app builds but crashes when it starts.
