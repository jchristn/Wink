# Privacy policy

Last updated: 2026-12-14

This policy covers Wink: the Wink server and dashboard, the Wink apps for iPhone, iPad, and Android, and the Wink
notification relay. Wink is made by Lattice AI, LLC ("we").

## The short version

Wink runs on a computer that you own. Your video, your recordings, and your account stay on that computer, and we cannot
see your cameras, your video, or your account.

There is one service of ours that your Wink server can use: the Wink relay, which delivers alerts to the Wink app on your
phone. It is off until someone in your household turns it on in the dashboard. When it is on, each alert passes through it
as a short text, such as "Motion at Driveway". The relay never receives pictures or video, and it does not keep the text.

## What the apps keep on your phone

- The address of your Wink server, your email address, and a sign-in token, in the phone's secure storage (the iOS
  Keychain or the Android Keystore). They are used to connect to your server and are removed when you sign out.
- Your choices in the app, such as the language, the theme, the screen lock, and the layout of the full-screen camera
  view.
- When alerts are on, the ID that your Wink server gave this phone, so that the app can change its alert settings.

The apps do not contain advertising, analytics, or crash-reporting software, and they do not track you.

## What the apps send, and where

The apps send data only to the Wink server whose address you enter: your email address and password when you sign in,
and the requests that show your cameras, recordings, clips, and events. That server is yours. What it stores is described
in the README of the Wink project, and you control it.

When you turn on alerts in the app, it also gets a push token for this phone from Expo's push service, and sends that token
to your Wink server with the phone's name, the app's version, and the app's language. Your server writes the alerts in that
language.

When you choose to, the apps also:

- save a clip to your photos. The apps can add to your photos but cannot read them.
- share a clip, or a link to it, with the people and apps you pick in the phone's share sheet.
- open a link to the Wink project on GitHub or to its Discord community in your browser. Those sites have their own
  privacy policies.

## Alerts and the Wink relay

An iPhone or an Android phone shows an alert from an app only when it comes through Apple's or Google's push service, and
only the publisher of the app can send through them for the Wink app. That is why alerts in the Wink app go through the
Wink relay, which we run at `relay.usewink.net`. The relay is off by default. Until someone who can sign in to your
dashboard turns it on, your Wink server sends it nothing.

When the relay is on, it receives from your Wink server:

- the push token of each phone that turned on alerts
- the text of each alert, such as "Motion at Driveway"
- the IDs of the event and the camera that the alert is about, and whether it is about motion, a camera going offline or
  coming back, or a test
- the internet address your server calls from
- a name and version number for your server, such as "Wink 0.1.0"

The relay keeps the push tokens, encrypted, until the phone is removed or your server tells the relay to forget it. It keeps
the address and the name and version with your server's record until then too. It keeps a record of each alert it passed on
(which phone, and whether Apple or Google accepted it) for 7 days. It never stores the text of an alert or the IDs in it:
not in its database, not in its logs.

From the relay, the alert goes to Expo's push service, run by 650 Industries, Inc., and from there to Apple (Apple Push
Notification service) or Google (Firebase Cloud Messaging), which deliver it to the phone. Expo, Apple, and Google see the
push token, the text of the alert, and the IDs in it, as they do for any app's notifications, and their own privacy
policies apply. None of them, and not the relay, receive pictures, video, recordings, your cameras' addresses or passwords,
your email address or password, or your street address. Like any internet address, the one your server calls from can
show roughly where it is.

Your household can keep camera names out of alerts, so they say "Motion detected" instead of "Motion at Driveway". That
setting is in the dashboard, under Settings, then Alerts.

Wink can also send alerts to ntfy, a separate notification app, or to a web address of your own (a webhook). Those go
straight from your Wink server to the place you set up, and do not pass through the relay or through us. An ntfy server
that you do not run yourself, such as ntfy.sh, receives the alert under its own privacy policy.

The code of the relay is public, in the Wink project on GitHub, so anyone can check what it keeps.

## Notifications permission

The app asks for permission to show notifications only when you turn on alerts, in More, then Alerts, and it says first
what your phone is about to ask. It never asks when it starts. If you say no, the app works as before and gets no alerts.
You can change your answer at any time in the phone's settings, and the Alerts screen has a button that opens them.

## Deleting your data

Your video, recordings, events, and account are on your own Wink server, and you delete them there, in the dashboard. We
have none of them.

The only data about you that we hold is at the Wink relay, and only when your household has turned it on: the push token of
each phone that gets alerts, your server's internet address, name, and version, and a 7-day record of the alerts it passed
on. To delete it:

1. **One phone.** In the app, open More, then Alerts, and tap "Turn off alerts on this device", or sign out of the app.
   Turning off notifications for Wink in the phone's settings does the same the next time the app opens. Your Wink server
   then tells the relay to delete that phone's push token.
2. **Any phone of your household.** In the dashboard, open Alerts, then Phones, and remove the phone.
3. **Everything of your household.** In the dashboard, open Settings, then Alerts, and use "Forget this server at the
   relay". The relay deletes your server's record and every push token of your household at once. Turning the
   relay off only stops alerts: the push tokens stay, so that alerts work again when it is turned back on.
4. **By email.** Write to hello@latticetech.ai. We will delete what the relay holds for your server, and tell you when it is
   done.

Records of past alerts are deleted after 7 days in any case. Backups of the relay are kept for 7 days, and then deleted.

## Face ID, Touch ID, and fingerprints

When you turn on the screen lock, the phone checks your face, finger, or passcode. The apps only learn whether the check
passed. Your face and fingerprint data never leave the phone's secure hardware.

## Public links to clips

If you create a public link to a clip, anyone who has the link can watch and download that clip from your server without
signing in, until you stop sharing it or the clip is deleted. Share links only with people you trust.

## Local network

On iPhone and iPad, the app asks for access to your local network, because your Wink server is usually on it. The app uses
that access only to connect to the server address you enter.

## Children

Wink is not directed to children, and we do not knowingly collect any data from children.

## Changes

We will post changes to this policy on this page and update the date at the top.

## Contact

Lattice AI, LLC, hello@latticetech.ai
