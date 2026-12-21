# App Store and Google Play submission

Everything needed to submit the Wink mobile app (`src/Wink.Mobile`) to App Store Connect and the Google Play Console,
published by Lattice AI, LLC. Values in `[PLACEHOLDER: ...]` are for the owner to fill in. Never put passwords, keys, or
account IDs other than the public Apple Team ID in this file: the repository is public. Private values go in the
git-ignored `store-private.local.md` next to this file and in the private operations folder.

Tags: **[HUMAN]** needs the owner (a console form, two-factor sign-in, or a decision). **[AGENT]** an agent can do it
from a terminal once the human steps before it are done.

## 0. Checklist

Decisions first:

- [x] Store name: **Wink Base Station** (owner, 2026-12-13).
- [x] Reviewer server: the owner's own Wink, reachable from the internet (owner, 2026-12-13). The address and account are
      in the git-ignored `store-private.local.md` and the private operations folder, not here (section 8).

In the repository (done 2026-12-13 unless unchecked):

- [x] Bundle ID and Android package `ai.latticetech.wink` (`app.config.ts`). It cannot change after the first upload.
- [x] `usesNonExemptEncryption: false`, so App Store Connect does not ask about export compliance on every build.
- [x] No advertising, analytics, or crash-reporting SDK; Android blocks the advertising ID permission (`AD_ID`).
- [x] Photos permission is add-only on both platforms; the app never reads the photo library.
- [x] Privacy policy at [`PRIVACY.md`](../../PRIVACY.md), linked from the app (More, Privacy policy).
- [x] Store text (section 2), age rating answers (section 3), privacy answers (sections 4 and 5), review notes (section 2.6).
- [x] Demo server with simulated cameras for review and screenshots: [`docker/demo`](../../docker/demo/README.md).
- [x] Screenshots and Google Play graphics in [`store/`](store/README.md).
- [x] `eas.json` build profiles (development, preview, production) and submit profiles, with the Apple Team ID.
- [x] Expo project `@joel-christner/wink-mobile` (`a245e16d-19ad-49d3-bfa3-b3f89a797da9`), the default in
      `app.config.ts` (2026-12-13).

Apple, in this order (see `~/Code/Agents/requirements/INSTALLERS.md`, "Apple App Store"):

- [x] App ID `ai.latticetech.wink` registered under team `U34NDPAH3K` through the App Store Connect API (2026-12-13).
      No capabilities: the app has no push notifications, no Sign in with Apple, and no associated domains.
- [ ] **[HUMAN]** Phone alerts need the Push Notifications capability on that App ID. EAS turns it on during the next
      interactive build when asked; the team's APNs key is already in EAS (`NOTIFICATION_RELAY_PLAN.md`, D4).
- [ ] **[HUMAN]** Create the app in App Store Connect: platform iOS, the store name from section 1, primary language
      English (U.S.), bundle ID `ai.latticetech.wink`, SKU `wink-ios`. Copy its Apple ID (about ten digits).
- [ ] **[AGENT]** Put that Apple ID in `eas.json` as `ascAppId` in both submit profiles.
- [ ] **[HUMAN]** First iOS build, interactively, so EAS can sign in to Apple: `npx eas-cli build -p ios --profile production`.
      Choose the team's existing distribution certificate (serial `30ECAA9EC04010E10F9E817EB43D4F65`). When asked about
      push notifications, answer yes and use the team's existing APNs key.
- [ ] **[HUMAN]** First submission, interactively: `npx eas-cli submit -p ios --profile production --latest`. Let EAS
      use the team's existing App Store Connect API key, or generate one with the Admin role.
- [ ] **[HUMAN]** TestFlight: add yourself as an internal tester and try the build on an iPhone and an iPad against the
      demo server.
- [ ] **[HUMAN]** App Privacy answers (section 4), published. Age rating (section 3). EU trader status is already set for
      Lattice AI. China mainland App Compliance declarations if China stays in the territories.
- [ ] **[AGENT]** Listing text, categories, price, availability, screenshots, and review details through the App Store
      Connect API (INSTALLERS.md, "Filling in the listing and submitting through the API"), or **[HUMAN]** by hand.
- [ ] **[HUMAN]** Enter the demo account and password in App Review Information, and submit for review.

Google, in this order:

- [ ] **[HUMAN]** Create the app in Play Console: the store name, default language English (United States), App, Free.
- [ ] **[HUMAN]** For phone alerts: `google-services.json` from the Wink Firebase project as the EAS file environment
      variable `GOOGLE_SERVICES_JSON` (preview and production), and the FCM V1 service account key in EAS credentials
      (`NOTIFICATION_RELAY_PLAN.md`, M0). Without the file the app builds but cannot get alerts on Android.
- [ ] **[AGENT]** Build: `npx eas-cli build -p android --profile production`.
- [ ] **[HUMAN]** Upload that first `.aab` by hand to Internal testing (Google refuses API uploads before the first manual
      one).
- [ ] **[HUMAN]** Give the team's Play service account release permissions for the app (Users and permissions), and put its
      key where `eas.json` expects it (`secrets/google-play-service-account.json`, git-ignored) or in EAS credentials.
- [ ] **[HUMAN]** App content: privacy policy URL, app access (the demo account), ads (none), content rating (section 3),
      target audience (18 and over), data safety (section 5), and the store listing (section 2) with the graphics.
- [ ] **[AGENT]** Later builds: `npx eas-cli submit -p android --profile production --latest`.
- [ ] **[HUMAN]** Promote the internal release to Production and send it for review.

## 1. App information

| Field | Value |
|---|---|
| Bundle ID / package | `ai.latticetech.wink` |
| Store name (30 max) | `Wink Base Station` (17). Fallback if taken: `Wink for PoE Cameras` (20). |
| Home screen name | `Wink` (the `name` in `app.config.ts`) |
| App Store subtitle (30 max) | `Your cameras, on your server` (28) |
| Google Play title (30 max) | The store name |
| Primary category | Utilities (App Store); House & Home (Google Play) |
| Secondary category | Productivity (App Store) |
| Price | Free |
| In-app purchases | None |
| Copyright | 2026 Lattice AI, LLC |
| Support URL | `https://github.com/jchristn/Wink` |
| Marketing URL | `https://github.com/jchristn/Wink` |
| Privacy policy URL | `https://github.com/jchristn/Wink/blob/main/PRIVACY.md` |
| Account deletion URL | Not applicable: the app cannot create accounts (section 6) |
| Support email | `hello@latticetech.ai` |
| Devices | iPhone, iPad (`supportsTablet`), Android phones and tablets |

**Name.** The App Store already lists an app named "Wink" ("Wink - Smart Home", for the Wink smart home hub), and store
names must be unique there. The home screen can still say Wink. That app's maker has also used WINK as a trademark for
smart home products, which is the same field as security cameras; ask whoever handles the company's legal questions whether
the name is safe before the first submission. Renaming later means a new listing name, new screenshots of the sign-in
screen, and an edit to `PRIVACY.md`.

## 2. Store copy

Plain words, no em-dashes, and only what the app does today. Lead with the requirement: the app is useless without a Wink
server, and reviewers reject apps that look empty.

### 2.1 App Store promotional text (170 max; can change without a new build)

> Needs a Wink server: free software that turns a computer at home into the base station for your PoE cameras. Your video stays on your own computer.

### 2.2 Short description (Google Play, 80 max)

> Watch, rewind, and share video from your PoE cameras, kept on your own computer.

### 2.3 Full description (App Store and Google Play, 4000 max)

The App Store text says "Face ID, Touch ID, or your passcode"; the Google Play text says "your fingerprint, face, or PIN".

```
NEEDS A WINK SERVER
Wink is free, open-source software that turns a computer you own into the base station for your PoE security cameras. This app connects to that computer. It does not work on its own: set up Wink first (https://github.com/jchristn/Wink), then sign in here with its address.

YOUR CAMERAS, LIVE
- See every camera at once, and which ones are offline.
- Fill the whole screen with your cameras, up to six at a time, with pages that turn by themselves.
- New cameras on your network appear by themselves. Look at a camera's picture, give it a name, and sign in to start recording.

GO BACK TO ANY MOMENT
- Pick a camera and a day, and slide along the timeline to any moment. Motion is marked on it.
- Touch and hold the timeline, then drag, to select a part.
- Save the part as a clip, keep it on your phone, or send a link that plays and downloads it without signing in. Stop sharing whenever you like.
- See motion events with a picture, and mark them as reviewed.

YOUR VIDEO STAYS HOME
Video goes from your Wink computer to your phone and nowhere else. We do not run a cloud service, and there is no subscription. The app has no ads and no tracking.

ALSO
- See how much disk space your video needs for the days it is kept.
- Lock the app with Face ID, Touch ID, or your passcode.
- 12 languages, light and dark mode, and large text.

Wink is made by Lattice AI, LLC, and is open source.
```

### 2.4 Keywords (App Store, 100 max, commas, no spaces)

```
camera,security,nvr,poe,onvif,rtsp,surveillance,selfhosted,cctv,motion,recording,home,video
```

(91 characters.)

### 2.5 What's new

First release:

> First release of Wink for iPhone, iPad, and Android.

The release with phone alerts:

> Alerts on your phone. When a camera sees motion or goes offline, Wink can tell you within seconds, and a tap opens the
> event. Choose the cameras, set quiet hours, pause alerts, and send a test alert under More, then Alerts.

Version 0.2.1:

> Saved passwords now fill in on the sign-in screen and when you change your password.

Version 0.3.0:

> Video that keeps playing on weak and changing connections: it waits through short drops, picks up where it stopped, and
> starts again by itself when the network is back. Pick the picture quality, Auto, High, or Low, for live and recorded
> video. Auto switches to low while your connection is slow. (Low quality for recorded video needs a Wink server on
> v0.3.0.)

### 2.6 Review notes (App Store Connect "Notes"; Play Console "App access")

```
Wink is the mobile app for a Wink server: free software that the user runs on a computer at home, which records their PoE
security cameras. The app connects to that server and does nothing without one. For review, you can sign in to a running Wink server
with real cameras, so no hardware is needed.

Server address: [in the console; see store-private.local.md]
Email: [in the console's sign-in fields]
Password: [in the console's sign-in fields]

To try it:
1. Open the app, enter the server address, then the email and password.
2. Live: the cameras play. Tap Full screen to see them all on the whole screen.
3. Tap a camera, then Watch recordings, to play the recording of today. Tap Save a clip, or touch and hold the timeline
   and drag to select a part, then Save clip or Share link.
4. Clips and Events show what was saved and what moved. More shows the account, the server, and the settings.
5. More, then Alerts: tap Turn on alerts and allow notifications. Tap Send a test alert. A notification arrives within a
   few seconds; tapping it opens Alerts again. A real alert, when a camera sees motion, opens that event.

The app has no in-app purchases and no sign-up: accounts are created on the user's own server, and the app only signs in.
The app asks to show notifications only on the Alerts screen, never at launch. The app asks to add to the photos only
when the person saves a clip there, and cannot read the photos. It allows plain
HTTP because home servers often have no certificate, and it warns the user each time it connects over HTTP.
```

**[HUMAN]** Before each submission, make sure the reviewer server has the relay on (dashboard, Settings, then Alerts), and
send a test alert from a phone, so that step 5 works for the reviewer.

## 3. Age rating

Wink shows the user's own cameras. It has no user-generated content from other people, no chat, no web browsing, no ads,
and no purchases.

- App Store: answer **None** or **No** to every question. Result: **4+**.
- Google Play (IARC questionnaire): category **Utility, Productivity, Communication, or Other**. Violence, sexuality,
  language, controlled substances, gambling: **No**. Users interact or exchange content with each other in the app:
  **No** (clips are sent through the phone's share sheet, like photos). Shares the user's location: **No**. Digital
  purchases: **No**. Target audience: **18 and over** (a home security tool, not meant for children).

## 4. Apple App Privacy (nutrition label)

Apple counts data as collected when it is sent off the device to the developer or its partners. Wink sends the user's
data (video, pictures, events, the account) only to the server the user enters, which the user owns and runs, and Lattice
AI cannot see it. The app contains no advertising, analytics, or crash-reporting SDK.

Phone alerts are the one exception. When the person turns on alerts and the household has turned on the Wink relay, this
phone's push token goes from the household's server to the Wink relay that Lattice AI runs, and through Expo's push
service to Apple. The relay keeps the token until the phone is removed (sign-out removes it), and does not keep the alert
text.

| Data type | Collected | Use | Linked to the user's identity | Used for tracking |
|---|---|---|---|---|
| Identifiers, Device ID (the push token) | Yes | App Functionality | No | No |

Everything else: not collected. Tracking: **No**.

## 5. Google Play Data safety

| Question | Answer |
|---|---|
| Does the app collect or share any of the required user data types? | **Yes** |
| Data types | **Device or other IDs** (the push token for alerts). Nothing else. |
| Collected or shared | Collected. Not shared (Expo, Apple, and Google deliver the alert as service providers). |
| Processed ephemerally | No: the relay keeps the token until the phone is removed |
| Required or optional | Optional: only when the person turns on alerts and the household turns on the relay |
| Purpose | App functionality |
| Is all of the user data collected by the app encrypted in transit? | Yes: the relay accepts only HTTPS |
| Can users ask for their data to be deleted? | Yes: signing out removes the phone, and the household can remove a phone or turn the relay off in the dashboard |
| Account creation | The app does not let users create an account (they sign in to their own server) |

Reason, for the free-text notes if asked: the app sends video, pictures, events, and the account only to a server that
the user runs on their own computer, at an address the user enters; the developer receives none of it. For alerts, the
household's server registers the phone's push token with the Wink relay so that the relay can deliver alerts through
Expo to Google; the relay keeps the token and not the alert text. Google counts data as collected when it is sent off the
device to the developer or a third party. **[HUMAN]** Read Google's current Data safety help page once before answering,
because its definitions change.

## 6. Account deletion

Not applicable. The app cannot create accounts: the household's accounts are created on the user's own Wink server, which
the user controls and can delete. Apple's rule 5.1.1(v) and Google's account deletion requirement apply to apps that let
people create accounts. Say so in Play Console if it asks.

## 7. Screenshots and graphics

In [`store/`](store/README.md), taken from Release builds against the demo server. They show no real home.

| Store | Device | Size | Folder |
|---|---|---|---|
| App Store | iPhone 6.9" (iPhone 18 Pro Max simulator) | 1320 x 2868 | `store/ios-6.9` |
| App Store | iPad 13" (iPad Pro 13-inch simulator) | 2064 x 2752 | `store/ipad-13` |
| Google Play | Phone | 1080 x 2160 | `store/android-phone` |
| Google Play | Tablets | Optional, not made | |
| Google Play | Feature graphic | 1024 x 500 | `assets/mobile/play-feature-1024x500.png` |
| Google Play | Icon | 512 x 512 | `assets/mobile/play-icon-512.png` |

## 8. Reviewer server

The owner chose to let reviewers sign in to the owner's own Wink (2026-12-13). Its address, email, and password are in
the git-ignored `store-private.local.md` next to this file and in the private operations folder; enter them in App Store
Connect (App Review Information, sign-in required) and Play Console (App content, App access). Before each submission,
sign in from the app on a phone that is not on the home network.

What this means: reviewers see the owner's real cameras, and can do everything the owner can, including deleting video
and changing the password. The server is reached over plain HTTP, so the password crosses the internet unencrypted. Change
the password after review, and consider HTTPS (`docker/compose.https.yaml`) first.

The demo server in [`docker/demo`](../../docker/demo/README.md) (four simulated cameras) remains the alternative, and
the screenshots come from it.

## 9. Build and submit

From this folder:

```
npx eas-cli build -p ios --profile production
npx eas-cli submit -p ios --profile production --latest        # to TestFlight
npx eas-cli build -p android --profile production
npx eas-cli submit -p android --profile production --latest    # to Internal testing, as a draft
```

Build numbers come from EAS (`appVersionSource` remote, `autoIncrement`). The version, `0.3.0`, follows the Wink release,
except for a fix in the app alone, and changes only when the owner says so.
