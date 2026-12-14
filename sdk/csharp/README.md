# Wink relay SDK for C#

`Wink.Relay.Sdk` is the client for the Wink notification relay at `https://relay.usewink.net`. A Wink server uses it to
register with the relay, register the household's phones, and send alerts. The relay passes each alert to Expo's push
service, which delivers it through Apple and Google. The relay never stores the alert's title or body.

It targets .NET 8 and .NET 10 and has no dependencies outside the base class library.

## Quick start

```csharp
using Wink.Relay.Sdk;

using (RelayClient client = new RelayClient("https://relay.usewink.net"))
{
    // Once, at first use. Store both keys: the secret key is shown only here.
    RegisterServerResponse keys = await client.RegisterAsync("Home", "0.1.0");

    // When the app sends the phone's Expo push token.
    DeviceRegistration phone = await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]");

    // When there is something to say.
    NotificationResponse sent = await client.SendAsync(new NotificationRequest
    {
        DeviceIds = new List<string> { phone.Device.Id },
        Title = "Motion at the front door",
        Body = "Front door camera, 9:14 PM",
        Data = new NotificationData { EventId = "evt_123", CameraId = "cam_456", EventType = NotificationEventTypeEnum.Motion }
    });
}
```

Later, build the client from the stored keys:

```csharp
RelayClient client = new RelayClient("https://relay.usewink.net", accessKey, secretKey);
```

Pass your own `HttpClient` as the last argument to share one. The client does not dispose an `HttpClient` it was given, and
disposes one it created.

## Calls

Every call takes an optional `CancellationToken`. Every call except `RegisterAsync` is signed with the keys the client holds.
A call that fails throws `RelayException`.

### RegisterAsync

```csharp
Task<RegisterServerResponse> RegisterAsync(string name, string? version = null, CancellationToken token = default)
```

`POST /v1.0/servers`. Needs no keys. Returns `ServerId`, `AccessKey`, `SecretKey`, and `CreatedUtc`, and the client keeps
the keys. The relay allows a few registrations per address per hour, so register once and store the keys.

```csharp
RegisterServerResponse keys = await client.RegisterAsync("Home", "0.1.0");
Save(keys.AccessKey, keys.SecretKey);
```

### GetSelfAsync

```csharp
Task<ServerSelf> GetSelfAsync(CancellationToken token = default)
```

`GET /v1.0/servers/self`. The server's name, version, last four characters of the secret key, device counts, and when the
previous secret key stops working after a rotation.

```csharp
ServerSelf self = await client.GetSelfAsync();
Console.WriteLine(self.Name + ": " + self.ActiveDeviceCount + " phones");
```

### RotateAsync

```csharp
Task<RotateResponse> RotateAsync(CancellationToken token = default)
```

`POST /v1.0/servers/self/rotate`. Gets a new secret key, and the client uses it at once. Store it. The previous secret key
keeps working until `PreviousSecretExpiresUtc` (five minutes by default), so requests already on the way still succeed.

```csharp
RotateResponse rotated = await client.RotateAsync();
Save(client.AccessKey!, rotated.SecretKey);
```

### DeleteSelfAsync

```csharp
Task DeleteSelfAsync(CancellationToken token = default)
```

`DELETE /v1.0/servers/self`. Deletes the server and its devices at the relay. The client forgets the keys.

```csharp
await client.DeleteSelfAsync();
```

### RegisterDeviceAsync

```csharp
Task<DeviceRegistration> RegisterDeviceAsync(PlatformEnum platform, string pushToken, CancellationToken token = default)
```

`POST /v1.0/devices`. Stores a phone's Expo push token (`ExponentPushToken[...]` or `ExpoPushToken[...]`). `Created` is true
for a new device and false when the token was already registered; the device is the same either way, and an inactive one
becomes active again. Keep `Device.Id`: alerts name devices by it. The token is never returned.

```csharp
DeviceRegistration registration = await client.RegisterDeviceAsync(PlatformEnum.Android, token);
string deviceId = registration.Device.Id;
```

### EnumerateDevicesAsync

```csharp
Task<EnumerationResult<RelayDevice>> EnumerateDevicesAsync(DeviceQuery? query = null, CancellationToken token = default)
```

`GET /v1.0/devices`. One page of the server's devices. Filter with `Platform`, `Active`, `Search`, `CreatedAfterUtc`, and
`CreatedBeforeUtc`; page with `MaxResults` and either `Skip` or the `ContinuationToken` of the previous page.

```csharp
DeviceQuery query = new DeviceQuery { MaxResults = 100 };
while (true)
{
    EnumerationResult<RelayDevice> page = await client.EnumerateDevicesAsync(query);
    foreach (RelayDevice device in page.Objects) Console.WriteLine(device.Id + " " + device.Platform + " " + device.Active);
    if (page.EndOfResults) break;
    query.ContinuationToken = page.ContinuationToken;
}
```

### DeleteDeviceAsync

```csharp
Task DeleteDeviceAsync(string deviceId, CancellationToken token = default)
```

`DELETE /v1.0/devices/{id}`. Removes one of the server's devices. Throws with 404 when there is no such device.

```csharp
await client.DeleteDeviceAsync(deviceId);
```

### SendAsync

```csharp
Task<NotificationResponse> SendAsync(NotificationRequest request, CancellationToken token = default)
```

`POST /v1.0/notifications`. Sends one alert to 1 to 50 devices. `Title` is 1 to 64 characters, `Body` at most 178,
`TimeToLiveSeconds` 0 to 3600 (default 600), and `Data.EventId` and `Data.CameraId` are identifiers of letters, digits,
underscores, and hyphens. The answer has one `NotificationResult` per device:

| Outcome       | Meaning                                                                              |
|---------------|--------------------------------------------------------------------------------------|
| `Accepted`    | Expo took the push. Apple or Google deliver it shortly.                               |
| `Gone`        | The phone's token is no longer valid. Forget the device and wait for the app to register again. |
| `RateLimited` | The device's hourly limit, or Expo, refused it for now. `Reason` says which.          |
| `Failed`      | The push could not be sent. `Reason` says why.                                        |
| `NotFound`    | The server has no device with that identifier.                                        |

```csharp
NotificationResponse response = await client.SendAsync(request);
foreach (NotificationResult result in response.Results)
{
    if (result.Outcome == NotificationOutcomeEnum.Gone) ForgetPhone(result.DeviceId);
}
```

## Errors

`RelayException` carries:

- `StatusCode`: the HTTP status, or 0 when the relay could not be reached.
- `Reason`: the relay's error code, such as `AuthenticationFailed`, `ServerDisabled`, `NotFound`, `Conflict`,
  `TooManyRequests`, `BadRequest`, or `DeserializationError`. Null when the relay could not be reached.
- `Details`: validation errors for a 400.
- `RetryAfterSeconds`: from `Retry-After` on a 429.
- `RequestId`: quote it when you ask about a failed request.

| Status | When                                                                                                 |
|--------|------------------------------------------------------------------------------------------------------|
| 400    | The request is not valid. See `Details`.                                                             |
| 401    | The keys are wrong, the clock is off by more than five minutes, or (`ServerDisabled`) the publisher disabled the server. |
| 403    | The route is not for servers.                                                                        |
| 404    | No such device.                                                                                      |
| 409    | The server has the most devices allowed (25 by default). Delete one first.                           |
| 429    | Too many registrations from this address, too many pushes from this server in the last hour, or too many wrong signatures for this access key (locked out for ten minutes). Wait `RetryAfterSeconds`. |

## Signing, for other languages

A server signs every request except registration. The secret key never leaves the server. Send four headers:

| Header         | Value                                                                    |
|----------------|--------------------------------------------------------------------------|
| `x-access-key` | The access key.                                                          |
| `x-date`       | The time in UTC, RFC 3339, such as `2026-12-14T21:14:00Z`. Must be within five minutes of the relay's clock. |
| `x-nonce`      | At least 16 random bytes in base64url (22 to 128 characters of `A-Z a-z 0-9 - _`). Use a new one for every request. |
| `x-signature`  | The signature below.                                                     |

Build the canonical request from six lines joined with a single `\n`, with no `\n` at the end:

1. The method in upper case, such as `POST`.
2. The path exactly as sent, without the query, such as `/v1.0/notifications`.
3. The canonical query, or an empty line when there is none.
4. The value of `x-date`.
5. The value of `x-nonce`.
6. The SHA-256 of the body bytes as sent, in lowercase hexadecimal. With no body, hash nothing:
   `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`.

The canonical query: split the query on `&`, split each part at the first `=` (a part without `=` has an empty value),
percent-decode the name and the value (a `+` is a space), percent-encode them again with RFC 3986 (only `A-Z a-z 0-9 - _ . ~`
stay as they are, and a space becomes `%20`), sort the pairs by name and then by value in byte order, and join them as
`name=value` with `&`. For example `c&b=x+y&a=2&a=1` becomes `a=1&a=2&b=x%20y&c=`.

The signature is HMAC-SHA256 over the UTF-8 bytes of the canonical request, keyed with the UTF-8 bytes of the secret key,
in base64url without padding (43 characters).

An example with the secret key `secret_example`:

```
POST
/v1.0/notifications

2026-12-14T21:14:00Z
AAAAAAAAAAAAAAAAAAAAAA
44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a
```

That is a `POST` with the body `{}` and no query. In C#, `RequestSigner.Signature("secret_example", canonical)` gives the
value to compare your implementation with.

The relay refuses a request that uses a nonce it has seen, that sends `x-secret-key`, or that mixes the signature with
`x-api-key`.

## Tests

`Wink.Relay.Sdk.Test` runs every call against a relay in the same process, with a stand-in for Expo:

```
dotnet run --project sdk/csharp/Wink.Relay.Sdk.Test -c Release
```
