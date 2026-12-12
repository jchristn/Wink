# Wink

Home security base station for PoE cameras. See [README.md](README.md) for the layout and [TESTING.md](TESTING.md) for the
commands.

- The standards for this code are in `~/Code/Agents/requirements`, when that folder exists.
- C#: `using` inside the namespace, no `var`, no tuples, one type per file, `_PascalCase` private fields, XML comments on
  public members, `CancellationToken` and `ConfigureAwait(false)` on awaits.
- No em-dashes in code, comments, or documents. Use `127.0.0.1`, not `localhost`.
- Do not change version numbers unless asked.
- Code in `dashboard/src/shared` also runs in the mobile app. Check both after a change.
- After an API change, run `python3 assets/postman/generate.py` against a running server.
- In `src/Wink.Mobile`, declare every Expo package that another package needs (such as `expo-font`). Otherwise npm can install
  one for the wrong SDK, and the app builds but crashes when it starts.
