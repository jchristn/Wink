# Wink REST API

The server listens on port 8800. The live OpenAPI document is at `/openapi.json`, and an interactive page is at
`/swagger`. There is a Postman collection in [`assets/postman`](assets/postman/Wink.postman_collection.json).

## Sign in

Exchange an email address and password for a token, then send the token with every request:

```bash
curl -X POST http://127.0.0.1:8800/v1.0/token \
  -H 'Content-Type: application/json' \
  -d '{"Email":"admin@wink","Password":"password"}'

curl http://127.0.0.1:8800/api/v1/cameras -H 'Authorization: Bearer TOKEN'
```

Scripts should use an access key instead of a person's password. Create one on the API keys page or with
`POST /api/v1/credentials`, then send `{"AccessKey":"...","SecretKey":"..."}` to `POST /v1.0/token`.

- A token works for 24 hours (`Security.SessionLifetimeMinutes`). `POST /v1.0/token/refresh` replaces it.
- Everyone who can sign in can use every route.
- After 10 failed sign-ins in a minute (`Security.MaxFailedSignInsPerMinute`) the server answers `429`.

The first sign-in is `admin@wink` / `password`. Until it is changed, `GET /v1.0/token/details` returns `PasswordIsDefault: true`.

These routes need no token: `GET /`, `HEAD /`, `GET /v1.0/api/health`, `GET /openapi.json`, `GET /swagger`, and
`POST /v1.0/token`.

## Errors

Errors have the same shape everywhere:

```json
{
  "Error": "NotFound",
  "StatusCode": 404,
  "Message": "There is no camera with this id.",
  "Details": [],
  "RequestId": "rqi_..."
}
```

Quote `RequestId` to find the call in the request history and the server log.

| Status | Meaning |
|---|---|
| `400` | The body or a parameter is not valid. `Details` lists each problem. |
| `401` | No token, or the token has expired or was revoked. |
| `403` | The current password is wrong, when changing it. |
| `404` | The record does not exist. |
| `409` | The change conflicts with another record, for example a name already in use. |
| `429` | Too many failed sign-ins. |
| `502` | The camera did not answer. |

## Watch, review, and save video

Links to video and pictures come from a `POST` and work for a limited time without a token, so a player can open them. They
start with `/api/v1/media/`, relative to the server.

| To | Call |
|---|---|
| Watch live | `POST /api/v1/cameras/{id}/live` returns an HLS link |
| See which parts of a day have video | `GET /api/v1/cameras/{id}/timeline?fromUtc=...&toUtc=...` |
| Play from a moment | `POST /api/v1/cameras/{id}/playback` with `{"FromUtc":"2026-01-31T08:00:00Z"}` returns an HLS link |
| Save a clip | `POST /api/v1/clips` with `CameraId`, `StartUtc`, and `EndUtc`, then read the clip until `Status` is `Ready` |
| Download a clip | `POST /api/v1/clips/{id}/link`, then open the link with `?download=true` |
| Share a clip with anyone | `POST /api/v1/clips/{id}/share` returns the clip with `ShareToken`. The public page is `/share/{ShareToken}` on the dashboard |
| Stop sharing a clip | `DELETE /api/v1/clips/{id}/share`. The link stops working at once |
| Delete video | `DELETE /api/v1/recordings?cameraId=...&fromUtc=...&toUtc=...` |

A public link needs no sign-in and does not expire: it works until the clip is no longer shared or is deleted, also by
`Clips.RetentionDays`. `GET /api/v1/shared/{ShareToken}` returns what the page shows, and
`GET /api/v1/shared/{ShareToken}/clip.mp4` the video (add `?download=true` to save it).

Gaps in a recording are skipped during playback. To turn the position of the player into a time, walk through `Spans` in the
answer and add up `DurationSeconds`. The recording in progress can be played as far
as it is written. To play a range that is still being recorded, add `"Follow": true`: the playlist then grows until `ToUtc`,
at most 10 minutes from now, and `Growing` in the answer is `true`. The timeline lists the newest minute when its file is
finished.

Add `"Quality": "low"` to play the camera's smaller stream, which is recorded next to the main one while
`Recording.LowQuality` is on and the camera has a second stream. Where the smaller stream is missing, as before it was
turned on, the main stream fills in, so a low playlist never has less video than a high one. `Qualities` in the answer lists
the qualities that the range has, with `BitsPerSecond`, and `Quality` the one the link plays. The dashboard and the app
pick Auto by default: high, and low while the video keeps waiting for data, back to high after a few minutes without
trouble.

## Motion and video without motion

A camera watches the parts of the picture in `MotionZones`: 144 characters, one for each cell of a grid of 16 columns and 9
rows, row by row from the top left, with `1` for a watched cell and `0` for an ignored one. `null` watches the whole picture,
and a text of only `1` is stored as `null`. A text of another length or with other characters, or with no `1`, is refused
with `400`. Motion is the share of the watched part that changed, so a small area makes movement in it count for more.

`MotionSensitivity` (1 to 100) sets that share: 25% at 1, 5% at 50, and 0.5% at 100. An event starts once motion has lasted
about a second.

`StillRetentionHours` keeps video without motion for fewer hours than `Recording.RetentionHours`. Older segments with no
motion event within `Recording.MotionPaddingSeconds` of them are deleted, and the rest stay for the full retention. `null`
keeps all video, and `0` keeps only video with motion. Segments recorded while motion detection was not running are never
deleted for this, and are marked by `MotionWatched` set to `false`. Saved clips are not affected. The timeline and playback
skip the gaps. `GET /api/v1/overview` counts this in `RecordingBytesNeeded` and `RecordingHoursAvailable`.

## Motion over time

`GET /api/v1/events/heatmap` measures motion per camera and time bucket. Only motion events count. The answer has `Buckets`
(each with `BucketStartUtc` and `BucketEndUtc`) and `Cameras`: one row for every camera, ordered by name and also when it had
no motion, with one cell per bucket. A cell has `Count`, the motion events that started in the bucket, `MotionSeconds`, the
seconds of motion in the bucket, and `PeakScore`. An event that started before the bucket counts its seconds in the bucket but
not its count, and an event that has not ended counts until now. `MaxMotionSeconds` is the largest cell, to scale colours.

The first bucket starts at `fromUtc` as given. Unlike `/events/summary`, the start is not moved to a whole bucket in UTC, so a
client can line the buckets up with its own hours and days: for example `fromUtc` at local midnight a week ago and
`bucketMinutes=360`. A start that is not before the end, or a range of more than 1000 buckets, is refused with `400`.

```json
{
  "FromUtc": "2026-01-31T08:00:00Z",
  "ToUtc": "2026-01-31T09:00:00Z",
  "BucketMinutes": 30,
  "MaxMotionSeconds": 95.5,
  "TotalCount": 3,
  "Buckets": [
    { "BucketStartUtc": "2026-01-31T08:00:00Z", "BucketEndUtc": "2026-01-31T08:30:00Z" },
    { "BucketStartUtc": "2026-01-31T08:30:00Z", "BucketEndUtc": "2026-01-31T09:00:00Z" }
  ],
  "Cameras": [
    {
      "CameraId": "cam_1",
      "CameraName": "Driveway",
      "TotalCount": 3,
      "TotalMotionSeconds": 120.5,
      "Cells": [
        { "Count": 2, "MotionSeconds": 25, "PeakScore": 0.41 },
        { "Count": 1, "MotionSeconds": 95.5, "PeakScore": 0.73 }
      ]
    },
    {
      "CameraId": "cam_2",
      "CameraName": "Porch",
      "TotalCount": 0,
      "TotalMotionSeconds": 0,
      "Cells": [
        { "Count": 0, "MotionSeconds": 0, "PeakScore": 0 },
        { "Count": 0, "MotionSeconds": 0, "PeakScore": 0 }
      ]
    }
  ]
}
```

## Lists

`GET /api/v1/cameras` and the other list routes return one page. `POST .../enumerate` does the same with the parameters in
the body.

| Parameter | Meaning |
|---|---|
| `maxResults` | Records per page, 1 to 1000 |
| `skip` | Records to skip |
| `continuationToken` | Token from the previous page. Use it instead of `skip` to read a long list |
| `ordering` | `CreatedDescending` (default), `CreatedAscending`, `NameAscending`, `NameDescending` |
| `createdAfterUtc`, `createdBeforeUtc` | Creation time range, ISO 8601 |
| `search` | Text to find in names and similar fields |

A page has `Objects` (the records), `TotalRecords`, `RecordsRemaining`, `EndOfResults`, and `ContinuationToken`.

## Video links

Browsers and video players cannot send a token, so video and pictures use temporary links. The calls in the
table above and `POST /api/v1/recordings/{id}/link` return a `Url` on the same server and its `ExpiresUtc`. Anyone who has
the link can open it until it expires or your session ends, so treat it like a password. The lifetime is
`Security.MediaLinkLifetimeMinutes` (4 hours by default).

Live video and playback are HLS. Recordings and clips are MP4 files and support byte ranges.

## Alerts

Alerts go to phones with the Wink app (through the Wink relay), to ntfy topics, and to webhooks. Phones are *devices* and
ntfy topics and webhooks are *channels*. Each one has its own cameras (`AllCameras`, or the list in `CameraIds`) and its own
`MotionAlerts` and `OfflineAlerts` switches. `OfflineAlerts` covers a camera that goes offline and the same camera coming
back. Every alert sent, or skipped, becomes a *delivery* with its outcome.

| To | Call |
|---|---|
| Register the phone the app runs on | `POST /api/v1/notifications/devices/register` |
| List, read, change, or remove phones | `GET`, `POST .../enumerate`, `GET`, `PUT`, `DELETE` on `/api/v1/notifications/devices[/{id}]` |
| See the cameras a phone chose | `GET /api/v1/notifications/devices/{id}/cameras` |
| Add, change, or delete ntfy topics and webhooks | `/api/v1/notifications/channels[/{id}]`, with `POST` to create |
| Send a test alert | `POST /api/v1/notifications/devices/{id}/test` or `POST /api/v1/notifications/channels/{id}/test` |
| See what was sent | `GET /api/v1/notifications/deliveries`, filtered by `eventId`, `cameraId`, `targetId`, `outcome`, and time |
| Check the relay | `GET /api/v1/notifications/relay` |
| Register with the relay, or make it forget this server | `POST` or `DELETE /api/v1/notifications/relay/register` |

The lists take the [paging parameters](#lists). Push tokens and channel secrets are encrypted and never returned: a phone
shows `TokenLastFour`, and a channel shows `SecretSet` and `SecretLastFour`.

### Registering a phone

The app calls this after sign-in, and again when its push token or its language changes:

```bash
curl -X POST http://127.0.0.1:8800/api/v1/notifications/devices/register \
  -H 'Authorization: Bearer TOKEN' -H 'Content-Type: application/json' \
  -d '{"PushToken":"ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]","Platform":"Ios","Name":"Sam'\''s iPhone","AppVersion":"0.2.0","Locale":"en"}'
```

`PushToken` is an Expo push token, at most 512 characters. A phone is found by its token: a new token returns `201`, and a
known one returns `200`, moves to the signed-in user, and keeps its cameras, switches, and quiet hours. `Locale` decides the
language of its alerts (12 languages, English for any other). When the relay is on and this server is registered, the
server registers the token with the relay too, and `RelayRegistered` becomes `true`.

`PUT /api/v1/notifications/devices/{id}` changes `Name`, `AllCameras`, `CameraIds`, `MotionAlerts`, `OfflineAlerts`,
`QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, and `Locale`. Quiet hours are minutes after midnight in the
household time zone (`Cameras.TimeZone`), 0 to 1439. Set both or neither. A start later than the end runs past midnight, so
1320 and 420 mean 22:00 to 07:00. `Locale` left out keeps what is there. With `AllCameras` false, `CameraIds` must list
at least one camera, because a phone with no cameras could never get an alert; the server answers `400` otherwise. With
`AllCameras` true, `CameraIds` left out keeps the list. Channels follow the same rule when they are created or changed.

`DELETE /api/v1/notifications/devices/{id}` removes the phone here and asks the relay to forget it. The app calls it when
someone signs out. A phone whose token Apple or Google no longer accepts turns inactive by itself, with `InactiveReason`
`TokenExpired`, and comes back when the app registers again.

A test alert (`POST .../test`) ignores quiet hours, pause, and the cooldown, and returns the delivery, whose `Outcome` says
whether it arrived:

| Outcome | Meaning |
|---|---|
| `Delivered` | The relay, ntfy, or the webhook accepted it. |
| `Failed` | It could not be sent. `Error` and `StatusCode` say why. |
| `Gone` | The phone's push token no longer works. |
| `RateLimited` | Too many alerts in a short time. |
| `Skipped` | Not sent, for example because of quiet hours, a pause, or the relay being off. `Error` says why. |

A delivery that did not arrive says why twice. `Error` is English detail for logs and people reading the API. `Reason` is
a fixed word for apps, which show it in the person's language, and falls back to `Error` for a word they do not know. A
delivered alert has neither. `ReasonUntilUtc` is the end of the pause or of the quiet hours for `Paused` and
`QuietHours`, and `StatusCode` the HTTP status for `HttpStatus`. A phone and a channel keep the reason of their last
failure in `LastFailureReason`, beside `LastFailure`.

| Reason | Meaning |
|---|---|
| `Paused` | The phone's alerts are paused until `ReasonUntilUtc`. |
| `QuietHours` | The phone is in its quiet hours until `ReasonUntilUtc`. |
| `RelayOff` | The relay is off in the settings, so phones get no alerts. |
| `RelayNotRegistered` | This server is not registered with the relay. |
| `SenderUnavailable` | This build of Wink cannot send this kind of alert. |
| `TokenUnreadable` | The phone's push token cannot be decrypted. The app registers it again when it opens. |
| `TokenExpired` | Apple or Google no longer accept the push token. The app registers again when it opens. |
| `RelayUnknownPhone` | The relay does not know the phone. The app registers again when it opens. |
| `RelayRegistrationFailed` | The relay could not register the phone. |
| `RelayRefused` | The relay refused the alert or could not send it. |
| `RelayUnreachable` | The relay could not be reached. |
| `RelayNoAnswer` | The relay answered without a result for the phone. |
| `RateLimited` | The relay, ntfy, or the webhook asked for fewer alerts. |
| `HttpStatus` | ntfy or the webhook answered with an HTTP error, in `StatusCode`. |
| `Timeout` | No answer within `Notifications.SendTimeoutMs`. |
| `Unreachable` | ntfy or the webhook could not be reached. |
| `NoTopic` | The ntfy channel has no topic. |
| `NotSent` | The alert was not sent, for example because the server was stopping. |
| `Unexpected` | Something else went wrong. `Error` has the detail. |

Wink may add reasons later, so treat an unknown one like `Unexpected`.

### The relay

`GET /api/v1/notifications/relay` returns `Enabled` (the setting `Notifications.Relay.Enable`), `Url`, `Registered`
(whether this server holds keys for the relay), `ServerId`, `LastContactUtc`, `LastError`, and `DeviceCount`, the phones
the relay knows for this server.

`POST /api/v1/notifications/relay/register` registers this server with the relay, stores the keys it gets in
`Notifications.Relay.AccessKey` and `Notifications.Relay.SecretKey`, and registers the phones that are already here. It is
safe to call again: a server that is already registered keeps its keys, registers any phone the relay does not know, and
returns `200` with the status, whose `LastError` says why when the relay cannot be reached.
`DELETE /api/v1/notifications/relay/register` tells the relay to delete this server and its phones, and clears the keys.
Both return the status. Otherwise, when the relay cannot be reached or refuses, they return an error whose `Message` says
why. The relay's own API is in [RELAY_REST_API.md](RELAY_REST_API.md).

### Webhooks

A webhook channel gets a `POST` with a JSON body for every alert:

```json
{
  "EventId": "evt_mxk2c4pa_Q1w2E3r4T5y6U7i8O9p",
  "EventType": "Motion",
  "CameraId": "cam_mxj8a1bc_Z9y8X7w6V5u4T3s2R1q",
  "CameraName": "Driveway",
  "StartUtc": "2026-12-14T02:14:05.221Z",
  "Title": "Driveway",
  "Body": "Motion at Driveway",
  "DashboardUrl": null,
  "SnapshotUrl": null
}
```

`EventType` is `Motion`, `CameraOffline`, `CameraOnline`, or `Test`. A test alert has `EventId`, `CameraId`, and
`CameraName` set to `null`. With `Notifications.IncludeCameraNames` off, `Title` is `Wink` and `Body` is `Motion detected`,
but `CameraName` is still there, because the webhook is yours. `DashboardUrl` and `SnapshotUrl` need
`Notifications.PublicUrl`, the address where people open the dashboard. `DashboardUrl` opens the event in Footage.
`SnapshotUrl` is the event's picture, for motion only, and works without signing in for `Notifications.WebhookLinkMinutes`
(60 by default).

The body is sent as compact JSON with `Content-Type: application/json`. When the channel has a secret, two headers come
with it:

| Header | Value |
|---|---|
| `X-Wink-Timestamp` | When the request was signed, in Unix seconds, such as `1797214446`. |
| `X-Wink-Signature` | The HMAC-SHA256 of the timestamp, a period, and the body, keyed with the channel secret, in lowercase hexadecimal: `hex(HMAC-SHA256(secret, timestamp + "." + body))`. |

A webhook that answers `2xx` counts as delivered. `408`, `429`, and `5xx` are retried (`Notifications.MaxAttempts`, 3 by
default, waiting 2 and then 8 seconds), and other answers are not. Redirects are not followed.

### Checking the signature

Compute the HMAC over the body bytes exactly as they arrived, before any JSON parser touches them, and compare in constant
time. Refuse a timestamp more than a few minutes old, so a recorded request cannot be sent again later.

```python
import hashlib
import hmac
import time

def is_from_wink(secret: str, headers, body: bytes, max_age: int = 300) -> bool:
    timestamp = headers.get("X-Wink-Timestamp", "")
    signature = headers.get("X-Wink-Signature", "")
    if not timestamp.isdigit() or abs(time.time() - int(timestamp)) > max_age:
        return False
    expected = hmac.new(secret.encode(), timestamp.encode() + b"." + body, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, signature)
```

```javascript
import { createHmac, timingSafeEqual } from 'node:crypto';

// headers with lowercase names, as Node gives them; body is the raw Buffer.
export function isFromWink(secret, headers, body, maxAge = 300) {
  const timestamp = headers['x-wink-timestamp'] ?? '';
  const signature = headers['x-wink-signature'] ?? '';
  if (!/^\d+$/.test(timestamp) || Math.abs(Date.now() / 1000 - Number(timestamp)) > maxAge) return false;
  const expected = createHmac('sha256', secret).update(`${timestamp}.`).update(body).digest('hex');
  return signature.length === expected.length && timingSafeEqual(Buffer.from(signature), Buffer.from(expected));
}
```

To test your code: the body above, without spaces or line breaks, with the secret `example-secret` and the timestamp
`1797214446`, has the signature `9674f516bf1d511c06e52b15bd91c97f3a65cf6bc073d0f00cbeeb69f4936829`.

### ntfy

An ntfy channel has the server in `Url` (such as `https://ntfy.sh`), the topic in `Topic` (1 to 64 letters, digits, hyphens,
and underscores), and an optional access token in `Secret`, sent as `Authorization: Bearer`. Anyone who knows a topic on
ntfy.sh can read it, so pick one that is hard to guess.

Wink publishes a JSON message to the server with `topic`, `title`, `message`, priority 4, `click` set to the event in the
dashboard when `Notifications.PublicUrl` is set, and the tag `rotating_light` for a camera that went offline. With
`AttachSnapshot` on, a motion alert waits up to `Notifications.SnapshotWaitSeconds` (5 by default) for the event's picture.
When the picture is ready, Wink sends it with a `PUT` to the topic, with the text in the query string. Otherwise it sends the
text alone.

<!-- Generated by assets/postman/generate.py. Do not edit below this line. -->

## System

Health, server information, and overview numbers.

### `HEAD /`

Check that the server answers. Returns 200 without a body.

Returns `200`.

### `GET /`

Server page. A small page with links to the API documentation.

Returns `200`.

### `GET /v1.0/api/health`

Server health. For container health checks. Needs no sign-in.

Returns `200` with `Status`, `Version`, `StartedUtc`, `UptimeSeconds`, `FfmpegAvailable`.

### `GET /v1.0/api/server-info`

Server information. Versions and which features are on.

Returns `200` with `Version`, `StartedUtc`, `UptimeSeconds`, `Runtime`, `OperatingSystem`, `FfmpegVersion`, `DatabaseType`, `SchemaVersion`, `RecordingEnabled`, `MotionEnabled`, `AnalysisEnabled`, `DiscoveryEnabled`, `RecordingRetentionHours`, `ClipRetentionDays`, `StorageDirectory`, `SettingsFile`, `LiveStreams`.

### `GET /api/v1/overview`

Overview numbers. Numbers for the home page.

Returns `200` with `CamerasTotal`, `CamerasOnline`, `CamerasOffline`, `CamerasNew`, `ClipsTotal`, `ClipBytes`, `EventsLast24Hours`, `EventsUnacknowledged`, `RecordingsTotal`, `RecordingBytes`, `FreeBytes`, `RecordingBytesPerHour`, `RecordingRetentionHours`, `RecordingBytesNeeded`, `RecordingBytesAvailable`, `RecordingHoursAvailable`.

## Sign-in

Session tokens.

### `POST /v1.0/token`

Sign in. Send details in the body, or in the headers x-email and x-password, or x-access-key and x-secret-key.

| Body field | Type |
|---|---|
| `Email` | string |
| `Password` | string |
| `AccessKey` | string |
| `SecretKey` | string |

Returns `201` with `Token`, `ExpiresUtc`, `SessionId`, `PrincipalName`.

### `GET /v1.0/token`

Check the token. Returns 204 when the token works.

Returns `204`.

### `DELETE /v1.0/token`

Sign out. Ends the current session.

Returns `204`.

### `GET /v1.0/token/details`

Who am I. Returns the caller. PasswordIsDefault is true while the first password is in use.

Returns `200` with `PrincipalType`, `PrincipalId`, `PrincipalName`, `Scheme`, `SessionId`, `ExpiresUtc`, `PasswordIsDefault`.

### `POST /v1.0/token/refresh`

Replace the token. Returns a new session and ends the current one.

Returns `201` with `Token`, `ExpiresUtc`, `SessionId`, `PrincipalName`.

### `POST /v1.0/token/password`

Change your password. Ends every session of the user, including the current one.

| Body field | Type |
|---|---|
| `CurrentPassword` | string |
| `NewPassword` | string |

Returns `204`.

## Cameras

Cameras, discovery, live view, and snapshots.

### `POST /api/v1/cameras/probe`

Read a camera over ONVIF. Returns the manufacturer, model, and stream URLs.

| Body field | Type |
|---|---|
| `CameraId` | string |
| `Hostname` | string |
| `OnvifPort` | integer |
| `Username` | string |
| `Password` | string |

Returns `200` with `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Profiles`.

Errors: `400`.

### `POST /api/v1/cameras/test`

Open a stream. Returns the codec and picture size, or why the stream could not be opened.

| Body field | Type |
|---|---|
| `CameraId` | string |
| `Url` | string |
| `Username` | string |
| `Password` | string |

Returns `200` with `Success`, `Message`, `VideoCodec`, `Width`, `Height`, `FramesPerSecond`, `AudioCodec`.

Errors: `400`.

### `GET /api/v1/cameras`

List cameras. Returns one page.

| Query parameter | Type |
|---|---|
| `status` | `Unknown`, `Online`, `Offline`, `NeedsSignIn`, `Disabled` |
| `active` | boolean |
| `isNew` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `400`.

### `POST /api/v1/cameras`

Create a camera. Recording starts at once when the camera is active.

| Body field | Type |
|---|---|
| `Name` | string |
| `Location` | string |
| `Manufacturer` | string |
| `Model` | string |
| `FirmwareVersion` | string |
| `SerialNumber` | string |
| `Hostname` | string |
| `OnvifPort` | integer |
| `Username` | string |
| `MainStreamUrl` | string |
| `SubStreamUrl` | string |
| `RecordingMode` | `Off`, `Continuous`, `Motion` |
| `AudioEnabled` | boolean |
| `MotionEnabled` | boolean |
| `MotionSensitivity` | integer |
| `MotionZones` | string |
| `StillRetentionHours` | integer |
| `AnalysisEnabled` | boolean |
| `Active` | boolean |
| `Password` | string |

Returns `201` with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `400`.

### `POST /api/v1/cameras/enumerate`

List cameras with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `400`.

### `POST /api/v1/cameras/clocks`

Set every camera clock. Saves the time zone of the household in settings, and sets the clock of every active camera to it. Wink then keeps them set when Cameras.KeepClocksSet is on.

| Body field | Type |
|---|---|
| `TimeZone` | string |

Returns `200`.

### `GET /api/v1/discovery`

Get the camera search status. Wink searches for cameras by itself and adds the ones it finds. NeedsNetwork is true when Wink cannot tell which network the cameras are on.

Returns `200` with `Enabled`, `Running`, `IntervalSeconds`, `LastRunUtc`, `CamerasSeen`, `CamerasAdded`, `Networks`, `NeedsNetwork`, `Message`.

### `POST /api/v1/discovery`

Search for cameras now. Waits up to 25 seconds for the search. Running is still true in the answer when the search takes longer.

Returns `200` with `Enabled`, `Running`, `IntervalSeconds`, `LastRunUtc`, `CamerasSeen`, `CamerasAdded`, `Networks`, `NeedsNetwork`, `Message`.

### `PUT /api/v1/discovery/networks`

Set the networks to search. Saves Discovery.Subnets in settings and searches. Networks are private IPv4 networks in CIDR form, /20 or smaller. An empty list removes them all.

| Body field | Type |
|---|---|
| `Networks` | array of string |

Returns `200` with `Enabled`, `Running`, `IntervalSeconds`, `LastRunUtc`, `CamerasSeen`, `CamerasAdded`, `Networks`, `NeedsNetwork`, `Message`.

Errors: `400`.

### `GET /api/v1/cameras/{id}`

Get a camera. Returns one record.

Returns `200` with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `404`.

### `PUT /api/v1/cameras/{id}`

Change a camera. Replaces the editable fields and restarts the camera. Leave Password null to keep it.

| Body field | Type |
|---|---|
| `Name` | string |
| `Location` | string |
| `Manufacturer` | string |
| `Model` | string |
| `FirmwareVersion` | string |
| `SerialNumber` | string |
| `Hostname` | string |
| `OnvifPort` | integer |
| `Username` | string |
| `MainStreamUrl` | string |
| `SubStreamUrl` | string |
| `RecordingMode` | `Off`, `Continuous`, `Motion` |
| `AudioEnabled` | boolean |
| `MotionEnabled` | boolean |
| `MotionSensitivity` | integer |
| `MotionZones` | string |
| `StillRetentionHours` | integer |
| `AnalysisEnabled` | boolean |
| `Active` | boolean |
| `Password` | string |

Returns `200` with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `400`.

### `DELETE /api/v1/cameras/{id}`

Delete a camera. Deletes the camera with its recordings, events, and snapshots. Saved clips are kept. A camera that is still on the network is found again: turn it off instead to hide it.

Returns `204`.

Errors: `404`.

### `GET /api/v1/cameras/{id}/timeline`

See what was recorded. Returns the parts of the range that have video, the events in it, and the oldest and newest video of the camera.

| Query parameter | Type |
|---|---|
| `fromUtc` | date-time |
| `toUtc` | date-time |

Returns `200` with `CameraId`, `FromUtc`, `ToUtc`, `OldestUtc`, `NewestUtc`, `SizeBytes`, `Spans`, `Events`.

### `POST /api/v1/cameras/{id}/playback`

Play recorded video. Returns a temporary HLS link that plays the recordings of the range one after the other. The range is one hour when ToUtc is missing, and two hours at most. Use Spans to turn the position of the player into a time. The recording in progress can be played as far as it is written. With Follow, the playlist of a range that is still being recorded grows until the end of the range, at most 10 minutes from now, and Growing says so. Quality low plays the camera's smaller stream, recorded when Recording.LowQuality is on, with the main stream where it is missing; Qualities lists what the range has, with bit rates.

| Body field | Type |
|---|---|
| `FromUtc` | date-time |
| `ToUtc` | date-time |
| `Follow` | boolean |
| `Quality` | string |

Returns `200` with `Url`, `ExpiresUtc`, `ContentType`, `FromUtc`, `ToUtc`, `Spans`, `Growing`, `Quality`, `Qualities`.

Errors: `400`, `404`.

### `GET /api/v1/cameras/{id}/device`

Read the camera itself. Asks the camera now, over ONVIF and its manufacturer's interface (Hikvision, Dahua, or Axis), for its details, the text on its picture, and its clock, and says what Wink can change.

Returns `200` with `CameraId`, `WebUrl`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `HardwareId`, `MacAddress`, `DeviceName`, `OnvifServices`, `Interfaces`, `Label`, `LabelInterface`, `ClockMode`, `ClockTimeZone`, `CameraTime`, `ClockInterface`, `TimeZone`, `LocalTime`, `ClockCorrect`, `Message`, `ReadUtc`.

### `PUT /api/v1/cameras/{id}/device`

Change the camera itself. Changes the text on the picture, and sets the clock to the time zone of the household. Leave Label null to keep it.

| Body field | Type |
|---|---|
| `Label` | string |
| `SetClock` | boolean |

Returns `200` with `CameraId`, `WebUrl`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `HardwareId`, `MacAddress`, `DeviceName`, `OnvifServices`, `Interfaces`, `Label`, `LabelInterface`, `ClockMode`, `ClockTimeZone`, `CameraTime`, `ClockInterface`, `TimeZone`, `LocalTime`, `ClockCorrect`, `Message`, `ReadUtc`.

Errors: `502`.

### `POST /api/v1/cameras/{id}/sign-in`

Sign in to a camera. Reads the manufacturer, model, and streams of the camera over ONVIF, saves them with the name and password, and starts recording.

| Body field | Type |
|---|---|
| `Name` | string |
| `Username` | string |
| `Password` | string |

Returns `200` with `Id`, `Name`, `Location`, `Manufacturer`, `Model`, `FirmwareVersion`, `SerialNumber`, `Hostname`, `DetectedHostname`, `EndpointId`, `OnvifPort`, `Username`, `MainStreamUrl`, `SubStreamUrl`, `RecordingMode`, `AudioEnabled`, `MotionEnabled`, `MotionSensitivity`, `MotionZones`, `StillRetentionHours`, `AnalysisEnabled`, `Status`, `StatusMessage`, `LastSeenUtc`, `IsNew`, `DiscoveredUtc`, `Active`, `CreatedUtc`, `LastUpdateUtc`, `WebUrl`, `HasPassword`.

Errors: `400`, `502`.

### `POST /api/v1/cameras/{id}/preview`

See a camera before setting it up. Signs in with the given user name and password without saving them, and returns a temporary HLS link to the low-resolution stream. Without a password, tries the stored one, or no sign-in. The stream stops when nobody watches or when the camera is set up.

| Body field | Type |
|---|---|
| `Username` | string |
| `Password` | string |

Returns `200` with `Url`, `ExpiresUtc`, `ContentType`.

Errors: `400`, `502`.

### `GET /api/v1/cameras/{id}/snapshot`

Take a picture. Returns a JPEG taken now.

Returns `200`.

Errors: `502`.

### `POST /api/v1/cameras/{id}/live`

Watch live. Starts the stream if needed and returns a temporary HLS link. Set quality to high for the full-quality stream. The stream stops when nobody watches.

| Query parameter | Type |
|---|---|
| `quality` | string |

Returns `200` with `Url`, `ExpiresUtc`, `ContentType`.

Errors: `502`.

## Recordings

Recorded video.

### `GET /api/v1/recordings`

List recordings. Returns one page.

| Query parameter | Type |
|---|---|
| `cameraId` | string |
| `hasMotion` | boolean |
| `motionWatched` | boolean |
| `fromUtc` | date-time |
| `toUtc` | date-time |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `HasMotion`, `MotionWatched`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `DELETE /api/v1/recordings`

Delete recorded video. Deletes every segment that overlaps the range, usually one minute each, so a little more than the range can go. Give a camera, a start, or an end. Events and saved clips are kept.

| Query parameter | Type |
|---|---|
| `cameraId` | string |
| `fromUtc` | date-time |
| `toUtc` | date-time |

Returns `200` with `DeletedCount`.

### `POST /api/v1/recordings/enumerate`

List recordings with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `HasMotion`, `MotionWatched`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/recordings/{id}`

Get a recording. Returns one record.

Returns `200` with `Id`, `CameraId`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `HasMotion`, `MotionWatched`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `DELETE /api/v1/recordings/{id}`

Delete a recording. Deletes the recording and its file. Saved clips are kept.

Returns `204`.

Errors: `404`.

### `POST /api/v1/recordings/{id}/link`

Get a link to a recording. Returns a temporary link to the MP4 file. Add ?download=true to the link to save the file.

Returns `200` with `Url`, `ExpiresUtc`, `ContentType`.

## Events

Motion and connection events.

### `GET /api/v1/events/summary`

Count events over time. Returns every bucket in the range, including empty ones. Defaults to the last 24 hours. At most 1000 buckets.

| Query parameter | Type |
|---|---|
| `cameraId` | string |
| `eventType` | `Motion`, `CameraOffline`, `CameraOnline`, `CameraDiscovered` |
| `acknowledged` | boolean |
| `fromUtc` | date-time |
| `toUtc` | date-time |
| `bucketMinutes` | integer |

Returns `200` with `BucketMinutes`, `TotalMotion`, `TotalStatus`, `Buckets`.

### `GET /api/v1/events/heatmap`

Measure motion per camera over time. Returns one row per camera, ordered by name and including cameras without motion, with one cell per bucket: the motion events that started in it, the seconds of motion in it, and the highest score. Only motion events count. The start is kept as given, so choose it to line buckets up with local hours or days. Defaults to the last 24 hours. At most 1000 buckets.

| Query parameter | Type |
|---|---|
| `fromUtc` | date-time |
| `toUtc` | date-time |
| `bucketMinutes` | integer |
| `cameraId` | string |

Returns `200` with `FromUtc`, `ToUtc`, `BucketMinutes`, `MaxMotionSeconds`, `TotalCount`, `Buckets`, `Cameras`.

Errors: `400`.

### `GET /api/v1/events`

List events. Returns one page.

| Query parameter | Type |
|---|---|
| `cameraId` | string |
| `eventType` | `Motion`, `CameraOffline`, `CameraOnline`, `CameraDiscovered` |
| `acknowledged` | boolean |
| `fromUtc` | date-time |
| `toUtc` | date-time |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `EventType`, `StartUtc`, `EndUtc`, `Score`, `Message`, `Summary`, `Acknowledged`, `AcknowledgedUtc`, `AcknowledgedBy`, `CreatedUtc`, `LastUpdateUtc`, `SnapshotUrl`.

Errors: `400`.

### `POST /api/v1/events/enumerate`

List events with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `EventType`, `StartUtc`, `EndUtc`, `Score`, `Message`, `Summary`, `Acknowledged`, `AcknowledgedUtc`, `AcknowledgedBy`, `CreatedUtc`, `LastUpdateUtc`, `SnapshotUrl`.

Errors: `400`.

### `GET /api/v1/events/{id}`

Get an event. Returns one record.

Returns `200` with `Id`, `CameraId`, `EventType`, `StartUtc`, `EndUtc`, `Score`, `Message`, `Summary`, `Acknowledged`, `AcknowledgedUtc`, `AcknowledgedBy`, `CreatedUtc`, `LastUpdateUtc`, `SnapshotUrl`.

Errors: `404`.

### `DELETE /api/v1/events/{id}`

Delete an event. Deletes the event and its snapshot. Recordings are kept.

Returns `204`.

Errors: `404`.

### `PUT /api/v1/events/{id}/acknowledged`

Mark an event as reviewed. Set Acknowledged to false to undo.

| Body field | Type |
|---|---|
| `Acknowledged` | boolean |

Returns `200` with `Id`, `CameraId`, `EventType`, `StartUtc`, `EndUtc`, `Score`, `Message`, `Summary`, `Acknowledged`, `AcknowledgedUtc`, `AcknowledgedBy`, `CreatedUtc`, `LastUpdateUtc`, `SnapshotUrl`.

Errors: `400`.

## Media

Temporary links to video and pictures.

### `GET /api/v1/media/{ticket}/snapshot.jpg`

Open a snapshot link. The link comes from SnapshotUrl on an event.

Returns `200`.

### `GET /api/v1/media/{ticket}/recording.mp4`

Open a recording link. The link comes from POST /api/v1/recordings/{id}/link. Supports byte ranges.

| Query parameter | Type |
|---|---|
| `download` | boolean |

Returns `200`.

Returns `206`.

### `GET /api/v1/media/{ticket}/clip.mp4`

Open a clip link. The link comes from POST /api/v1/clips/{id}/link. Supports byte ranges.

| Query parameter | Type |
|---|---|
| `download` | boolean |

Returns `200`.

Returns `206`.

### `GET /api/v1/media/{ticket}/playback/{file}`

Open a playback link. The link comes from POST /api/v1/cameras/{id}/playback. Returns the playlist, or byte ranges of the recordings in it.

Returns `200`.

### `GET /api/v1/media/{ticket}/live/{file}`

Open a live link. The link comes from POST /api/v1/cameras/{id}/live.

Returns `200`.

## Clips

Parts of recordings that were saved.

### `GET /api/v1/clips`

List clips. Returns one page.

| Query parameter | Type |
|---|---|
| `cameraId` | string |
| `status` | `Processing`, `Ready`, `Failed` |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/clips`

Save a clip. Copies part of the recordings of a camera into one MP4 file, without converting it. The clip is made in the background: read it again until Status is Ready. It starts at the key frame before StartUtc, which can be a few seconds early.

| Body field | Type |
|---|---|
| `CameraId` | string |
| `StartUtc` | date-time |
| `EndUtc` | date-time |
| `Name` | string |

Returns `201` with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/clips/enumerate`

List clips with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/clips/{id}`

Get a clip. Returns one record.

Returns `200` with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/clips/{id}`

Rename a clip. Changes the name. Other fields are ignored.

| Body field | Type |
|---|---|
| `Name` | string |

Returns `200` with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `DELETE /api/v1/clips/{id}`

Delete a clip. Deletes the clip and its file. The recordings it came from are not changed.

Returns `204`.

Errors: `404`.

### `POST /api/v1/clips/{id}/link`

Get a link to a clip. Returns a temporary link to the MP4 file. Add ?download=true to the link to save the file.

Returns `200` with `Url`, `ExpiresUtc`, `ContentType`.

### `POST /api/v1/clips/{id}/share`

Share a clip. Makes a public link to the clip. Anyone with the link can watch and download the clip without signing in, at /share/{ShareToken} on the dashboard. A clip that is already shared keeps its link. A clip can be shared while it is being saved.

Returns `200` with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`, `404`.

### `DELETE /api/v1/clips/{id}/share`

Stop sharing a clip. The public link stops working at once. Sharing the clip again makes a new link.

Returns `200` with `Id`, `CameraId`, `CameraName`, `Name`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `StatusMessage`, `CreatedBy`, `ShareToken`, `SharedUtc`, `ExpiresUtc`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

## Shared clips

Public links to clips. They need no sign-in.

### `GET /api/v1/shared/{key}`

Open a public link. The key comes from ShareToken on a clip, after POST /api/v1/clips/{id}/share. Needs no sign-in.

Returns `200` with `Name`, `CameraName`, `StartUtc`, `EndUtc`, `DurationMs`, `SizeBytes`, `Status`, `ExpiresUtc`, `VideoUrl`.

Errors: `404`.

### `GET /api/v1/shared/{key}/clip.mp4`

Open the video of a public link. Needs no sign-in. Supports byte ranges.

| Query parameter | Type |
|---|---|
| `download` | boolean |

Returns `200`.

Returns `206`.

Errors: `404`.

## Identity

Users, API keys, and sessions.

### `GET /api/v1/users`

List users. Returns one page.

| Query parameter | Type |
|---|---|
| `active` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `Email`, `FirstName`, `LastName`, `PasswordIsDefault`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/users`

Create a user. Password is required and is never returned.

| Body field | Type |
|---|---|
| `Email` | string |
| `FirstName` | string |
| `LastName` | string |
| `Active` | boolean |
| `Password` | string |

Returns `201` with `Id`, `Email`, `FirstName`, `LastName`, `PasswordIsDefault`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/users/enumerate`

List users with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `Email`, `FirstName`, `LastName`, `PasswordIsDefault`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/credentials`

List credentials. Returns one page.

| Query parameter | Type |
|---|---|
| `userId` | string |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `Name`, `AccessKey`, `SecretLastFour`, `ExpiresUtc`, `LastUsedUtc`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/credentials`

Create a credential. The secret key is returned only once.

| Body field | Type |
|---|---|
| `UserId` | string |
| `Name` | string |
| `ExpiresUtc` | date-time |

Returns `201` with `Credential`, `SecretKey`.

Errors: `400`.

### `POST /api/v1/credentials/enumerate`

List credentials with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `Name`, `AccessKey`, `SecretLastFour`, `ExpiresUtc`, `LastUsedUtc`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/sessions`

List sessions. Returns one page.

| Query parameter | Type |
|---|---|
| `userId` | string |
| `active` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `CredentialId`, `PrincipalType`, `Scheme`, `SourceIp`, `UserAgent`, `ExpiresUtc`, `LastUsedUtc`, `RevokedUtc`, `RevocationReason`, `Active`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/sessions/enumerate`

List sessions with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `CredentialId`, `PrincipalType`, `Scheme`, `SourceIp`, `UserAgent`, `ExpiresUtc`, `LastUsedUtc`, `RevokedUtc`, `RevocationReason`, `Active`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/users/{id}`

Get a user. Returns one record.

Returns `200` with `Id`, `Email`, `FirstName`, `LastName`, `PasswordIsDefault`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/users/{id}`

Change a user. Leave Password null to keep it. A new password, or turning the user off, ends its sessions.

| Body field | Type |
|---|---|
| `Email` | string |
| `FirstName` | string |
| `LastName` | string |
| `Active` | boolean |
| `Password` | string |

Returns `200` with `Id`, `Email`, `FirstName`, `LastName`, `PasswordIsDefault`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `DELETE /api/v1/users/{id}`

Delete a user. Deletes the user with its credentials and sessions.

Returns `204`.

Errors: `404`.

### `GET /api/v1/credentials/{id}`

Get a credential. Returns one record.

Returns `200` with `Id`, `UserId`, `Name`, `AccessKey`, `SecretLastFour`, `ExpiresUtc`, `LastUsedUtc`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/credentials/{id}`

Change a credential. Changes the name, expiry, and active flag.

| Body field | Type |
|---|---|
| `UserId` | string |
| `Name` | string |
| `Active` | boolean |

Returns `200` with `Id`, `UserId`, `Name`, `AccessKey`, `SecretLastFour`, `ExpiresUtc`, `LastUsedUtc`, `Active`, `IsProtected`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `DELETE /api/v1/credentials/{id}`

Delete a credential. Deletes the credential with its sessions.

Returns `204`.

Errors: `404`.

### `GET /api/v1/sessions/{id}`

Get a session. Returns one record.

Returns `200` with `Id`, `UserId`, `CredentialId`, `PrincipalType`, `Scheme`, `SourceIp`, `UserAgent`, `ExpiresUtc`, `LastUsedUtc`, `RevokedUtc`, `RevocationReason`, `Active`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `DELETE /api/v1/sessions/{id}`

Delete a session. Revokes the session. The record is kept for a week after it expires.

Returns `204`.

Errors: `404`.

## AI

AI endpoints and harnesses for later use.

### `GET /api/v1/ai/catalog`

List AI providers. Returns every provider and harness that a connection can use, with its fields.

Returns `200` with `Providers`.

### `GET /api/v1/ai/connections`

List connections. Returns one page.

| Query parameter | Type |
|---|---|
| `kind` | `Endpoint`, `Harness` |
| `active` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Kind`, `Provider`, `Model`, `Active`, `Fields`, `SecretNames`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/ai/connections`

Create a connection. The catalog lists the names of Fields and Secrets for each provider. Secrets are encrypted and never returned.

| Body field | Type |
|---|---|
| `Secrets` | object |
| `Name` | string |
| `Kind` | `Endpoint`, `Harness` |
| `Provider` | `OpenAi`, `OpenAiCompatible`, `AzureOpenAi`, `Anthropic`, `Gemini`, `VertexAi`, `Bedrock`, `XAi`, `Ollama`, `OllamaCloud`, `Cohere`, `VoyageAi`, `Tei`, `TypeSafe`, `ClaudeCode`, `Codex`, `GeminiCli`, `CursorCli`, `Mux`, `Pi`, `OpenCode` |
| `Model` | string |
| `Active` | boolean |
| `Fields` | object |

Returns `201` with `Id`, `Name`, `Kind`, `Provider`, `Model`, `Active`, `Fields`, `SecretNames`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/ai/connections/enumerate`

List connections with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Kind`, `Provider`, `Model`, `Active`, `Fields`, `SecretNames`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/ai/connections/{id}`

Get a connection. Returns one record.

Returns `200` with `Id`, `Name`, `Kind`, `Provider`, `Model`, `Active`, `Fields`, `SecretNames`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/ai/connections/{id}`

Change a connection. Replaces everything except Secrets: a secret that is left out is kept, and null removes it. All secrets must be sent again when the address or the provider changes.

| Body field | Type |
|---|---|
| `Secrets` | object |
| `Name` | string |
| `Kind` | `Endpoint`, `Harness` |
| `Provider` | `OpenAi`, `OpenAiCompatible`, `AzureOpenAi`, `Anthropic`, `Gemini`, `VertexAi`, `Bedrock`, `XAi`, `Ollama`, `OllamaCloud`, `Cohere`, `VoyageAi`, `Tei`, `TypeSafe`, `ClaudeCode`, `Codex`, `GeminiCli`, `CursorCli`, `Mux`, `Pi`, `OpenCode` |
| `Model` | string |
| `Active` | boolean |
| `Fields` | object |

Returns `200` with `Id`, `Name`, `Kind`, `Provider`, `Model`, `Active`, `Fields`, `SecretNames`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`, `404`.

### `DELETE /api/v1/ai/connections/{id}`

Delete a connection. Deletes the connection with its secrets.

Returns `204`.

Errors: `404`.

### `POST /api/v1/ai/connections/{id}/test`

Test a connection. Checks that the endpoint answers and accepts its credentials, or that the harness is installed and signed in. A failed test also returns 200, with Success false.

Returns `200` with `Success`, `Message`, `DurationMs`.

Errors: `404`.

## Audit

Security events.

### `GET /api/v1/audit`

List audit records. Returns one page.

| Query parameter | Type |
|---|---|
| `eventType` | `LoginSuccess`, `LoginFailure`, `Logout`, `SessionRevoked`, `AuthorizationDenied`, `IdentityChanged`, `SettingsChanged`, `ServerRestart` |
| `outcome` | `Success`, `Failure`, `Denied` |
| `principalId` | string |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `EventType`, `Outcome`, `PrincipalType`, `PrincipalId`, `PrincipalName`, `ResourceType`, `Operation`, `ResourceId`, `Reason`, `SourceIp`, `RequestId`, `Method`, `Path`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/audit/enumerate`

List audit records with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `EventType`, `Outcome`, `PrincipalType`, `PrincipalId`, `PrincipalName`, `ResourceType`, `Operation`, `ResourceId`, `Reason`, `SourceIp`, `RequestId`, `Method`, `Path`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/audit/{id}`

Get an audit record. Returns one record.

Returns `200` with `Id`, `EventType`, `Outcome`, `PrincipalType`, `PrincipalId`, `PrincipalName`, `ResourceType`, `Operation`, `ResourceId`, `Reason`, `SourceIp`, `RequestId`, `Method`, `Path`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

## Settings

Server settings and restart.

### `GET /v1.0/settings`

Get settings. Secrets are masked. Fields says which values need a restart, are secret, are read-only, or come from the environment.

Returns `200` with `Settings`, `Fields`, `RestartRequired`, `SettingsFile`.

### `PUT /v1.0/settings`

Change settings. Send the whole object. Send masked secrets back unchanged to keep them. Cameras restart when recording or motion settings change.

Body: the `Settings` object from `GET /v1.0/settings`.

Returns `200` with `Settings`, `Fields`, `RestartRequired`, `SettingsFile`.

Errors: `400`.

### `POST /v1.0/restart`

Restart the server. The process exits after it answers. Docker or the service manager starts it again.

Returns `202` with `Accepted`, `Message`.

## Request History

Captured requests.

### `GET /v1.0/api/request-history/summary`

Count requests over time. Returns every bucket in the range, including empty ones. Defaults to the last 24 hours. At most 1000 buckets.

| Query parameter | Type |
|---|---|
| `principalId` | string |
| `method` | string |
| `statusCode` | integer |
| `isSuccess` | boolean |
| `pathContains` | string |
| `fromUtc` | date-time |
| `toUtc` | date-time |
| `bucketMinutes` | integer |

Returns `200` with `TotalCount`, `TotalSuccess`, `TotalFailure`, `AverageDurationMs`, `BucketMinutes`, `Buckets`.

### `GET /v1.0/api/request-history`

List captured requests. Returns one page.

| Query parameter | Type |
|---|---|
| `principalId` | string |
| `method` | string |
| `statusCode` | integer |
| `isSuccess` | boolean |
| `pathContains` | string |
| `fromUtc` | date-time |
| `toUtc` | date-time |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `RequestId`, `PrincipalId`, `PrincipalName`, `Method`, `Path`, `Url`, `StatusCode`, `Success`, `DurationMs`, `SourceIp`, `RequestContentType`, `ResponseContentType`, `RequestHeaders`, `RequestBody`, `RequestBodyBytes`, `RequestBodyTruncated`, `ResponseHeaders`, `ResponseBody`, `ResponseBodyBytes`, `ResponseBodyTruncated`, `CreatedUtc`, `CompletedUtc`.

Errors: `400`.

### `DELETE /v1.0/api/request-history`

Delete captured requests. Deletes every request that matches the filters, or all of them without filters.

| Query parameter | Type |
|---|---|
| `principalId` | string |
| `method` | string |
| `statusCode` | integer |
| `isSuccess` | boolean |
| `pathContains` | string |
| `fromUtc` | date-time |
| `toUtc` | date-time |

Returns `200` with `DeletedCount`.

### `POST /v1.0/api/request-history/enumerate`

List captured requests with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `RequestId`, `PrincipalId`, `PrincipalName`, `Method`, `Path`, `Url`, `StatusCode`, `Success`, `DurationMs`, `SourceIp`, `RequestContentType`, `ResponseContentType`, `RequestHeaders`, `RequestBody`, `RequestBodyBytes`, `RequestBodyTruncated`, `ResponseHeaders`, `ResponseBody`, `ResponseBodyBytes`, `ResponseBodyTruncated`, `CreatedUtc`, `CompletedUtc`.

Errors: `400`.

### `GET /v1.0/api/request-history/{id}`

Get a request. Returns one record.

Returns `200` with `Id`, `RequestId`, `PrincipalId`, `PrincipalName`, `Method`, `Path`, `Url`, `StatusCode`, `Success`, `DurationMs`, `SourceIp`, `RequestContentType`, `ResponseContentType`, `RequestHeaders`, `RequestBody`, `RequestBodyBytes`, `RequestBodyTruncated`, `ResponseHeaders`, `ResponseBody`, `ResponseBodyBytes`, `ResponseBodyTruncated`, `CreatedUtc`, `CompletedUtc`.

Errors: `404`.

### `DELETE /v1.0/api/request-history/{id}`

Delete a request. Deletes one captured request.

Returns `204`.

Errors: `404`.

## Alerts

Phones, ntfy and webhook channels, alert deliveries, and the relay.

### `POST /api/v1/notifications/devices/register`

Register this phone for alerts. Called by the Wink app after sign-in and whenever its push token or language changes. A phone is found by its push token: a known phone is refreshed and moves to the signed-in user, and keeps its cameras, switches, and quiet hours. When the relay is on and this server is registered with it, the phone is registered at the relay too; if the relay cannot take it, the registration here still succeeds and the error is the phone's LastFailure. Returns 201 for a new phone and 200 for a known one. The push token is encrypted and never returned.

| Body field | Type |
|---|---|
| `PushToken` | string |
| `Platform` | `Ios`, `Android` |
| `Name` | string |
| `AppVersion` | string |
| `Locale` | string |

Returns `200` with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Returns `201` with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/notifications/devices`

List devices. Returns one page.

| Query parameter | Type |
|---|---|
| `userId` | string |
| `platform` | `Ios`, `Android` |
| `cameraId` | string |
| `active` | boolean |
| `relayRegistered` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/notifications/devices/enumerate`

List devices with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/notifications/channels`

List channels. Returns one page.

| Query parameter | Type |
|---|---|
| `type` | `Ntfy`, `Webhook` |
| `cameraId` | string |
| `active` | boolean |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Type`, `Url`, `Topic`, `SecretSet`, `SecretLastFour`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `AttachSnapshot`, `Active`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/notifications/channels`

Create a channel. An ntfy topic or a webhook. Secret is the ntfy access token or the webhook signing secret, and a webhook may have none. It is encrypted and never returned. With AllCameras false, CameraIds must list at least one camera.

| Body field | Type |
|---|---|
| `Name` | string |
| `Type` | `Ntfy`, `Webhook` |
| `Url` | string |
| `Topic` | string |
| `AllCameras` | boolean |
| `CameraIds` | array of string |
| `MotionAlerts` | boolean |
| `OfflineAlerts` | boolean |
| `AttachSnapshot` | boolean |
| `Active` | boolean |

Returns `201` with `Id`, `Name`, `Type`, `Url`, `Topic`, `SecretSet`, `SecretLastFour`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `AttachSnapshot`, `Active`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `POST /api/v1/notifications/channels/enumerate`

List channels with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `Name`, `Type`, `Url`, `Topic`, `SecretSet`, `SecretLastFour`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `AttachSnapshot`, `Active`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`.

### `GET /api/v1/notifications/deliveries`

List deliveries. Returns one page.

| Query parameter | Type |
|---|---|
| `eventId` | string |
| `cameraId` | string |
| `targetId` | string |
| `outcome` | `Delivered`, `Failed`, `Gone`, `RateLimited`, `Skipped` |
| `eventType` | `Motion`, `CameraOffline`, `CameraOnline`, `Test` |

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `Id`, `EventId`, `CameraId`, `CameraName`, `EventType`, `TargetType`, `TargetId`, `TargetName`, `Sender`, `Outcome`, `StatusCode`, `Error`, `Reason`, `ReasonUntilUtc`, `Attempts`, `DurationMs`, `CreatedUtc`.

Errors: `400`.

### `POST /api/v1/notifications/deliveries/enumerate`

List deliveries with a query in the body. Returns one page. Takes the same filters as the GET route.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `Id`, `EventId`, `CameraId`, `CameraName`, `EventType`, `TargetType`, `TargetId`, `TargetName`, `Sender`, `Outcome`, `StatusCode`, `Error`, `Reason`, `ReasonUntilUtc`, `Attempts`, `DurationMs`, `CreatedUtc`.

Errors: `400`.

### `GET /api/v1/notifications/relay`

Get the relay status. Whether the relay is on and this server is registered with it, this server's identifier at the relay, when the relay last answered, the last error, and how many phones the relay knows. While the relay is on and this server is registered, the relay's record is asked for at most every 30 seconds. A relay that cannot be reached is shown in LastError, not as an error status.

Returns `200` with `Enabled`, `Url`, `Registered`, `ServerId`, `LastContactUtc`, `LastError`, `DeviceCount`.

### `POST /api/v1/notifications/relay/register`

Register with the relay. Registers this server with the relay, stores the keys, and registers every active phone. Idempotent: a server that already has keys keeps them, registers any active phone the relay does not know, and reads the status again, with LastError set when the relay cannot be reached. The relay must be on.

Returns `200` with `Enabled`, `Url`, `Registered`, `ServerId`, `LastContactUtc`, `LastError`, `DeviceCount`.

Errors: `502`.

### `DELETE /api/v1/notifications/relay/register`

Leave the relay. Tells the relay to forget this server and its phones, then clears the keys and every phone's link to the relay. Keys the relay no longer accepts and a server it no longer knows are not errors. Idempotent.

Returns `200` with `Enabled`, `Url`, `Registered`, `ServerId`, `LastContactUtc`, `LastError`, `DeviceCount`.

Errors: `502`.

### `GET /api/v1/notifications/devices/{id}`

Get a phone. Returns one record.

Returns `200` with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/notifications/devices/{id}`

Change a phone. Name, cameras, motion and offline switches, quiet hours, pause, and language. With AllCameras false, CameraIds must list at least one camera; with AllCameras true, CameraIds left out or null keeps the current list. Locale left out keeps the current language.

| Body field | Type |
|---|---|
| `Name` | string |
| `AllCameras` | boolean |
| `CameraIds` | array of string |
| `MotionAlerts` | boolean |
| `OfflineAlerts` | boolean |
| `QuietStartMinute` | integer |
| `QuietEndMinute` | integer |
| `PausedUntilUtc` | date-time |

Returns `200` with `Id`, `UserId`, `UserName`, `Name`, `Platform`, `TokenLastFour`, `AppVersion`, `Locale`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `QuietStartMinute`, `QuietEndMinute`, `PausedUntilUtc`, `RelayRegistered`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `Active`, `InactiveReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`, `404`.

### `DELETE /api/v1/notifications/devices/{id}`

Delete a phone. Removes the phone and its camera list, here and at the relay. The app calls it at sign-out.

Returns `204`.

Errors: `404`.

### `POST /api/v1/notifications/devices/{id}/test`

Send a test alert to a phone. Sends at once, ignoring quiet hours, pause, and whether the phone is active. Returns the delivery, which says whether it arrived, and when it did not, why: Reason for apps and Error in English.

Returns `200` with `Id`, `EventId`, `CameraId`, `CameraName`, `EventType`, `TargetType`, `TargetId`, `TargetName`, `Sender`, `Outcome`, `StatusCode`, `Error`, `Reason`, `ReasonUntilUtc`, `Attempts`, `DurationMs`, `CreatedUtc`.

Errors: `404`.

### `GET /api/v1/notifications/devices/{id}/cameras`

List a phone's cameras. The cameras chosen for the phone, used when AllCameras is false. Returns one page.

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `CameraId`, `CameraName`.

Errors: `404`.

### `POST /api/v1/notifications/devices/{id}/cameras/enumerate`

List a phone's cameras with a query in the body. Returns one page.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `CameraId`, `CameraName`.

Errors: `404`.

### `GET /api/v1/notifications/channels/{id}`

Get a channel. Returns one record.

Returns `200` with `Id`, `Name`, `Type`, `Url`, `Topic`, `SecretSet`, `SecretLastFour`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `AttachSnapshot`, `Active`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `404`.

### `PUT /api/v1/notifications/channels/{id}`

Change a channel. Replaces everything except Secret and CameraIds. Secret left out keeps it, null removes it, and text replaces it. The ntfy access token must be sent again when the ntfy server changes. With AllCameras false, CameraIds must list at least one camera; with AllCameras true, CameraIds left out or null keeps the current list.

| Body field | Type |
|---|---|
| `Name` | string |
| `Type` | `Ntfy`, `Webhook` |
| `Url` | string |
| `Topic` | string |
| `AllCameras` | boolean |
| `CameraIds` | array of string |
| `MotionAlerts` | boolean |
| `OfflineAlerts` | boolean |
| `AttachSnapshot` | boolean |
| `Active` | boolean |

Returns `200` with `Id`, `Name`, `Type`, `Url`, `Topic`, `SecretSet`, `SecretLastFour`, `AllCameras`, `CameraCount`, `MotionAlerts`, `OfflineAlerts`, `AttachSnapshot`, `Active`, `LastDeliveredUtc`, `LastFailureUtc`, `LastFailure`, `LastFailureReason`, `CreatedUtc`, `LastUpdateUtc`.

Errors: `400`, `404`.

### `DELETE /api/v1/notifications/channels/{id}`

Delete a channel. Deletes the channel with its secret and camera list.

Returns `204`.

Errors: `404`.

### `POST /api/v1/notifications/channels/{id}/test`

Send a test alert to a channel. Sends at once, even when the channel is off. Returns the delivery, which says whether it arrived, and when it did not, why: Reason for apps and Error in English.

Returns `200` with `Id`, `EventId`, `CameraId`, `CameraName`, `EventType`, `TargetType`, `TargetId`, `TargetName`, `Sender`, `Outcome`, `StatusCode`, `Error`, `Reason`, `ReasonUntilUtc`, `Attempts`, `DurationMs`, `CreatedUtc`.

Errors: `404`.

### `GET /api/v1/notifications/channels/{id}/cameras`

List a channel's cameras. The cameras chosen for the channel, used when AllCameras is false. Returns one page.

Also takes the [paging parameters](#lists).

Returns `200` and a [page](#lists) of records with `CameraId`, `CameraName`.

Errors: `404`.

### `POST /api/v1/notifications/channels/{id}/cameras/enumerate`

List a channel's cameras with a query in the body. Returns one page.

Body: the query parameters of the `GET` route, with their names in PascalCase.

Returns `200` and a [page](#lists) of records with `CameraId`, `CameraName`.

Errors: `404`.

### `GET /api/v1/notifications/deliveries/{id}`

Get a delivery. Returns one record.

Returns `200` with `Id`, `EventId`, `CameraId`, `CameraName`, `EventType`, `TargetType`, `TargetId`, `TargetName`, `Sender`, `Outcome`, `StatusCode`, `Error`, `Reason`, `ReasonUntilUtc`, `Attempts`, `DurationMs`, `CreatedUtc`.

Errors: `404`.
