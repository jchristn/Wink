# Wink Mobile

The Wink app for iPhone, iPad, and Android, built with React Native and Expo SDK 57. It shows cameras with live view,
events, and recordings. Adding cameras and managing people stays in the web dashboard.

The API client, types, permission rules, and translations come from [`dashboard/src`](../../dashboard/src) through the
paths in `sharing.config.js`, so both apps change together.

## Set up

You need Node 24. For iOS, Xcode 27 and CocoaPods. For Android, the Android SDK and JDK 17.

```bash
npm ci
npm run typecheck && npm run lint && npm run test:ci
npx expo run:ios        # builds, installs on a simulator, and starts Metro
npx expo run:android
```

On the sign-in screen, enter the server's address. From the iOS simulator, a server on the same computer is
`http://127.0.0.1:8800`. From the Android emulator it is `http://10.0.2.2:8800`. A phone needs the server's address on
your network, and the server must listen on it (`Rest.Hostname`).

`ios/`, `android/`, and `dist/` are generated and not committed.

## End-to-end test

Uses [Maestro](https://maestro.mobile.dev) and a running Wink server. It clears the app's data on that device.

```bash
export JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home   # Maestro needs Java
maestro --device DEVICE_ID test -e APP_ID=ai.latticetech.wink -e SERVER_URL=http://127.0.0.1:8800 \
  -e EMAIL=admin@wink.local -e PASSWORD=YOUR_PASSWORD e2e/01-sign-in.yaml
```

## Settings for builds

| Variable | Purpose |
|---|---|
| `WINK_MOBILE_BUNDLE_ID` | Bundle identifier. Default `ai.latticetech.wink`. It cannot change after the first store upload. |
| `WINK_MOBILE_EAS_OWNER`, `WINK_MOBILE_EAS_PROJECT_ID` | Expo account and project, from `npx eas-cli init`. |
| `WINK_MOBILE_LOCAL_TEAM_ID` | Apple team for running on your own phone. The build then uses `ai.latticetech.wink.dev`. Never set it for store builds. |

## Release

A maintainer does these steps. They need store accounts.

1. Replace the `REPLACE_WITH_...` values in `eas.json`, and put the Google Play key in the git-ignored `secrets/`.
2. `npx eas-cli build --profile production --platform all`
3. Make the screenshots listed in [`store/README.md`](store/README.md) and fill in the consoles from
   [`store/listing.md`](store/listing.md).
4. `npx eas-cli submit --profile production --platform all`

Keep account ids, reviewer passwords, and other private notes in `store-private.local.md`, which git ignores.
