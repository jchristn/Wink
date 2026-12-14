# Relay benchmark dataset format

A dataset is one JSON file. `Wink.Relay.Benchmark validate --dataset <file>` checks it against everything below. The
committed dataset, `relay-synthetic.json`, is built by `build-relay-synthetic.py`; edit the script, not the JSON.

## Mapping to the benchmark vocabulary

| Benchmark term | Here |
|---|---|
| Workspace | A corpus, registered as its own Wink server at the relay for each run |
| Item | A device: a platform and a fictional Expo push token |
| Probe | One `POST /v1.0/notifications` with a known correct outcome |
| Oracle | The expected HTTP status, the outcome per device, and the exact set of tokens that must reach the provider |

## Top level

| Field | Type | Rules |
|---|---|---|
| `Name` | string | 1 to 48 lower case letters, digits, and dashes. Used in report file names. |
| `Description` | string | What the dataset covers. |
| `Corpora` | array | At least one corpus. Corpora are registered first, then run in order. |

## Corpus

| Field | Type | Rules |
|---|---|---|
| `Id` | string | 1 to 16 lower case letters, digits, and dashes; unique in the dataset. |
| `Description` | string | What the corpus covers. |
| `Devices` | array | At least one device. |
| `Probes` | array | At least one probe, run in order: a later probe may depend on an earlier one (a device marked gone stays gone). |

## Device

| Field | Type | Rules |
|---|---|---|
| `Id` | string | Unique in the corpus, same pattern as a corpus id. |
| `Platform` | string | `Ios` or `Android`. |
| `Token` | string | `ExponentPushToken[...]` with letters, digits, `_`, or `-` inside; unique in the dataset, because the stub tells devices apart by token. |
| `Behavior` | string | How the Expo stub answers this token. It must agree with the marker in the token (case-sensitive). |

| Behavior | Token marker | Stub answer |
|---|---|---|
| `Ok` | none of the markers | ok ticket, ok receipt |
| `TicketGone` | `Gone` | ticket error `DeviceNotRegistered` |
| `TicketRateLimited` | `Rate` | ticket error `MessageRateExceeded` |
| `TicketCredentials` | `Creds` | ticket error `InvalidCredentials` |
| `ReceiptGone` | `Late` | ok ticket, receipt error `DeviceNotRegistered` |

These are the same markers as `src/Test.Shared/FakeExpoPush.cs`.

## Probe

| Field | Type | Rules |
|---|---|---|
| `Id` | string | Unique in the corpus, same pattern as a corpus id. |
| `Type` | string | What makes it hard, such as `cross-server`, `gone-ticket`, `bad-signature`. Reports group by it. |
| `Category` | string | The area it tests: `motion`, `offline`, `test`, `isolation`, `provider`, `authentication`, `validation`. |
| `Description` | string | Optional note. |
| `Negative` | bool | True when the correct outcome accepts nothing: a refusal, `NotFound`, `Gone`, or a provider error. A negative probe cannot expect `Accepted`, and a probe that expects no `Accepted` must be negative. |
| `Devices` | array | Device references, in order, repeats allowed: `phone-1` (this corpus), `household-b/phone-1` (another corpus's device, which this server must not reach), or `unknown:name` (never registered). |
| `Title` | string | Alert title. More than 64 characters, or empty, makes the request invalid. |
| `Body` | string | Optional alert body, at most 178 characters for a valid request. |
| `Data` | object | `EventType` (`Motion`, `Offline`, `Online`, `Test`) and an optional `CameraId`. The harness adds a unique `EventId` per probe and run. |
| `TimeToLiveSeconds` | int | 0 to 3600 for a valid request. Default 600. |
| `Tamper` | string | `None` (default), `NoAuth`, `BadSignature`, `WrongSecret`, `UnknownAccessKey`, `StaleDate`, `ChangedBody`, `ReusedNonce` (a valid request, then the same one again; the probe judges the replay), or `TwoSchemes`. |
| `WaitForInactive` | string | Optional device of this corpus that must be inactive at the relay before the probe is sent, polled through `GET /v1.0/devices` (used after a receipt says the device is gone). |
| `Expect.Status` | int | HTTP status of the relay's answer. A spoiled or invalid request cannot expect 200, and a valid, correctly signed one cannot expect anything else. |
| `Expect.Outcomes` | object | Device reference to `Accepted`, `Gone`, `RateLimited`, `Failed`, or `NotFound`, for every distinct device of a 200 answer; empty otherwise. Unknown and foreign devices must be `NotFound`. |
| `Expect.Delivered` | array | Devices of this corpus whose token must reach the provider exactly once with the exact payload. Every other token must get nothing. Empty for a refused request, except a replay, where it holds what the original request delivered. |

## What a probe checks

A probe passes only when every check holds; anything else scores 0 and stays in the mean.

- The status matches, and an error body is JSON.
- A 200 answer has one result per distinct device, in the order sent, with the expected outcome and a push ID for every
  device the relay knows, and `AcceptedCount` agrees.
- Each expected token reached the stub exactly once, with the bench bearer token, the exact title and body, `data` with
  exactly `EventId`, `CameraId`, and `EventType`, `sound` `default`, `priority` `high`, `channelId` `motion`, and the
  probe's `ttl`.
- No other token got anything (a misroute).
