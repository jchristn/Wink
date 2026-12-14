# Wink relay REST API

The Wink relay carries alerts from a household's Wink server to the Wink app on phones. It passes each alert to Expo's push
service, which hands it to Apple or Google. The publisher runs one relay, at `https://relay.usewink.net`. Households never
run it, and people who use Wink never call it: their Wink server does, through the C# client in
[`sdk/csharp`](sdk/csharp/README.md), once someone turns the relay on in the dashboard.

Read this if you are writing a relay client in a language other than C#, or if you run the relay and need its admin routes
(the runbook is [`docker/relay/README.md`](docker/relay/README.md)). Everything here comes from the relay's code and its
OpenAPI document, which the relay serves at `/openapi.json`. Locally the relay listens on `http://127.0.0.1:8900`, and
[TESTING.md](TESTING.md#the-relay) says how to start it.

## Who may call what

There are three kinds of caller, and each route accepts exactly one of them.

| Caller | How it authenticates | Routes |
|---|---|---|
| Anyone | Nothing | `GET /`, `HEAD /`, `GET /v1.0/api/health`, `GET /openapi.json`, and `POST /v1.0/servers` (registration) |
| A Wink server | A signed request: `x-access-key`, `x-date`, `x-nonce`, `x-signature` | Everything under `/v1.0/servers/self`, `/v1.0/devices`, and `/v1.0/notifications` |
| The publisher | `x-api-key` with the admin key | `/api/v1/...`, `/v1.0/settings`, `/v1.0/restart`, `/v1.0/api/request-history` |

A server's request that carries the admin key, or an admin request that is signed, gets `403`. A request that carries
both schemes at once gets `400`. The relay never accepts a secret key sent as it is: `x-secret-key` gets `401`. When the
relay has no admin key configured, the admin routes are off and answer `401`.

On `relay.usewink.net`, Caddy answers `404` for the admin routes and `/swagger` unless the call comes from the relay's own
host, so the publisher makes admin calls over SSH. `/openapi.json` stays public.

A server sees only its own phones. Every device lookup is filtered by the calling server, so another server's device ID
answers `NotFound`, never someone else's record.

## Signing a request

A server gets its keys once, from `POST /v1.0/servers`: an access key (`access_` and 32 letters and digits) and a secret
key (`secret_` and 48 more). The secret key never travels again. Every later request carries four headers:

| Header | Value |
|---|---|
| `x-access-key` | The access key. |
| `x-date` | The time of signing, RFC 3339, in UTC: `2026-12-14T21:14:00Z`. An offset such as `+00:00` is accepted too. It must be within 300 seconds of the relay's clock (`Security.ClockSkewSeconds`). |
| `x-nonce` | At least 16 random bytes in base64url without padding: 22 to 128 characters of `A-Z a-z 0-9 - _`. A new one for every request. The relay refuses a nonce it has already seen from that access key. |
| `x-signature` | The signature, built as below. |

The signature covers a canonical request: six lines joined with a single `\n`, with no `\n` after the last one.

1. The method in capitals, such as `POST`.
2. The path as sent, without the query, such as `/v1.0/devices`.
3. The canonical query, or an empty line when there is none.
4. The value of `x-date`, exactly as sent.
5. The value of `x-nonce`, exactly as sent.
6. The SHA-256 of the body bytes as sent, in lowercase hexadecimal. A request without a body hashes nothing, which gives
   `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`.

To build the canonical query, split the query string on `&` and each part at its first `=` (a part without `=` has an
empty value). Percent-decode every name and value, reading `+` as a space, and encode them again by RFC 3986: only
`A-Z a-z 0-9 - _ . ~` stay as they are, and a space becomes `%20`. Sort the pairs by name, then by value, comparing bytes,
and join them as `name=value` with `&`. So `c&b=x+y&a=2&a=1` becomes `a=1&a=2&b=x%20y&c=`, and
`platform=Ios&maxResults=10` becomes `maxResults=10&platform=Ios`.

The signature is the HMAC-SHA256 of the canonical request's UTF-8 bytes, keyed with the secret key's UTF-8 bytes, written in
base64url without padding. It is always 43 characters.

### A worked example

Take the secret key `secret_example` and this request, which registers a phone:

```
POST /v1.0/devices
Content-Type: application/json

{"Platform":"Ios","Token":"ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]"}
```

signed at `2026-12-14T21:14:00Z` with the nonce `bm9uY2Utbm9uY2Utbm9uY2U`. The body is 70 bytes with no newline at the end,
and its SHA-256 is `51a5d0b112d1cbf36888883ec6030b17924fc885c63989aeebb455be0db784ca`. The canonical request is:

```
POST
/v1.0/devices

2026-12-14T21:14:00Z
bm9uY2Utbm9uY2Utbm9uY2U
51a5d0b112d1cbf36888883ec6030b17924fc885c63989aeebb455be0db784ca
```

The third line is empty because there is no query. The signature is `iFVE4FXlzdUov2RRFP4UOK6iUp5VKL7LDgI40GGqOjY`, and the
request goes out as:

```
POST /v1.0/devices HTTP/1.1
Host: relay.usewink.net
Content-Type: application/json
x-access-key: access_...
x-date: 2026-12-14T21:14:00Z
x-nonce: bm9uY2Utbm9uY2Utbm9uY2U
x-signature: iFVE4FXlzdUov2RRFP4UOK6iUp5VKL7LDgI40GGqOjY

{"Platform":"Ios","Token":"ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]"}
```

A `GET /v1.0/devices?platform=Ios&maxResults=10` with the same key, time, and nonce has the canonical request below and the
signature `DlG8oKsIyTjuhgrb8EAaElvtEhSYzYXWpPztTmftVfg`:

```
GET
/v1.0/devices
maxResults=10&platform=Ios
2026-12-14T21:14:00Z
bm9uY2Utbm9uY2Utbm9uY2U
e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855
```

The same in Python, which you can check against both values:

```python
import base64, hashlib, hmac, urllib.parse

def canonical_query(query: str) -> str:
    pairs = []
    for part in filter(None, query.lstrip("?").split("&")):
        name, _, value = part.partition("=")
        fix = lambda s: urllib.parse.quote(urllib.parse.unquote(s.replace("+", " ")), safe="-_.~")
        pairs.append((fix(name), fix(value)))
    return "&".join(n + "=" + v for n, v in sorted(pairs))

def signature(secret: str, method: str, path: str, query: str, date: str, nonce: str, body: bytes) -> str:
    canonical = "\n".join([method.upper(), path, canonical_query(query), date, nonce, hashlib.sha256(body).hexdigest()])
    mac = hmac.new(secret.encode(), canonical.encode(), hashlib.sha256).digest()
    return base64.urlsafe_b64encode(mac).rstrip(b"=").decode()
```

In C#, `RequestSigner` in `Wink.Relay.Sdk` builds the same headers.

Sign the bytes you send. A client that signs one JSON string and then sends it re-serialized, or that lets a library add a
charset or reformat the body after signing, gets `401` with "The signature does not match".

### Failed signatures and rotation

After 20 wrong signatures in a minute for one access key (`Security.MaxBadSignaturesPerMinute`), the relay refuses that key
for 10 minutes (`Security.LockoutMinutes`) with `429` and `Retry-After`. A wrong time, a reused nonce, or a missing header
also answers `401`, with a message that names the problem.

`POST /v1.0/servers/self/rotate` issues a new secret key. The old one keeps working for 300 seconds
(`Security.RotationGraceSeconds`), so requests already signed with it still go through.

## Errors

Every error has the same shape:

```json
{
  "Error": "AuthenticationFailed",
  "StatusCode": 401,
  "Message": "The signature does not match. Check the secret key and how the request is canonicalized.",
  "Details": [],
  "RequestId": "rqi_..."
}
```

`Error` is one of `BadRequest`, `DeserializationError`, `AuthenticationFailed`, `ServerDisabled`, `AuthorizationFailed`,
`NotFound`, `Conflict`, `TooManyRequests`, `BadGateway`, `Timeout`, or `InternalError`. Every response carries
`x-request-id`; send your own (at most 64 characters) in the request to have the relay use it. Quote `RequestId` when you ask about a call.

| Status | Meaning |
|---|---|
| `400` | The body or a parameter is not valid, and `Details` lists each problem. Also a request with two authentication schemes. |
| `401` | The signature is missing or wrong, the time or nonce is refused, or the admin key is wrong. `ServerDisabled` means the publisher disabled this server, and `Message` gives the reason. |
| `403` | The route is not for this kind of caller. |
| `404` | No such record, or a device that belongs to another server. |
| `409` | The server has the most devices allowed. |
| `429` | A limit was reached. `Retry-After` says how many seconds to wait. |

## Limits

The relay counts in memory, per process. Each limit is a setting under `Limits` in `relay.json`.

| Setting | Default | Past the limit |
|---|---|---|
| `RegistrationsPerIpPerHour` | 5 | `POST /v1.0/servers` answers `429` with `Retry-After`. |
| `DevicesPerServer` | 25 | `POST /v1.0/devices` answers `409`, unless the server has a device that Expo called gone, which is deleted to make room. |
| `PushesPerServerPerHour` | 600 | The whole `POST /v1.0/notifications` answers `429` with `Retry-After`. |
| `PushesPerDevicePerHour` | 120 | That device's result is `RateLimited` with the reason `DeviceLimit`. The other devices still get the alert. |
| `MaxBatch` | 50 | `POST /v1.0/notifications` answers `400`. |

## Lists

`GET /v1.0/devices` and every admin list return one page. The `POST .../enumerate` form of each takes the same parameters in
the body, with their names in PascalCase.

| Parameter | Meaning |
|---|---|
| `maxResults` | Records per page, 1 to 1000. Default 100. |
| `skip` | Records to skip. Ignored with a continuation token. |
| `continuationToken` | `ContinuationToken` from the previous page. Use it rather than `skip` to read a long list. |
| `ordering` | `CreatedDescending` (default), `CreatedAscending`, `NameAscending`, `NameDescending` |
| `createdAfterUtc`, `createdBeforeUtc` | Creation time range, ISO 8601. |
| `search` | Text to find, ignoring case. |

A page has `Success`, `MaxResults`, `Skip`, `ContinuationToken`, `EndOfResults`, `TotalRecords`, `RecordsRemaining`,
`TotalMs`, and `Objects`. Read pages until `EndOfResults` is `true`.

## System

### `GET /v1.0/api/health`

Anonymous. The relay's status, version, and uptime. It says nothing about servers or devices. `GET /` answers the same, and
`HEAD /` answers `200` with no body. The Docker healthcheck calls this route.

```json
{
  "Status": "Healthy",
  "Version": "0.1.0",
  "StartedUtc": "2026-12-14T21:00:00.000Z",
  "UptimeSeconds": 840
}
```

### `GET /openapi.json`

Anonymous. The OpenAPI document. `GET /swagger` is a page over it, on the relay's own host only.

## Servers

### `POST /v1.0/servers`

Anonymous. Registers a Wink server and returns its keys. Store both at once: the secret key is shown only here.

| Body field | Type | |
|---|---|---|
| `Name` | string | Required, 1 to 128 characters. For the publisher to read, such as `Wink 0.1.0`. |
| `Version` | string | Optional, at most 64 characters. The Wink server's version. |

```bash
curl -X POST https://relay.usewink.net/v1.0/servers \
  -H 'Content-Type: application/json' \
  -d '{"Name":"Wink 0.1.0","Version":"0.1.0"}'
```

Returns `201` with a `Location` of `/v1.0/servers/self`:

```json
{
  "ServerId": "srv_...",
  "AccessKey": "access_...",
  "SecretKey": "secret_...",
  "CreatedUtc": "2026-12-14T21:14:00.000Z"
}
```

Errors: `400` when the name is missing or too long, and `429` past five registrations an hour from one address.

The relay records the address the request came from with the server, and the last address the server called from.

### `GET /v1.0/servers/self`

Signed. This server's record and device counts, without secrets.

Returns `200` with `Id`, `AccessKey`, `Name`, `Version`, `SecretLastFour`, `PreviousSecretExpiresUtc` (set for a few
minutes after a rotation), `Active`, `DeviceCount`, `ActiveDeviceCount`, `CreatedUtc`, and `LastUsedUtc`.

### `POST /v1.0/servers/self/rotate`

Signed, with no body. Issues a new secret key and returns it, once:

```json
{
  "AccessKey": "access_...",
  "SecretKey": "secret_...",
  "PreviousSecretExpiresUtc": "2026-12-14T21:19:00.000Z"
}
```

The access key stays. The old secret key works until `PreviousSecretExpiresUtc`.

### `DELETE /v1.0/servers/self`

Signed. Deletes this server and all of its devices at the relay. Returns `204`. The keys stop working at once.

## Devices

### `POST /v1.0/devices`

Signed. Stores a phone's Expo push token for this server. The relay encrypts the token and never returns it.

| Body field | Type | |
|---|---|---|
| `Platform` | `Ios`, `Android` | |
| `Token` | string | Required. `ExponentPushToken[...]` or `ExpoPushToken[...]`, with 1 to 200 letters, digits, `-`, or `_` between the brackets. |

Returns `201` with the new device, or `200` when this server had already registered the token. In that case the device is
the same one, its platform is updated, and a device that was inactive becomes active again.

```json
{
  "Id": "rdv_...",
  "ServerId": "srv_...",
  "Platform": "Ios",
  "LastPushUtc": null,
  "LastFailureUtc": null,
  "LastFailure": null,
  "Active": true,
  "CreatedUtc": "2026-12-14T21:14:00.000Z",
  "LastUpdateUtc": "2026-12-14T21:14:00.000Z"
}
```

Errors: `400` for a token that is not an Expo push token or an unknown platform, and `409` when the server already has 25
active devices.

### `GET /v1.0/devices`

Signed. One page of this server's devices, without tokens.

| Query parameter | Type |
|---|---|
| `platform` | `Ios`, `Android` |
| `active` | boolean |

Also takes the [list parameters](#lists). Returns `200` and a page of devices shaped as above.

### `POST /v1.0/devices/enumerate`

Signed. The same as `GET /v1.0/devices`, with `Platform`, `Active`, and the list parameters in the body:

```json
{ "MaxResults": 100, "ContinuationToken": null, "Active": true }
```

### `DELETE /v1.0/devices/{id}`

Signed. Deletes one of this server's devices. Returns `204`, or `404` when this server has no device with that ID.

## Notifications

### `POST /v1.0/notifications`

Signed. Sends one alert to some of this server's devices. The relay hands the title and body to Expo and does not write them
anywhere: not to the database, the log, or a trace.

| Body field | Type | |
|---|---|---|
| `DeviceIds` | array of string | 1 to 50 device IDs. A duplicate is sent once. |
| `Title` | string | 1 to 64 characters. |
| `Body` | string | At most 178 characters. Optional. |
| `Data` | object | `EventId` and `CameraId` (each 1 to 64 letters, digits, `-`, or `_`, or null) and `EventType` (`Motion`, `CameraOffline`, `CameraOnline`, `Test`). The app uses them to open the event. |
| `TimeToLiveSeconds` | integer | 0 to 3600. Default 600. How long Apple and Google keep trying a phone that is off. |

```json
{
  "DeviceIds": ["rdv_..."],
  "Title": "Driveway",
  "Body": "Motion at Driveway",
  "Data": { "EventId": "evt_...", "CameraId": "cam_...", "EventType": "Motion" },
  "TimeToLiveSeconds": 600
}
```

The relay sends Expo one message per device, with `sound` `default`, `priority` `high`, and the Android channel `motion`.
It answers `200` with one result per distinct device, in the order sent, even when some failed:

```json
{
  "Results": [
    { "DeviceId": "rdv_...", "Outcome": "Accepted", "Reason": null, "PushId": "psh_..." },
    { "DeviceId": "rdv_unknown", "Outcome": "NotFound", "Reason": "No such device for this server.", "PushId": null }
  ],
  "AcceptedCount": 1
}
```

| Outcome | Meaning | What the server should do |
|---|---|---|
| `Accepted` | Expo took the push. Apple or Google deliver it shortly. | Nothing. A receipt may still find the phone gone, and the next push then answers `Gone`. |
| `Gone` | The phone's token no longer works (`DeviceNotRegistered`), or the device is inactive. | Stop sending to it until the app registers again. |
| `RateLimited` | The device's hourly limit (`DeviceLimit`), or Expo asked to slow down (`MessageRateExceeded`). | Try again later. |
| `Failed` | Expo refused the push or could not be reached. `Reason` says why. | Retry if it may pass. |
| `NotFound` | This server has no device with that ID. | Forget the ID. |

Errors: `400` for a body outside the limits above, and `429` with `Retry-After` past 600 pushes an hour for this server.

Expo answers a push with a ticket at once, and with a receipt from Apple or Google later. The relay checks receipts every
minute for pushes older than 15 minutes (`Expo.ReceiptDelaySeconds`). A receipt with `DeviceNotRegistered` makes the device
inactive.

## Admin

The publisher's routes. Each takes `x-api-key`, and every use is written to the audit records.

### `GET /api/v1/servers`

One page of registered servers. Filters: `active` (boolean), and the [list parameters](#lists); `search` matches the name and
the ID. `POST /api/v1/servers/enumerate` takes the same in the body.

Each server has `Id`, `AccessKey`, `SecretLastFour`, `PreviousSecretExpiresUtc`, `Name`, `Version`, `SourceIp` (at
registration), `LastUsedUtc`, `LastSourceIp`, `Active`, `DisabledReason`, `CreatedUtc`, and `LastUpdateUtc`.

### `GET /api/v1/servers/{id}`

One server as `Server`, with `DeviceCount`, `ActiveDeviceCount`, `PushesLastHour`, and `PushesLast24Hours`. `404` when it
does not exist.

### `PUT /api/v1/servers/{id}`

Disables or enables a server.

| Body field | Type | |
|---|---|---|
| `Active` | boolean | `false` disables the server at once. |
| `DisabledReason` | string | At most 512 characters. Cleared when the server is enabled. |

A disabled server gets `401` with `ServerDisabled` and the reason on every call. Returns `200` with the server as in
`GET /api/v1/servers/{id}`. Errors: `400`, `404`.

### `DELETE /api/v1/servers/{id}`

Deletes the server and its devices. Returns `204`, or `404`.

### `GET /api/v1/pushes`

One page of push records, kept for 7 days (`Retention.PushRetentionDays`). Filters: `serverId`, `deviceId`, `outcome`
(`Accepted`, `Delivered`, `Gone`, `RateLimited`, `Failed`, `Unknown`), and the [list parameters](#lists).
`POST /api/v1/pushes/enumerate` takes the same in the body, and `GET /api/v1/pushes/{id}` returns one.

Each push has `Id`, `ServerId`, `DeviceId`, `Platform`, `Outcome`, `ProviderStatus`, `ProviderReason`, `TicketId`,
`ReceiptCheckedUtc`, `DurationMs`, `CreatedUtc`, and `LastUpdateUtc`. It has no alert text, event, or camera. `Delivered`
means the receipt was `ok`. `Unknown` means Expo no longer had the receipt after a day.

### `GET /api/v1/audit`

One page of audit records, kept for 90 days (`Retention.AuditRetentionDays`). Filters: `eventType` (`ServerRegistered`,
`RegistrationLimited`, `ServerRotated`, `ServerDeleted`, `ServerChanged`, `AuthLockout`, `AdminAccess`, `AdminDenied`,
`SettingsChanged`, `ServerRestart`, `AuditDeleted`), `result` (`Success`, `Failure`), `resourceId`, and the
[list parameters](#lists). `POST /api/v1/audit/enumerate` takes the same in the body, and `GET /api/v1/audit/{id}` returns
one.

Each record has `Id`, `EventType`, `Principal`, `SourceIp`, `RequestId`, `ResourceId`, `Result`, `Detail`, `CreatedUtc`, and
`LastUpdateUtc`.

### `DELETE /api/v1/audit?before=...`

Deletes the records created before `before` (ISO 8601, required). Returns `200` with `DeletedCount`, or `400` when `before`
is missing or not a time. The deletion is audited too.

## Settings

### `GET /v1.0/settings`

Admin. The settings with secrets masked, as `Settings`, and `Fields`: for each setting its `Path`, `ApplyMode`, whether it is
`Secret` or `ReadOnly`, and whether an environment variable (`EnvironmentVariable`) overrides it. Also `RestartRequired` and
`SettingsFile`.

### `PUT /v1.0/settings`

Admin. Send the whole object, with the sections `Rest`, `Database`, `Security`, `Expo`, `Limits`, `Retention`,
`RequestHistory`, `Logging`, and `Telemetry`. Send masked secrets back unchanged to keep them. Returns `200` with the saved
settings as in `GET`, or `400` when a value is not valid.

### `POST /v1.0/restart`

Admin. Answers `202` with `Accepted` and `Message`, then the process exits. Docker starts it again.

## Request history

Admin. Request capture is off (`RequestHistory.Enable` is `false`), because captured bodies would hold push tokens and alert
text, so these routes normally return nothing. They take `principalId`, `method`, `statusCode`, `isSuccess`, `pathContains`,
`fromUtc`, `toUtc`, and the [list parameters](#lists).

| Route | Returns |
|---|---|
| `GET /v1.0/api/request-history` | One page of captured requests. `POST .../enumerate` takes the query in the body. |
| `GET /v1.0/api/request-history/summary` | Counts per bucket (`bucketMinutes`, 1 to 10080, default 60) over the range, the last 24 hours by default. |
| `GET /v1.0/api/request-history/{id}` | One captured request, or `404`. |
| `DELETE /v1.0/api/request-history` | Deletes the matching requests, or all of them without filters. Returns `DeletedCount`. |
| `DELETE /v1.0/api/request-history/{id}` | Deletes one. Returns `204`, or `404`. |
