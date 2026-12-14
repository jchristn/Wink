# Store screenshots

Screenshots for the App Store and Google Play listings of Wink (see `../APP_STORE_SUBMISSION.md`, section 7). Taken
2026-12-13 from Release builds of the app against the demo server in [`docker/demo`](../../../docker/demo/README.md):
four simulated cameras, so no real home appears. Status bars show 9:41 with a full battery. All files are 24-bit PNG
with no alpha channel, as both stores require.

The server address in the sign-in and sidebar is `http://127.0.0.1:8811`, the demo on the computer that took the
screenshots.

## App Store: iPhone 6.9" (`ios-6.9/`, iPhone 18 Pro Max simulator)

1320 x 2868, except `02-full-screen.png`, which is landscape (2868 x 1320). App Store Connect takes at most 10.

| File | Shows |
|---|---|
| `01-live.png` | Live: four cameras online, with Full screen |
| `02-full-screen.png` | The full-screen wall in landscape, 2 rows by 2 columns, with its controls |
| `03-camera.png` | One camera: live video, Watch recordings, and recent motion events with pictures |
| `04-recordings.png` | Recordings of today with the timeline, motion marks, and Save a clip |
| `05-select.png` | A selected part of the timeline with Start here and End here |
| `06-share-link.png` | The public link of a clip, with Send link, Open, and Stop sharing |
| `07-clips.png` | Saved clips, one of them shared |
| `08-events.png` | Motion events from three cameras, with pictures |
| `09-storage.png` | The server: space used and free, and the space the video needs for the days kept |
| `10-dark-camera.png` | One camera in dark mode |

## App Store: iPad 13" (`ipad-13/`, iPad Pro 13-inch simulator)

`01-live.png` and `05-clips.png` are portrait (2064 x 2752); the others are landscape (2752 x 2064).

| File | Shows |
|---|---|
| `01-live.png` | Live with the sidebar, four cameras in two columns |
| `02-full-screen.png` | The full-screen wall, 2 by 2, with its controls |
| `03-recordings.png` | Recordings of the front door with the timeline |
| `04-events.png` | Events beside the event a person caused at the front door |
| `05-clips.png` | Clips beside the clip "Package delivered" |

## Google Play: phone (`android-phone/`, Android emulator with the display set to 1080 x 2160)

1080 x 2160 keeps the long side at most twice the short side, which Google Play requires.

| File | Shows |
|---|---|
| `01-live.png` | Live: four cameras online |
| `02-camera.png` | One camera with recent motion events |
| `03-recordings.png` | Recordings with the timeline |
| `04-clips.png` | Saved clips |
| `05-events.png` | Motion events with pictures |

## Google Play graphics

The 512 x 512 icon and the 1024 x 500 feature graphic are in [`assets/mobile`](../../../assets/mobile), made by
`assets/mobile/generate.sh` from `assets/brand`.

## Taking them again

1. Start the demo (`docker/demo`), run `seed.sh`, and give the account a password other than `password`, so the app does
   not show the default password warning.
2. Build the app for Release (`npx expo run:ios --configuration Release`, or `./gradlew assembleRelease` in `android/`)
   and install it on the simulators.
3. Set the status bar: `xcrun simctl status_bar <device> override --time 9:41 --batteryState charged --batteryLevel 100`.
4. Wait about half an hour, so the timeline and the events list have content, and save a few clips.
5. The full-screen controls hide 3 seconds after the last touch. Maestro takes longer than that between steps while video
   plays, so capture that screen by hand, or with a bundle that hides them later.
