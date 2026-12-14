# Wink Mobile

The Wink app for iPhone, iPad, and Android, built with React Native and Expo SDK 57. The iPhone and iPad app is on the
App Store as [Wink Base Station](https://apps.apple.com/us/app/wink-base-station/id6846924989). In the app you can:

- watch all cameras live, and see which ones are offline, or fill the whole screen with them, a page at a time
- name a camera that Wink found on your network, look at its video, and sign in to it
- play the recording of any camera from any moment, and save a part of it as a clip (touch and hold the timeline, then
  drag, to select it)
- play, share, rename, and delete clips, save them to your phone, or send a public link that plays and downloads the clip
  without signing in
- see how much space the video needs for the days it is kept
- look through events and mark them as reviewed
- get an alert when a camera sees motion or goes offline, and open the event from it
- change your password, language, and appearance, and lock the app with your face, finger, or passcode

Server settings, people, and AI connections are in the web dashboard.

## How it fits together

The API client, types, playback helpers, and translations come from [`dashboard/src`](../../dashboard/src) through the
paths in `sharing.config.js`, so both apps change together. Texts that only the app has are in `src/i18n/mobile`, one file
per language.

| Folder | What it holds |
|---|---|
| `src/app` | Routes. Each tab has its own stack. |
| `src/screens` | The screens behind the routes. |
| `src/components` | `ui` is the component kit, `app` has parts that know about Wink, `video` and `footage` play video. |
| `src/theme` | Colors and text sizes. `contrast.test.ts` checks every color pair. |

Icons, the splash screen, and the store graphics are made from `assets/brand` by
[`assets/mobile/generate.sh`](../../assets/mobile/generate.sh). Run it again when the logo changes.

## Alerts

More > Alerts (`src/screens/AlertsScreen.tsx`) is the only place the app asks for permission to show notifications. Once
the phone allows them, the app gets an Expo push token and registers the phone with the Wink server
(`src/notifications/registration.ts`), and does so again when it opens, when the token changes, and when the app's language
changes, because the server writes the alerts in that language. Sign-out removes the phone while the session still works.
The screen sets the cameras, motion and offline alerts, quiet hours, and a pause (1 hour, 8 hours, or until 07:00), and
sends a test alert.

`src/notifications/NotificationsProvider.tsx` opens what a tapped alert is about: the event, or the Alerts screen for a test
alert, both while the app runs and when the tap starts it. An alert that arrives while the app is in front shows as a banner
and refreshes the events.

The app does not send alerts itself. The Wink server sends them through the Wink relay, which the household turns on in the
dashboard under Settings > Alerts. While it is off, the screen says so. The alert texts are written by the server, so the
app has none of them in `src/i18n/mobile`.

Push needs `expo-notifications`, which is native code, so it reaches phones only in a build made after alerts were added,
never through an over-the-air update. A simulator, and a build signed with a personal Apple team (which drops the push
entitlement), show the screen but say that they cannot get alerts.

## Set up

You need Node 24. For iOS, Xcode 27 and CocoaPods. For Android, the Android SDK and JDK 17.

```bash
npm ci
npm run typecheck && npm run lint && npm run test:ci
npx expo run:ios        # builds, installs on a simulator, and starts Metro
npx expo run:android
```

On the sign-in screen, enter the address where you open the Wink dashboard in a browser, such as
`http://192.168.1.10:8801`, or `https://wink.example.com` when it is behind HTTPS. The dashboard passes the app's requests
on to the server, so the app does not need port 8800. Without `http://` and a port, the app fills in both.

| The app runs on | Wink on this computer is at |
|---|---|
| iOS simulator | `http://127.0.0.1:8801` |
| Android emulator | `http://10.0.2.2:8801` |
| A phone | `http://` and this computer's address on your network, then `:8801` |

`ios/`, `android/`, and `dist/` are generated and not committed.

## End-to-end test

Uses [Maestro](https://maestro.mobile.dev) and a running Wink server. It clears the app's data on that device.

```bash
export JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home   # Maestro needs Java
maestro --device DEVICE_ID test -e APP_ID=ai.latticetech.wink -e SERVER_URL=http://127.0.0.1:8801 \
  -e EMAIL=admin@wink -e PASSWORD=YOUR_PASSWORD e2e/01-sign-in.yaml
```

`e2e/05-alerts.yaml` takes the same variables. It signs in, opens More > Alerts, allows notifications, changes the
settings, pauses, sends a test alert, and signs out. On a simulator or a build without push, it checks the message that
says so, and the notice about the relay, instead.

## Settings for builds

| Variable | Purpose |
|---|---|
| `WINK_MOBILE_BUNDLE_ID` | Bundle identifier. Default `ai.latticetech.wink`. It cannot change after the first store upload. |
| `WINK_MOBILE_EAS_OWNER`, `WINK_MOBILE_EAS_PROJECT_ID` | Expo account (default `joel-christner`) and project, from `npx eas-cli init`. |
| `WINK_MOBILE_LOCAL_TEAM_ID` | Apple team for running on your own phone. The build then uses `ai.latticetech.wink.dev`. Never set it for store builds. |
| `GOOGLE_SERVICES_JSON` | Path to the Firebase `google-services.json` for Android push. On EAS it is a file environment variable, so the file is never committed. |

A local Android build reads `secrets/google-services.json` when `GOOGLE_SERVICES_JSON` is not set. Git ignores it. Without
either, the app still builds, and the Alerts screen says that this copy cannot get alerts.

## Release

[`APP_STORE_SUBMISSION.md`](APP_STORE_SUBMISSION.md) is the checklist for the App Store and Google Play: the store text,
privacy and age rating answers, review notes, and the order of the console and build steps. The screenshots are in
[`store/`](store/README.md), and reviewers sign in to the demo server in [`docker/demo`](../../docker/demo/README.md).

Keep account ids, reviewer passwords, and other private notes in `store-private.local.md`, which git ignores.
