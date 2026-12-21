# Troubleshooting

Symptoms and fixes for the most common issues.

## Connection refused or times out

**Symptom:** `ConnectAsync` throws or `ErrorOccurred` fires immediately with a connection-refused
or timeout error.

**Cause:** The `port` you are passing is almost certainly the game's UDP join port (usually 28015),
not the Rust+ companion port. They are different ports — the companion port is only delivered in
the server-pairing push notification (`ServerPairing.Port`).

**Fix:**

1. Re-pair the server in game (*Rust+* → *Pair with Server*) and capture the `ServerPairing.Port`
   value from the notification — not the game join port.
2. If the server no longer accepts direct connections (Facepunch is phasing them out), or you are on a
   network that blocks them (corporate firewall, some VPNs), connect through the companion socket
   with the pairing notification's server id and your companion auth token — see
   [Companion socket](rustplus-client.md#companion-socket):

```csharp
using var rustPlus = new RustPlus(new CompanionConnection(serverId, authToken, playerId, playerToken));
```

`serverId` is `ServerPairing.ServerId`; `authToken` is `SteamLoginResult.Token` from the Steam login.
Facepunch's old relay (`/game/{ip}/{port}`) now rejects every connection with HTTP 418, so the
`UseFacepunchProxy` option that used it has been removed.

See [Getting Started](getting-started.md) for the full connection example and [Credentials](credentials.md)
for how to obtain the correct port from the pairing notification.

## The companion socket refuses the connection (HTTP 403 or 404)

**Symptom:** `ConnectAsync` on a `CompanionConnection` throws `WebSocketException`: "The server
returned status code '403' when status code '101' was expected." (or `'404'`).

**Cause:** Facepunch's companion host checks the auth token first, then the server id:

| Status | Meaning |
| --- | --- |
| 403 | The auth token is not valid: mistyped, not a Rust+ auth token, or expired. It expires 14 days after the Steam login. |
| 404 | The auth token is valid, but Facepunch knows no server with that id. |

**Fix:** for 403, sign in again (`RegisterWithRustPlusAsync` or `SteamLoginService.LoginAsync`) and
pass the new `SteamLoginResult.Token`. The player token, the FCM token and the Expo token are not
auth tokens. For 404, pass the `ServerPairing.ServerId` from that server's pairing notification;
pair again in game if unsure. If the handshake fails with any other status, open an issue with the
exact message.

## The pairing notification never arrives

**Symptom:** You paired in game but `PairingListener.WaitForServerPairingAsync` (or
`RustPlusFcm.OnServerPairing`) never fires.

**Checklist:**

1. **Complete the registration chain first.** The FCM listener receives nothing until your device is
   registered with Rust Companion (Step 6 in [Credentials](credentials.md)). If `AcquireCredentialsAsync`
   or `RegisterWithRustPlusAsync` returned an error, re-run the full registration.
2. **Connect the listener before pairing in game.** The FCM socket must be connected and waiting
   before you choose *Pair with Server* — notifications are not queued for offline listeners.
3. **Check the raw `OnPairing` event.** If the notification is arriving but not surfacing as
   `OnServerPairing`, subscribe to the lower-level `OnPairing` event (payload: `FcmMessage`) to
   inspect the raw message. A pairing with `body.Type != "server"` will not fire `OnServerPairing`.
4. **PersistentIds may be filtering it out.** If you are passing a `persistentIds` collection that
   already contains the notification's ID, the socket will silently skip it. Clear the collection
   and reconnect.
5. **Re-pair in game.** If the listener was not connected when you first chose *Pair with Server*,
   go back to the in-game Rust+ menu and pair again.

See [FCM Notifications](fcm-notifications.md) for the complete event table and reconnect strategy.

## No browser can be driven during registration

**Symptom:** the sample prints a reason such as "No Chrome, Edge, Brave or Chromium browser was
found.", "Snap browsers are not supported", "Could not create the temporary browser profile: …" or
"Could not start …", followed by instructions and a "Paste the address here:" prompt. From your
own code, `RegisterWithRustPlusAsync` throws `InvalidOperationException` with that reason, the
instructions and a login address instead.

**Cause:** the library opens its own Edge (Windows first), Chrome, Brave or Chromium window and drives
it. Firefox-only machines, Snap browsers (detected and skipped), and headless hosts (containers,
SSH, WSL without a browser) cannot be driven.

**Fix:** either install a supported browser, or point `SteamLoginOptions.BrowserPath` at an
absolute browser path, or use the paste fallback: in Chrome or Edge, tick **Keep log** in the
developer tools' Network panel, make the browser report a phone (Network conditions, **Chrome —
Android Mobile**), sign in to Steam once, then copy the URL of the failed request named
`rust-auth-session?steamId=…` (it starts with `rust-plus://rust-auth-session`). Nothing visible
happens when the sign-in works. Facepunch never calls back to your own application, so the address
has to be carried over by hand. In your own code, supply
`FcmRegistration.SteamLoginOptions.ReadPastedAddress` to receive the pasted line; see
[Credentials — when there is no browser to drive](credentials.md#when-there-is-no-browser-to-drive)
for the steps.

## "Facepunch refused the Steam login" during the Steam login

**Symptom:** the browser window closes, and registration throws `InvalidOperationException` with
one of these messages:

- "Facepunch refused the Steam login at its last step (it answered with a page instead of the
  sign-in redirect). Facepunch may have changed its login." It can instead read "…, although the
  browser was reported as Android. Facepunch may have changed its login." (2.0.0-beta.10 and beta.11
  say "non-Windows" there.)
- "Facepunch showed its Login Failed page (reason: …). Start the login again."
- "Facepunch answered HTTP … at its last step."

**Cause:** Facepunch refused the login. Behind the first message is a page Facepunch shows instead
of the token redirect, which the window shows only for a moment before the library closes it. Since
December 2026 Facepunch hands the token only to phone browsers (Android or iOS), so the library
reports its browser as Android Chrome on the `/app` steps. **2.0.0-beta.10 and beta.11 predate that
change: they fail on every desktop with these messages.** The "reported as Android" wording means
the workaround no longer gets past Facepunch's check. If the reason is `cancelled`, the login did
not complete (for example a Steam sign-in that was abandoned, or a second sign-in started before the
first one finished).

**Fix:** upgrade to a version with the Android workaround, then run the registration again from the
beginning; a `cancelled` login cannot be resumed. If it still fails, use the paste fallback described
above, and report it.

## "The browser window was closed before the Steam login finished."

**Cause:** the login window was closed before Steam handed back the credentials.

**Fix:** run the registration again and leave the window open until it closes by itself. If a window
or temporary profile (`RustPlusApi.SteamLogin` in your temp or cache directory) is left behind
after a hard kill, close the window; the next login sweeps the leftover profile.

## "The browser rejected a debugging command during the Steam login."

**Cause:** the browser refused one of the commands the library sends over the Chrome DevTools
Protocol, typically an unusual or very old build.

**Fix:** set `SteamLoginOptions.BrowserPath` to a current Chrome, Edge, Brave or Chromium.

## Registration fails partway through the chain

**Symptom:** `AcquireCredentialsAsync` or `RegisterWithRustPlusAsync` throws `HttpRequestException`
or returns an unexpected response partway through the 6-step chain.

**Cause:** The registration flow hits live Google (GCM/Firebase/FCM), Expo, and Facepunch
(Rust Companion) endpoints. These constants and endpoints drift when Google or Facepunch update
their apps — `RegistrationConstants` in `src/RustPlusApi.Fcm.Registration/RegistrationConstants.cs`
may be out of date.

**Fix:**

1. Re-check `RegistrationConstants` against the upstream sources it is ported from:
   [rustplus.js](https://github.com/liamcottle/rustplus.js) and
   [@liamcottle/push-receiver](https://github.com/liamcottle/push-receiver).
2. As a fallback, run the upstream Node CLI directly:

```bash
npx @liamcottle/rustplus.js fcm-register
```

   Its `rustplus.config.json` uses a different layout than `CredentialsStore.Load` expects
   (`fcm_credentials.*`), but the `RustPlus.Fcm.ConsoleApp` sample ships a loader that accepts
   both formats — see [Samples](samples.md).

See [Credentials — upstream fragility](credentials.md#upstream-fragility) for more context.

## Entity events never fire

**Symptom:** `OnSmartDeviceTriggered` or `OnStorageMonitorTriggered` never fires even when the
device changes state in game.

**Cause:** The server only sends broadcasts for entities that your client has explicitly queried.
You must make at least one request on the entity (any read request) before broadcasts for it start
arriving.

**Fix:** Call the corresponding info method once after connecting:

```csharp
// Register the entity with the server — broadcasts start after this call.
// GetSmartDeviceInfoAsync works for both smart switches and smart alarms.
await rustPlus.GetSmartDeviceInfoAsync(entityId);

rustPlus.OnSmartDeviceTriggered += (_, e) =>
    Console.WriteLine($"Device {e.Id}: {(e.IsActive ? "on" : "off")}");
```

The registration happens server-side even when the read itself fails (e.g. a strict
`GetSmartSwitchInfoAsync` on an alarm) — so an entity can broadcast while its reads fail. The
broadcast carries no entity type, so the convenience events route by payload shape; when that
heuristic can't work for you, subscribe to `OnEntityChanged` and route on the entity ID yourself.

> [!NOTE]
> Camera frames (`OnCameraRaysReceived`) work differently — they start automatically after
> `SubscribeToCameraAsync`, no extra call needed.

See [RustPlus Client — Events](rustplus-client.md#events) for the full broadcast list.

## Reading a device fails with `ClientMappingFailed`

**Symptom:** `GetSmartSwitchInfoAsync` (or `GetAlarmInfoAsync`) returns `IsSuccess = false` with
`RustPlusErrorCode.ClientMappingFailed` for an entity that definitely exists — while its
broadcasts keep arriving.

**Cause:** The server answers `getEntityInfo` with the entity's *actual* type. Reading an alarm
through the strict switch method (or vice versa) is a client-side type mismatch: the server reply
was successful, the strict mapper refused it. Before 2.0.0-beta.4 this surfaced as a thrown
`InvalidOperationException`, easily mistaken for "device unreachable".

**Fix:** For mixed or unknown device sets, use the type-agnostic read — switch and alarm payloads
are physically identical:

```csharp
var device = await rustPlus.GetSmartDeviceInfoAsync(entityId);
if (device.IsSuccess)
    Console.WriteLine($"Device {entityId} is {(device.Data!.IsActive ? "on" : "off")}");
```

Keep the strict methods when you *want* the type check (e.g. to detect a mis-paired entity).

## Camera subscribe fails with `not_found` or `no_player`

**Symptom:** `SubscribeToCameraAsync` (or `CameraController.SubscribeAsync`) returns
`IsSuccess = false` with `RustPlusErrorCode.NotFound` (`not_found`) or
`RustPlusErrorCode.NoPlayer` (`no_player`) for an identifier that worked before.

**Cause:** since build 27096015 the server answers `not_found` when no device has the
identifier, which is what a destroyed camera, turret or drone leaves behind. It also answers
`not_found` when the paired player may not control the device or is out of its range.
`no_player` means the server cannot find the paired player's character, awake or asleep. It
checks that before looking the camera up. (In June 2026, before build 27096015, a destroyed
camera was seen returning `no_player`.)

**Fix:** for `not_found`, rebuild the camera/turret/drone in game and set the identifier again
on the computer station. For `no_player`, make sure the paired player still has a character on
the server. Cameras are watched while the paired player is *disconnected* from the server.
A character killed while its player is offline is removed, which also gives `no_player` until the
player joins, respawns and leaves again.

## The camera's entity view is never granted

**Symptom:** subscribing with `ViewVersion = CameraViewVersion.Entities` succeeds, but
`CameraInfo.Version` is `1`, `OnCameraViewReceived` never fires, and rays keep streaming even with
`SkipRays`.

**Cause:** the server grants version 2 only to a paired Steam account with Rust premium (the
Premium Pass). It asks Facepunch, and if the answer is no, it quietly grants version 1 instead of
returning an error. The "verified" account status that premium servers require is something else
and does not unlock the entity view. The server can also withhold version 2 itself: its
`camerarenderer.version` setting is below 2, or it cannot reach `api.facepunch.com`. In that case
its log shows `Couldn't check the premium subscription of …`.

**Fix:** make sure the Premium Pass is on the Steam account the server is paired with: the
`playerId` in your credentials. The server remembers the answer for five minutes, so subscribe
again after a fresh purchase. If it still says version 1, check `camerarenderer.version` in the
server console and the server's outbound access to Facepunch.

## `ErrorOccurred` fires with `TimeoutException` after ~12 minutes

**Symptom:** The `RustPlusFcm` listener raises `ErrorOccurred` with a `TimeoutException` after
roughly 12 minutes of inactivity, even though the network is up.

**Cause:** This is the inactivity watchdog firing by design. The socket sends an MCS heartbeat
ping every **5 minutes** to keep NAT/firewall mappings alive, and considers the connection dead if
no frame arrives for **12 minutes**. When the watchdog triggers, `ErrorOccurred` fires and the
socket disconnects so you can create a fresh listener.

**Fix:** Implement the reconnect loop described in [FCM Notifications — Reconnect strategy](fcm-notifications.md#reconnect-strategy),
which handles `ErrorOccurred` (including `TimeoutException`) with exponential back-off. If you want
longer or shorter intervals, tune them via `RustPlusFcmSocketOptions`:

```csharp
var listener = new RustPlusFcm(credentials, options: new RustPlusFcmSocketOptions
{
    HeartbeatInterval  = TimeSpan.FromMinutes(2),
    InactivityTimeout  = TimeSpan.FromMinutes(20),
});
```

## My `playerToken` stopped working

**Symptom:** `ConnectAsync` succeeds but every request returns an auth error, or the connection is
dropped immediately after the handshake.

**Cause:** Player tokens are per-server and rotate each time you re-pair that server. The old token
is invalidated as soon as a new pairing is issued.

**Fix:** Re-pair the server in game (*Rust+* → *Pair with Server*) to get a fresh token, then
update your stored values:

```csharp
var creds = CredentialsStore.Load("rustplus.config.json");
using var pairingListener = new PairingListener(creds);
var pairing = await pairingListener.WaitForServerPairingAsync();
// pairing.PlayerToken is the fresh token — use it going forward.
```

See [Credentials](credentials.md) for the full pairing flow and [Getting Started](getting-started.md)
for how the four constructor values fit together.
