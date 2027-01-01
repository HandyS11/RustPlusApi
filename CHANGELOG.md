# Changelog

Every release of RustPlusApi, newest first. All six packages ship under one version, so one entry covers them all. Each entry is that release's notes from [GitHub Releases](https://github.com/HandyS11/RustPlusApi/releases). While the next release is being prepared, an *Unreleased* entry at the top lists what has been merged into `develop` since the last one.

Version 2.0.0 is in beta, and a beta can change the API of the one before it. When it does, its entry says what to change, near the top.

## [2.0.0-beta.13] - Unreleased

> [!NOTE]
> Not released yet. This section collects what has been merged into `develop` since beta.12, and becomes the beta.13 release notes.

beta.13 follows the camera protocol of Rust server build 27502668, and updates protobuf-net, which fixes a denial-of-service problem. Going by the decompiled server, cameras keep working with beta.12 on that build: it ignores the one field that was removed.

### Upgrading from beta.12

Update the packages you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.13
# …and any other RustPlusApi.* package you reference
```

One generated member is gone: `RustPlusContracts.AppCameraSubscribe.KnownTreeCells`. That only matters if you build camera subscribe requests yourself instead of calling `SubscribeToCameraAsync`. Delete the assignment: the server no longer reads the field. Nothing else was removed or changed in the public API.

### Added

- **When a frame or view was captured.** `CameraFrame.Time` and `CameraView.Time` give it in seconds on the same server clock, so views can be lined up with frames. Both are `null` on servers before build 27502668.
- **More state in the entity view (Rust premium).** `CameraViewEntity` gains the wallpaper on both sides of a building block (`WallpaperSkin`, `WallpaperSkin2`, `WallpaperRotation`, `WallpaperRotation2`) and how an entity's moving parts are posed (`Pivots`, `Values`, `LastEvent`, `EventCount`). `CameraViewPlayer` gains what the player is mounted on (`MountPrefabId`, `MountId`). `Pivots` uses a new `Quaternion` record in `RustPlusApi.Data.Cameras`.

### Changed

- **A camera subscribe no longer lists the tree cells the client has.** The server removed `known_tree_cells` from the protocol and now remembers what it sent to each connection.

### Fixed

- **FCM: a repeated `bytes` field keeps its last value.** `Extension.Data` and `DataMessageStanza.RawData` used to join the values together when a message carried the field more than once. The protobuf specification says the last one wins.

### Notes

- The camera changes were read from the decompiled server and are covered by tests, but have not been checked against a live server yet. Ray encoding and sampling did not change in this build.
- Shipped dependencies:
  - protobuf-net 3.4.68 (was 3.4.52). [3.4.57](https://github.com/protobuf-net/protobuf-net/releases/tag/3.4.57) fixed a security problem: a small message that mixed a repeated field with other fields could cost a great deal of CPU to read.
  - SixLabors.ImageSharp stays at 2.1.13.

---

### What's Changed

#### Features

- feat(camera): follow the server build 27502668 camera protocol ([#183](https://github.com/HandyS11/RustPlusApi/pull/183))

#### Documentation

- docs: mark beta.12 as released in the changelog ([#180](https://github.com/HandyS11/RustPlusApi/pull/180))

#### Dependencies

- Bump the nuget group with 3 updates ([#181](https://github.com/HandyS11/RustPlusApi/pull/181))
- Bump the nuget group with 4 updates ([#182](https://github.com/HandyS11/RustPlusApi/pull/182))

#### Internal

- ci: report removed proto fields as drift and gate on the scheduled Thursday ([#184](https://github.com/HandyS11/RustPlusApi/pull/184))

**Full Changelog**: [v2.0.0-beta.12...develop](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.12...develop)

## [2.0.0-beta.12] - 2026-12-21

beta.12 gets the Steam login working again. Around 19 December 2026 Facepunch began handing the Rust+ token to phone browsers only, so `RegisterWithRustPlusAsync` failed on every desktop with beta.10 and beta.11 ([#177](https://github.com/HandyS11/RustPlusApi/issues/177)).

### Upgrading from beta.11

No API changes. Update the packages you use together:

```sh
dotnet add package RustPlusApi.Fcm.Registration --version 2.0.0-beta.12
# …and any other RustPlusApi.* package you reference
```

### Fixed

- **The Steam login works again on Windows, Linux and macOS.** Facepunch's last step (`/app`) now sends the `rust-plus://rust-auth-session?steamId=…&token=…` redirect only when the browser's user agent names Android or iOS. Every desktop browser gets a page that sends it on to the Rust+ website instead. beta.11 therefore failed with "Facepunch refused the Steam login at its last step…": on Windows the message adds "although the browser was reported as non-Windows", because the old workaround reported Windows browsers as Linux. On those `/app` requests only, the library now reports its browser as Android Chrome on every OS, rewriting the `User-Agent`, `Sec-CH-UA-Platform` and `Sec-CH-UA-Mobile` headers. If Facepunch changes its check again, the refusal ends "although the browser was reported as Android".
- **The paste fallback works again.** `SteamLoginService.PasteInstructions` now tells the user to set the browser's user agent to a phone, keep the network log, and sign in once. Nothing visible happens when the sign-in works. The user then copies the URL of the failed `rust-auth-session?steamId=…` request. The old steps (a non-Windows user agent, then the `Location` header) no longer lead to an address.

### Notes

- Facepunch never calls back to a third-party application: it follows only its own return addresses. `SteamLoginService.BuildLoginUrl` no longer suggests passing an absolute address of your own, because the browser ends on the Rust+ website instead.
- The troubleshooting guide now explains the companion socket's handshake errors: 403 is an invalid or expired auth token, and 404 is a server id Facepunch doesn't know.
- Shipped dependencies:
  - protobuf-net 3.4.52 (was 3.4.51).
  - `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.*`, `System.Text.Json` and `System.Threading.Channels` 10.0.16 (were 10.0.15). `System.Text.Json` 10.0.16 fixes two .NET denial-of-service advisories, [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) and [GHSA-mr7c-36pq-2g89](https://github.com/advisories/GHSA-mr7c-36pq-2g89), which affect every 10.0 version up to 10.0.15. Only the netstandard2.0 builds of `RustPlusApi.Fcm` and `RustPlusApi.Fcm.Registration` take it as a package. On net10.0 it comes with the runtime, so keep the runtime updated.
  - SixLabors.ImageSharp stays at 2.1.13.

---

### What's Changed

#### Fixes

- fix(registration): report the login browser as Android, now that Facepunch hands the token only to phones ([#178](https://github.com/HandyS11/RustPlusApi/pull/178))

#### Documentation

- docs: mark beta.11 as released in the changelog ([#174](https://github.com/HandyS11/RustPlusApi/pull/174))
- docs: complete the beta.12 changelog for release ([#179](https://github.com/HandyS11/RustPlusApi/pull/179))

#### Dependencies

- Bump the nuget group with 16 updates ([#175](https://github.com/HandyS11/RustPlusApi/pull/175))
- Bump the nuget group with 5 updates ([#176](https://github.com/HandyS11/RustPlusApi/pull/176))

**Full Changelog**: [v2.0.0-beta.11...v2.0.0-beta.12](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.11...v2.0.0-beta.12)

## [2.0.0-beta.11] - 2026-12-05

beta.11 gets cameras working again on Rust servers from build 27096015 onwards, and adds the **entity view** that the server gives to Rust premium accounts. **Cameras work again:** that build changed how rays are encoded and sampled and rejects the old subscribe, so every camera call failed. The library now speaks the new protocol. It was verified live on a static CCTV camera, a PTZ camera, two auto turrets and two drones. **The entity view (camera view version 2)** streams what the camera sees as entities, with prefab ids and world positions. `RustPlusApi.Camera` can now place those entities and the players on the rendered image. This release also adds the new server info (map URLs, build info) and the in-game date.

**If you use cameras or implement `IRustPlus`, read [Breaking changes](#breaking-changes) first.**

### Upgrading from beta.10

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.11
dotnet add package RustPlusApi.Camera --version 2.0.0-beta.11
# …and any other RustPlusApi.* package you reference
```

With central package management, change the versions in `Directory.Packages.props` instead.

Saved FCM credentials and pairings keep working. A pairing can now arrive with an empty `ip` and port `0`. Facepunch then offers only the companion socket, so connect with `CompanionConnection` ([beta.10](https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.10)).

If you implement `IRustPlus` yourself, for example as a test double, add the two camera members listed below.

### Breaking changes

- **Cameras need server build 27096015 or later.** From that build on, the server rejects a subscribe that asks for no view version (error `update_app`) and sends rays in a new encoding. The library now asks for view version 1 and decodes only the new encoding. Current servers reject the old protocol, so no client can speak to both. Rays from an older server can no longer be rendered.
- **`CameraRenderer.AddRays` throws `InvalidDataException`** for a frame the server's encoder can't produce. That covers an unknown mode byte, a sample count outside the sampling cycle, a stream that ends early and out-of-range values. The whole frame is decoded before anything is painted, so the image keeps its previous state. Before, bad data rendered as garbage or threw `IndexOutOfRangeException`. Catch the exception where you feed frames to the renderer, as both camera samples now do.
- **`IRustPlus` gains `SubscribeToCameraAsync(string, CameraSubscribeOptions, CancellationToken)` and `OnCameraViewReceived`.** Third-party implementations of the interface must add them.
- **Two calls become ambiguous** between the old overloads and the new ones that take `CameraSubscribeOptions`. Name the argument, or leave it out:

  ```csharp
  // beta.10
  await rustPlus.SubscribeToCameraAsync(cameraId, default);
  await CameraController.SubscribeAsync(rustPlus, cameraId, null);

  // beta.11
  await rustPlus.SubscribeToCameraAsync(cameraId, cancellationToken: default);
  await CameraController.SubscribeAsync(rustPlus, cameraId, resubscribeInterval: null);
  ```

- **`CameraEntity.Name` is `null` instead of `""`** when the server sends no name. It sends none for players more than 10 m from the camera.
- **`RustPlusErrorCode` gains `UpdateApp` (16), `PlayerOnline` (17) and `InvalidId` (18)** for subscribe errors the server can now send. These errors used to map to `Unknown`. Existing values are unchanged.

### Cameras on build 27096015

Server build 27096015 broke cameras in three places. All three were read from the decompiled server and then checked against a live one:

1. **Subscribe version.** The server rejects a subscribe for view version 0. The client asks for version 1, rays only, unless you ask for the [entity view](#the-entity-view-rust-premium).
2. **Ray encoding.** Ray data is now an adaptive binary range coder. When 3 stored bytes per ray come out smaller, the server sends those instead. `RayDataDecoder` mirrors the server's encoder.
3. **Sampling order.** The server now cuts the image into 4×5-pixel tiles and walks them in 20 fixed phases, instead of the old seeded shuffle. `CameraFrame.SampleOffset` is now a position in that cycle.

Each device type was recorded on a live build 27133316 server, streaming about 17 frames a second: a static CCTV camera, a PTZ camera, two auto turrets and two drones. Six golden fixtures of 40 frames each now pin the renders pixel for pixel. Re-encoding the 240 decoded frames gives back the exact bytes the server sent.

The server also streams the trees around the camera (`AppTreeCells`). The client keeps track of the cells it has and lists them on each re-subscribe, as the server expects. Trees are not exposed in the API yet.

### The entity view (Rust premium)

View version 2 streams what the camera sees as entities alongside the rays, through the new `OnCameraViewReceived` event at about 17 views a second. Each entity carries its prefab id, world position, rotation and scale, and the state that changes how it looks: building grade, skin, flags, a turret's aim, crop growth and more. Players also carry their pose, clothing, body parts and what they hold. A full snapshot arrives when the subscription starts and every 10 s after that, with deltas in between.

```csharp
var response = await rustPlus.SubscribeToCameraAsync("CAM01", new CameraSubscribeOptions
{
    ViewVersion = CameraViewVersion.Entities,
    SkipRays = false,   // true: stop the ray stream once version 2 is granted
});

if (response.Data?.Version >= (uint)CameraViewVersion.Entities)
{
    rustPlus.OnCameraViewReceived += (_, view) =>
    {
        // view.IsFullSnapshot, view.Entities, view.RemovedEntityIds, view.CameraPosition, …
    };
}
```

The server grants version 2 only when the paired Steam account has the **Rust Premium Pass**, which it checks with Facepunch. For any other account the subscribe still succeeds, but `CameraInfo.Version` says 1 and rays keep flowing even with `SkipRays`. No server setting grants version 2: a `camerarenderer.version` below 2 can only withhold it. Both cases were verified live on all six devices, with and without the pass.

### Marking what the camera sees

`RustPlusApi.Camera` turns the stream into positions on the rendered image:

- **`CameraProjection`** places a point on the image. It inverts the server's ray setup, so a projected point lands on the pixel whose ray hit it.
  - `TryProject` takes camera-frame points, such as the players in a ray frame.
  - `TryProjectWorld` takes world points, such as the entities in a view.
- **`CameraScene`** folds the views into the set of entities in view. A snapshot replaces the set, and a delta adds, updates and removes entities. It is thread-safe. Its `LatestView` carries the camera pose that `TryProjectWorld` needs.
- **`CameraController`** gets four new members: `Options`, `HasEntityView`, `Scene` and `OnViewReceived`. A new `SubscribeAsync` overload takes `CameraSubscribeOptions` and sends them on every renewal.

```csharp
var response = await CameraController.SubscribeAsync(rustPlus, "PTZ01", new CameraSubscribeOptions
{
    ViewVersion = CameraViewVersion.Entities,
});
await using var camera = response.Data!;

if (camera.HasEntityView)
{
    camera.OnViewReceived += (_, _) =>
        Console.WriteLine($"{camera.Scene.Entities.Count} entities in view");
}
```

The camera sample shows the whole flow:

- `v` lists what is in view.
- `o` saves the render, plus a `_marked` copy with each player boxed and each entity marked.
- Capture mode records the views and a marked image.

### New

- **`ServerInfo`**: `LevelUrl`, `MapImageUrl`, `Changeset`, `Branch` and `BuildDate` (UTC), from server build 27096015.
  - The URLs are blank when the server hides its map.
  - The build fields are blank when the server has no build info.
  - A blank value maps to `null`.
- **`TimeInfo`**: `Year`, `Month`, `Day`, and `GameDateTime`, which combines them with `Time`. `GameDateTime` is the game's clock (`DateTimeKind.Unspecified`). It is `null` when the date is missing or invalid.
- **`CameraFrame`** and `CameraRaysEventArg`: `SampleCount`, `SampleJitter` and `JitterSeed`.
- **`CameraInfo.Version`**: the camera view version the server granted.

### Fixed

- **Cameras work again** on current servers. See [Cameras on build 27096015](#cameras-on-build-27096015).
- **The query and camera samples accept companion-only credentials.** They required `ip` and `port` even when `serverId` was set, so a pairing without them refused to start. `ip` and `port` are now required only for a direct connection.
- **The camera sample's capture mode** no longer spins at its deadline, printing hundreds of progress lines.
- **The Steam login no longer leaks an unobserved task exception** when the browser closes the debugging connection while a command is being sent. The fault was only reported, never rethrown, but it reached any `TaskScheduler.UnobservedTaskException` handler the host installs.
- **The camera docs** were checked against the decompiled server and a live one:
  - `no_player` means the server can't find the paired player's character. A destroyed camera answers `not_found`.
  - The subscribe error table lists every code, in the order the server checks them.
  - `CameraFrame.Distance` is how far the player controlling the device is from the camera, as a fraction of the device's control range.
  - `TimeOfDay` is the sky's day–night blend, not the hour.
  - Camera rotations are in radians.

### Notes

- The contracts come from server build 27096015, and regenerating them from build 27133316 gives the same result. `AppMarker.id` is now `uint32` on the wire, and `Marker.Id` stays `ulong?`.
- The entity view gives prefab ids, not names or models. Drawing the entities needs your own table of Rust prefabs.
- 27 methods in `RustPlus` and `RustPlusFcmSocket` now return their task directly instead of awaiting it. Their signatures and exceptions are unchanged, and their stack traces lose one frame ([#156](https://github.com/HandyS11/RustPlusApi/issues/156)).
- Shipped dependencies:
  - protobuf-net 3.4.51 (was 3.4.40).
  - `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.*`, `System.Text.Json` and `System.Threading.Channels` 10.0.15 (were 10.0.14). They stay on the 10.0 line because the 11.0 packages ship no net8.0 asset.
  - SixLabors.ImageSharp stays at 2.1.13.
- For contributors:
  - The code-style and naming rules and `VSTHRD202` are now build warnings, so `TreatWarningsAsErrors` fails on them ([#156](https://github.com/HandyS11/RustPlusApi/issues/156)).
  - The repository now has a contributing guide, a code of conduct and a pull request template ([#155](https://github.com/HandyS11/RustPlusApi/issues/155)).
  - A workflow labels each pull request from its Conventional Commits title, and the label picks its section in the release notes ([#155](https://github.com/HandyS11/RustPlusApi/issues/155)).
  - That workflow now runs on `pull_request`, because GitHub blocks `pull_request_target` on public repositories. A pull request from a fork gets a read-only token, so a maintainer labels it by hand ([#171](https://github.com/HandyS11/RustPlusApi/issues/171)).
  - The intermittent `WebSocketCdpTransportTests` failure in CI came from the Steam-login leak above, and is fixed with it ([#172](https://github.com/HandyS11/RustPlusApi/issues/172)).
  - The mock server waits for its client before broadcasting. This fixes a race in the integration tests ([#165](https://github.com/HandyS11/RustPlusApi/issues/165)).
  - This changelog ([#170](https://github.com/HandyS11/RustPlusApi/issues/170)).

---

### What's Changed

#### Features

- feat: apply server build 27096015 contracts (map URLs, build info, in-game date) ([#163](https://github.com/HandyS11/RustPlusApi/pull/163))
- feat(camera): opt into camera view version 2 and surface the entities in view ([#168](https://github.com/HandyS11/RustPlusApi/pull/168))
- feat(camera): mark what the camera sees — CameraProjection, CameraScene and the sample showcase ([#169](https://github.com/HandyS11/RustPlusApi/pull/169))

#### Fixes

- fix(camera): support the build 27096015 camera protocol (view version, range-coded rays, tile sampling) ([#164](https://github.com/HandyS11/RustPlusApi/pull/164))
- fix: let the samples accept companion-only credentials ([#166](https://github.com/HandyS11/RustPlusApi/pull/166))
- fix(registration): observe the reply CdpSession abandons in the close race ([#172](https://github.com/HandyS11/RustPlusApi/pull/172))

#### Documentation

- docs: add contributing guide, code of conduct, PR template and release-notes labels ([#155](https://github.com/HandyS11/RustPlusApi/pull/155))
- docs: add a changelog ([#170](https://github.com/HandyS11/RustPlusApi/pull/170))
- docs: add #171 and #172 to the beta.11 changelog ([#173](https://github.com/HandyS11/RustPlusApi/pull/173))

#### Dependencies

- Bump the nuget group with 16 updates ([#157](https://github.com/HandyS11/RustPlusApi/pull/157))
- Bump the nuget group with 10 updates ([#158](https://github.com/HandyS11/RustPlusApi/pull/158))
- Bump the nuget group with 3 updates ([#159](https://github.com/HandyS11/RustPlusApi/pull/159))
- Bump the nuget group with 3 updates ([#160](https://github.com/HandyS11/RustPlusApi/pull/160))
- Bump the nuget group with 3 updates ([#161](https://github.com/HandyS11/RustPlusApi/pull/161))

#### Internal

- build: close the analyzer and CI gaps that passed silently ([#156](https://github.com/HandyS11/RustPlusApi/pull/156))
- test: fix the mock-server broadcast race and the SonarQube CSS smells ([#165](https://github.com/HandyS11/RustPlusApi/pull/165))
- test(camera): golden renders of live build 27133316 frames + camera doc fixes ([#167](https://github.com/HandyS11/RustPlusApi/pull/167))
- ci: label pull requests on pull\_request, now that GitHub blocks pull\_request\_target ([#171](https://github.com/HandyS11/RustPlusApi/pull/171))

**Full Changelog**: [v2.0.0-beta.10...v2.0.0-beta.11](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.10...v2.0.0-beta.11)

## [2.0.0-beta.10] - 2026-11-06

beta.10 gets the library working again after Facepunch reworked the Rust+ login in October 2026. **Registration works again:** the Steam login now runs in a browser window the library opens and drives, and it captures Facepunch's new `rust-plus://` redirect. **Clients can connect through Facepunch's companion socket.** The official app uses this route now that Facepunch is phasing out direct connections to a server's app port. This release also removes the credentials website and fixes the findings of a security audit.

**Every beta user has code to change, so read [Breaking changes](#breaking-changes-1) first.** `RustPlusConnection` is now abstract, and `UseFacepunchProxy` is gone.

### Upgrading from beta.9

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.10
dotnet add package RustPlusApi.Fcm.Registration --version 2.0.0-beta.10
# …and any other RustPlusApi.* package you reference
```

With central package management, change the versions in `Directory.Packages.props` instead.

Saved FCM credentials (`rustplus.config.json`) and existing pairings still work for direct connections. A companion-socket connection also needs the server's id and a Steam auth token. See [Companion socket](#companion-socket).

### Breaking changes

- **`RustPlusConnection` is abstract.** It holds the player (`PlayerId`, `PlayerToken`). Choose the route with one of its two sealed types:

  ```csharp
  // beta.9
  new RustPlus(new RustPlusConnection(server, port, playerId, playerToken));

  // beta.10, straight to the server's app port
  new RustPlus(new DirectConnection(server, port, playerId, playerToken));
  // beta.10, through Facepunch's companion socket
  new RustPlus(new CompanionConnection(serverId, authToken, playerId, playerToken));
  ```

  `CompanionConnection` rejects `Guid.Empty` and a null or blank token when you build it, so an invalid combination never reaches the handshake.
- **`UseFacepunchProxy` is removed**, together with its `/game/{ip}/{port}` route. Facepunch's old relay answers HTTP 418 to every connection, so the flag could only fail. Code that sets it now fails to compile, where before it failed at runtime. A leftover `UseFacepunchProxy` configuration key is ignored.
- **`AddRustPlus(IConfiguration)` picks the route from the section.** A section with a `ServerId` key binds a `CompanionConnection` (`ServerId`, `AuthToken`, `PlayerId`, `PlayerToken`). Any other section binds a `DirectConnection`, as before.
- **The Steam login needs a Chromium-family browser.** `RegisterWithRustPlusAsync` launches Edge (tried first on Windows), Chrome, Brave or Chromium, including Flatpak builds, or the absolute path in `SteamLoginOptions.BrowserPath`. It detects and skips Snap browsers. If no usable browser is found (only Firefox, only Snap, or no display), set `SteamLoginOptions.ReadPastedAddress` to supply the `rust-plus://rust-auth-session?…` address copied from the browser's developer tools. Without it, the call throws `InvalidOperationException` and names the reason. Public signatures stay source-compatible, and `steamLoginPort` is accepted but no longer used.
- **The credentials website is removed.** This covers `apps/RustPlusApi.CredentialsWeb` and its `ghcr.io/handys11/rustplusapi-credentials` image, which has been deleted. Facepunch's rework broke its login, and neither of its modes could be fixed: a container can't open a browser window on the visitor's desktop, and a hosted site can't drive the visitor's browser. To get credentials, use `RustPlusApi.Fcm.Registration` or the Register console sample (`samples/RustPlus.Register.ConsoleApp`).

### Companion socket

`CompanionConnection` connects to `wss://companion-rust.facepunch.com/socket/{serverId}` and sends the auth token as the `rustplus.auth.v1` subprotocol. Both routes were tested against a live server, and `GetInfo` and `GetTime` succeeded on each.

| Value | Where it comes from |
|---|---|
| `ServerId` | `ServerPairing.ServerId` (new), from the in-game pairing push |
| `AuthToken` | `SteamLoginResult.Token`, returned by `RegisterWithRustPlusAsync`. It expires 14 days after the login, so a long-running app has to sign in again. |
| `PlayerId`, `PlayerToken` | `ServerPairing`, as before |

`CredentialsStore` does not save the auth token. It is a credential, so store it yourself.

Thanks to [JawadYzbk](https://github.com/JawadYzbk), whose fork commit this support is built on.

### Fixed

- **Registration works again.** Since early October 2026, Facepunch no longer redirects to a `localhost` return address after Steam sign-in, so `RegisterWithRustPlusAsync` never completed. The token now leaves only through `/app` → `302 rust-plus://rust-auth-session?steamId=…&token=…`. The library catches that redirect over the Chrome DevTools Protocol and never follows it, so the official Rust+ desktop app doesn't open, and the browser shows a "Done" page instead. It intercepts only Facepunch's `/app*` and `/login-failed*` requests and injects nothing into the page. The player sees Facepunch's third-party warning and presses every button themselves.
- **Windows:** Facepunch answers "Login Failed" at the `/app` step when the browser reports Windows. On those requests only, the library sends Linux in the User-Agent and `Sec-CH-UA-Platform` headers. This was verified on Windows 11 with Edge, and it depends on Facepunch keeping that check as it is.
- **The browser leaves nothing behind.** It runs in a fresh temporary profile, which is closed and deleted on every path. If a process is killed and leaves a profile behind, the next login removes it without touching a profile that is still in use.
- **Hardening from the security audit:**
  - New `RustPlusSocketOptions.MaxMessageSize` caps a reassembled WebSocket message at 64 MiB by default, and `int.MaxValue` turns the cap off. A message over the cap drops the connection through the normal fault path: `ErrorOccurred` is raised and pending requests fail.
  - `CameraRenderer` checks frame sizes before allocating. It rejects non-positive sizes, sizes past the 32768 short-coordinate range, and anything over 4096×4096 pixels.
  - The library starts the browser by its absolute path, never by a bare program name that could resolve to a file in the working directory.

### New

- **`ServerMapMonument.IsCustomName`** (`bool?`) exposes the `is_custom_name` field added in server build `25653776`. It is `true` when `token` is a literal custom name rather than a monument translation key. Servers older than that build leave the field out, and it maps to `null`.
- **Samples:** once paired, the Register app prints a companion-socket connection and a ready-to-copy `credentials.json`. The query and camera samples read optional `serverId` and `authToken` values.

### Notes

- **Known risk:** while a login runs, the browser's DevTools port on `127.0.0.1` has no authentication, so a local process could attach during that window. The browser picks the port itself (`--remote-debugging-port=0`) and the library reads it from the private profile folder, so no other process can claim the port first. The planned fix is to switch to `--remote-debugging-pipe`.
- Shipped dependencies: protobuf-net 3.4.40 (was 3.4.21). `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.*`, `System.Text.Json` and `System.Threading.Channels` are at 10.0.14 (were 10.0.11). SixLabors.ImageSharp stays at 2.1.13.
- For contributors:
  - The build now reports the `IDE*` code-style analyzers, which Roslyn skipped unless an error log was requested, and it gates `IDE0017` ([#132](https://github.com/HandyS11/RustPlusApi/issues/132)).
  - CD accepts only strict `vMAJOR.MINOR.PATCH[-prerelease]` tags ([#151](https://github.com/HandyS11/RustPlusApi/issues/151)).
  - SonarQube now measures coverage over the same lines as the local gate ([#131](https://github.com/HandyS11/RustPlusApi/issues/131)).

---

### What's Changed

#### Features

- feat(map): surface AppMap.Monument.is\_custom\_name ([#139](https://github.com/HandyS11/RustPlusApi/pull/139))
- feat: connect through Facepunch's companion socket (/socket/{serverId}) ([#152](https://github.com/HandyS11/RustPlusApi/pull/152))

#### Fixes

- fix(web): handle the two unawaited Promises SonarQube flagged, and lint wwwroot locally ([#144](https://github.com/HandyS11/RustPlusApi/pull/144))
- fix: address findings from the security audit ([#151](https://github.com/HandyS11/RustPlusApi/pull/151))
- fix(registration): drive the Steam login in a browser the library controls ([#153](https://github.com/HandyS11/RustPlusApi/pull/153))

#### Dependencies

- build(deps): bump the github-actions group with 4 updates ([#133](https://github.com/HandyS11/RustPlusApi/pull/133))
- Bump the nuget group with 15 updates ([#134](https://github.com/HandyS11/RustPlusApi/pull/134))
- Bump the nuget group with 4 updates ([#135](https://github.com/HandyS11/RustPlusApi/pull/135))
- Bump the nuget group with 3 updates ([#137](https://github.com/HandyS11/RustPlusApi/pull/137))
- Bump the nuget group with 3 updates ([#140](https://github.com/HandyS11/RustPlusApi/pull/140))
- Bump the nuget group with 16 updates ([#141](https://github.com/HandyS11/RustPlusApi/pull/141))
- Bump the nuget group with 1 update ([#142](https://github.com/HandyS11/RustPlusApi/pull/142))
- Bump the nuget group with 13 updates ([#143](https://github.com/HandyS11/RustPlusApi/pull/143))
- Bump the nuget group with 1 update ([#146](https://github.com/HandyS11/RustPlusApi/pull/146))
- build(deps-dev): bump the npm group in /apps/RustPlusApi.CredentialsWeb with 2 updates ([#145](https://github.com/HandyS11/RustPlusApi/pull/145))
- build(deps-dev): override minimatch to ^11.0.4 for GHSA-g3hv-75wg-m249 ([#147](https://github.com/HandyS11/RustPlusApi/pull/147))
- Bump the nuget group with 1 update ([#150](https://github.com/HandyS11/RustPlusApi/pull/150))
- build(deps-dev): bump typescript from 5.9.3 to 6.0.3 in /apps/RustPlusApi.CredentialsWeb, and ignore >= 6.1 in Dependabot ([#149](https://github.com/HandyS11/RustPlusApi/pull/149))

#### Internal

- test: close the reachable coverage gaps and align SonarQube's denominator ([#131](https://github.com/HandyS11/RustPlusApi/pull/131))
- build: make the IDE code-style analyzers reach the build, and gate IDE0017 ([#132](https://github.com/HandyS11/RustPlusApi/pull/132))
- ci(sonar): run the scanner engine on a Java 21 JDK instead of a provisioned JRE ([#148](https://github.com/HandyS11/RustPlusApi/pull/148))
- chore: remove the credentials website ([#154](https://github.com/HandyS11/RustPlusApi/pull/154))

**Full Changelog**: [v2.0.0-beta.9...v2.0.0-beta.10](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.9...v2.0.0-beta.10)

## [2.0.0-beta.9] - 2026-09-07

beta.9 changes only the credentials website. **The libraries are identical to beta.8** apart from their version number, so if you only use the NuGet packages there is nothing to do.

On the website, **the hosted mode is back.** Facepunch had stopped honoring the Steam login redirect for anything but a loopback return address. That broke the public-instance setup beta.8 documented. A hosted instance now gives Facepunch a loopback address that nothing listens on. The visitor's browser fails to connect and shows that address, and the visitor pastes it back into the page.

> [!NOTE]
> [v2.0.0-beta.10](https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.10) removed the credentials website after Facepunch's October 2026 login rework broke it, and its image has been deleted. This page describes the site as it shipped.

### Breaking changes (website)

- **`PublicBaseUrl` and `AllowInsecureBaseUrl` are deleted.** They were the site's only required settings, and a wrong value produced a login that silently never came back. If you still set them, the site ignores them and logs a message at startup. With them gone, the plain command works:

  ```sh
  docker run -p 127.0.0.1:8080:8080 ghcr.io/handys11/rustplusapi-credentials
  ```

### How the site decides its mode

The site works out the mode for each request, with nothing to configure. A request is **local** when its connection address is non-routable (loopback, RFC 1918 private space, link-local) **and** its `Host` header names a loopback host. Both halves are needed: anyone can forge the `Host` header, and behind a same-host proxy every visitor arrives from the same connection address. The connection half accepts private space because inside a container the connection is never loopback: the app sees the Docker gateway.

| | Local | Hosted |
|---|---|---|
| Return URL | the request's own origin | `http://localhost:<random port>/callback/<token>` |
| Callback | automatic redirect | the visitor pastes the address the browser failed to open |
| Pairing wait | offered | refused, unless `AllowRemotePairing` is set |

### New (website)

- **`AllowRemotePairing`**, off by default, lets a site self-hosted on a LAN address offer the pairing wait.
- **`POST /api/callback`** takes the pasted address. It parses the address before it uses up the single-use token, so a fumbled paste can be corrected.
- **Credentials can be revealed and copied**, not only downloaded. They stay hidden until you turn a toggle on, so they don't show during an incidental screen share.
- **`CreatedTtl` is 10 minutes**, to leave time for a Steam login with two-factor plus a copy and a paste.
- The page uses the package icon as its favicon.

### Security notes

- On a hosted instance the Steam token arrives in a POST body, not a request line, so it no longer appears in an access log.
- The paste flow has two exposures, documented on the page and in the README: the address passes through the visitor's clipboard, and it lands in their address bar and session history.
- A proxied deployment must do two things the app can't enforce:
  - Set `CredentialsWeb__KnownProxies__0`. Otherwise every visitor is accounted as the proxy, and one visitor loading the page can evict another's session in the middle of a login.
  - Reject foreign `Host` headers at the proxy, or set `AllowedHosts`. Otherwise a caller sending `Host: localhost` passes the local check and can take pairing slots.

### Fixed (website)

- The docs no longer recommend `PublicBaseUrl=https://…` for a public instance. That setup could not work against Facepunch's login ([#127](https://github.com/HandyS11/RustPlusApi/issues/127)).
- The two "at capacity" (429) messages suggested a `docker run` command that exited with code 1. They now give a command that works.

---

### What's Changed

#### Features

- feat(web)!: restore the hosted credentials instance via an out-of-band Steam callback ([#128](https://github.com/HandyS11/RustPlusApi/pull/128))
- feat(web): use the package icon as the site favicon ([#130](https://github.com/HandyS11/RustPlusApi/pull/130))

#### Documentation

- docs(web): tell the truth about CredentialsWeb being loopback-only ([#127](https://github.com/HandyS11/RustPlusApi/pull/127))

#### Internal

- chore(web): clear the SonarQube code smells on develop ([#129](https://github.com/HandyS11/RustPlusApi/pull/129))

**Full Changelog**: [v2.0.0-beta.8...v2.0.0-beta.9](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.8...v2.0.0-beta.9)

## [2.0.0-beta.8] - 2026-09-05

beta.8 makes the Steam login work **in any browser**. Facepunch's login honors a `returnUrl`, so the library now waits for a plain redirect to a loopback listener instead of driving Chrome over the DevTools Protocol, and Chrome is no longer required. This release also adds **`KickFromTeamAsync`** and **`ServerInfo.CamerasEnabled`** from Rust server build `25083359`. It introduces a **credentials website** that takes a player from nothing to working credentials in a browser.

> [!NOTE]
> Facepunch's October 2026 login rework broke both the `returnUrl` login and the website. [v2.0.0-beta.10](https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.10) replaces the login and removes the website.

**If you call `RegisterWithRustPlusAsync` or `SteamLoginService.LoginAsync`, read [Breaking changes](#breaking-changes-2) first.**

### Upgrading from beta.7

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.8
dotnet add package RustPlusApi.Fcm.Registration --version 2.0.0-beta.8
# …and any other RustPlusApi.* package you reference
```

If you implement `IRustPlus` yourself, a test double for example, add `KickFromTeamAsync`.

### Breaking changes

These are all in `RustPlusApi.Fcm.Registration`:

1. `SteamLoginService.LoginAsync` returns `SteamLoginResult` instead of `string`, and takes an optional `Action<string>? onLoginUrl` as its first parameter.
2. `FcmRegistration.RegisterWithRustPlusAsync` returns `SteamLoginResult` instead of `string`. It gains an optional `onLoginUrl` parameter **before** `cancellationToken`, so a positional call that passes a `CancellationToken` second must switch to a named argument.
3. The `CHROME_PATH` environment variable is no longer read.

`SteamLoginResult` carries the `Token` and the `SteamId`. This is the same Steam64 id that later arrives as `ServerPairing.PlayerId`.

### Steam login

- **No Chrome needed.** A full registration was completed through Firefox on a machine with no Chromium-family browser installed.
- `LoginAsync` binds a loopback `HttpListener`, reports the login URL, tries to open the default browser, and waits for the redirect. `onLoginUrl` always fires before that browser attempt, and a failed browser launch never fails the flow, so a headless host can print the URL and carry on.
- The callback path carries a 128-bit nonce, new on each run (`/callback/<nonce>`). The listener answers any other path with 404 and ignores it, so a page the user is browsing can't feed in a token of its own. The success page removes the token from browser history, and every response is sent with `Cache-Control: no-store`.
- `steamLoginPort: 0` picks a free port.
- `BuildLoginUrl` and `ParseCallback` are public and deterministic.

### New

- **`KickFromTeamAsync(ulong steamId, CancellationToken)`** returns `Task<Response>` and is shaped like `PromoteToLeaderAsync`. It comes from server build `25083359`. The server answers with a bare acknowledgment, and the roster change reaches you through the existing `OnTeamChanged` event.
- **`ServerInfo.CamerasEnabled`** (`bool?`) reports whether the server allows camera access. A server older than build `25083359` doesn't send the field, so it maps to `null`, not `false`.
- **The credentials website**, `apps/RustPlusApi.CredentialsWeb`, published as `ghcr.io/handys11/rustplusapi-credentials:2.0.0-beta.8`. The visitor logs in with Steam first, so a real Steam account gates the device registration that follows. It was built with these trust properties:
  - no credential reaches a log, which a test checks at `Trace` level;
  - the Steam token is dropped as soon as the device is registered;
  - the callback answers 302 and its return token works only once;
  - nothing is persisted, and a read-only container filesystem enforces that.

  Global, per-IP and pairing-slot caps, with a rolling hourly limit, bound abuse. The site works when run locally. The public-instance setup documented here could not work and was reworked in beta.9.
- **Sample:** the console app has a "Kick from Team" entry next to "Promote to Leader".

### Notes

- Shipped dependencies: **protobuf-net 3.4.21** (was 3.2.56). `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.*`, `System.Text.Json` and `System.Threading.Channels` are at 10.0.11 (were 10.0.10).
- For contributors:
  - The proto refresh misreported 13 fields as removed for build `25083359`. Facepunch's code generator had started dispatching single-field messages with `if` instead of `switch`, and the parser only read `switch`. ProtoGen now reads both shapes. A new field-loss guard fails the refresh (exit code 3) instead of reporting removals that might not be real, and `ilspycmd` is pinned ([#121](https://github.com/HandyS11/RustPlusApi/issues/121)).
  - SonarQube violations are cleared ([#113](https://github.com/HandyS11/RustPlusApi/issues/113), [#117](https://github.com/HandyS11/RustPlusApi/issues/117), [#125](https://github.com/HandyS11/RustPlusApi/issues/125)), including a protobuf-net 3.4 rule that was renumbered. SonarQube now merges the coverage reports from both target frameworks, where it used to read only one per file.

---

### What's Changed

#### Features

- feat!: browser-agnostic Steam login via returnUrl redirect ([#118](https://github.com/HandyS11/RustPlusApi/pull/118))
- feat(team): add KickFromTeamAsync + surface AppInfo.cameras\_enabled ([#124](https://github.com/HandyS11/RustPlusApi/pull/124))
- feat(web): credential-acquisition website ([#122](https://github.com/HandyS11/RustPlusApi/pull/122))

#### Fixes

- fix: resolve open SonarQube issues (S8969, PBN2013) ([#113](https://github.com/HandyS11/RustPlusApi/pull/113))
- fix: retarget the PBN2013 suppression to PBN3013 ([#117](https://github.com/HandyS11/RustPlusApi/pull/117))
- fix(proto): recover fields from if-dispatch, guard against silent field loss ([#121](https://github.com/HandyS11/RustPlusApi/pull/121))

#### Dependencies

- Bump the nuget group with 16 updates ([#112](https://github.com/HandyS11/RustPlusApi/pull/112))
- Bump the nuget group with 7 updates ([#114](https://github.com/HandyS11/RustPlusApi/pull/114))
- chore(deps): bump actions/setup-java from 5 to 6 in the github-actions group ([#115](https://github.com/HandyS11/RustPlusApi/pull/115))
- Bump the nuget group with 4 updates ([#116](https://github.com/HandyS11/RustPlusApi/pull/116))
- Bump the nuget group with 1 update ([#119](https://github.com/HandyS11/RustPlusApi/pull/119))

#### Internal

- chore: clear SonarQube violations and close coverage gaps ([#125](https://github.com/HandyS11/RustPlusApi/pull/125))

**Full Changelog**: [v2.0.0-beta.7...v2.0.0-beta.8](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.7...v2.0.0-beta.8)

## [2.0.0-beta.7] - 2026-08-07

beta.7 picks up the two fields that Rust's August 2026 server update (build `24587531`) added to the companion protocol. Both are additive, so beta.6 still parses data from new servers. It just drops the two new values.

### Upgrading from beta.6

No code changes are needed. All six packages ship under one version, so update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.7
# …and any other RustPlusApi.* package you reference
```

### New

| Protocol field | Surfaced as |
|---|---|
| `AppMarker.SellOrder.received_quantity_multiplier` | `VendingMachineItem.ReceivedQuantityMultiplier` (`float?`) |
| `AppCameraRays.sample_rotation` | `CameraFrame.SampleRotation` (`Vector3?`), inherited by `CameraRaysEventArg` |

Each property is `null` when the server doesn't send the field. `SampleRotation` is the orientation the camera rays were sampled with. `CameraRenderer` doesn't need it, because sample placement comes from its fixed shuffle buffer, so rendered images don't change.

### Notes

- No change to shipped dependencies.
- The monthly ProtoRefresh drift check found both fields ([#110](https://github.com/HandyS11/RustPlusApi/issues/110)), and they're copied verbatim from its report.

---

### What's Changed

#### Features

- feat: map received\_quantity\_multiplier and sample\_rotation (proto drift 24587531) ([#111](https://github.com/HandyS11/RustPlusApi/pull/111))

#### Dependencies

- Bump the nuget group with 2 updates ([#108](https://github.com/HandyS11/RustPlusApi/pull/108))
- Bump the nuget group with 1 update ([#109](https://github.com/HandyS11/RustPlusApi/pull/109))

**Full Changelog**: [v2.0.0-beta.6...v2.0.0-beta.7](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.6...v2.0.0-beta.7)

## [2.0.0-beta.6] - 2026-07-24

beta.6 adds **`OnTeamChanged`**. The protocol defines a `team_changed` broadcast that carries a fresh team snapshot, but the client had no handler for it. Each one was logged as an unknown broadcast and dropped.

### Upgrading from beta.5

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.6
# …and any other RustPlusApi.* package you reference
```

If you implement `IRustPlus` yourself, a test double for example, add the new event.

### New

- **`OnTeamChanged`** on `RustPlus` and `IRustPlus` raises a `TeamChangedEventArg` with the `PlayerId` (`ulong`) and the team (`TeamInfo?`). The team is mapped the same way as the result of `GetTeamInfoAsync`.

  ```csharp
  rustPlus.OnTeamChanged += (_, e) =>
      Console.WriteLine($"Team changed, leader is now {e.TeamInfo?.LeaderSteamId}");
  ```

- The `LiveEvents` sample subscribes to it.

### Notes

- No change to shipped dependencies.

---

### What's Changed

#### Features

- feat: raise OnTeamChanged for AppTeamChanged broadcasts ([#107](https://github.com/HandyS11/RustPlusApi/pull/107))

#### Dependencies

- Bump the nuget group with 1 update ([#106](https://github.com/HandyS11/RustPlusApi/pull/106))

**Full Changelog**: [v2.0.0-beta.5...v2.0.0-beta.6](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.5...v2.0.0-beta.6)

## [2.0.0-beta.5] - 2026-07-22

beta.5 fixes the clan endpoints, which failed against live servers once Rust released clans in game. **The server sends every clan timestamp in Unix milliseconds**, but the library read them as seconds. As a result, `GetClanInfoAsync` threw `ArgumentOutOfRangeException`, and `GetClanChatAsync` failed while its messages were enumerated.

### Upgrading from beta.4

No code changes are needed. All six packages ship under one version, so update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.5
# …and any other RustPlusApi.* package you reference
```

### Fixed

- These are now read as milliseconds: `ClanInfo.Created`, `ClanInfo.MotdTimestamp`, each member's `Joined` and `LastSeen`, each invite's `Timestamp`, and each clan message's `Time`. The fix covers `GetClanInfoAsync` and `GetClanChatAsync`, and also the `OnClanChatReceived` and `OnClanChanged` broadcasts, which had the same problem.
- Team timestamps are unchanged and still in seconds. Clans are the only part of the protocol that uses milliseconds.
- Verified against a live server: `GetClanInfoAsync` and `GetClanChatAsync` return correct dates. `SendClanMessageAsync` and `SetClanMotdAsync` were not affected and still work.

### Notes

- Shipped dependencies: `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.*`, `System.Text.Json` and `System.Threading.Channels` are at 10.0.10 (were 10.0.9).
- The test fixtures now use realistic millisecond values, so the suite would have caught this bug. Before the fix, 8 tests fail with the same exception seen live.

---

### What's Changed

#### Fixes

- Fix clan timestamp parsing: wire values are Unix milliseconds ([#96](https://github.com/HandyS11/RustPlusApi/pull/96))

#### Dependencies

- Bump SonarAnalyzer.CSharp from 10.28.0.143324 to 10.29.0.143774 ([#97](https://github.com/HandyS11/RustPlusApi/pull/97))
- Bump Microsoft.Bcl.AsyncInterfaces from 10.0.9 to 10.0.10 ([#98](https://github.com/HandyS11/RustPlusApi/pull/98))
- Bump Microsoft.CodeAnalysis.NetAnalyzers from 10.0.301 to 10.0.302 ([#99](https://github.com/HandyS11/RustPlusApi/pull/99))
- Bump Microsoft.Extensions.Configuration and Microsoft.Extensions.Configuration.Binder ([#101](https://github.com/HandyS11/RustPlusApi/pull/101))
- Bump Microsoft.Extensions.DependencyInjection from 10.0.9 to 10.0.10 ([#102](https://github.com/HandyS11/RustPlusApi/pull/102))
- chore(deps): bump the github-actions group with 3 updates ([#105](https://github.com/HandyS11/RustPlusApi/pull/105))

**Full Changelog**: [v2.0.0-beta.4...v2.0.0-beta.5](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.4...v2.0.0-beta.5)

## [2.0.0-beta.4] - 2026-07-07

beta.4 is about **reads that never throw on a successful reply**. `GetMapMarkersAsync` no longer throws on a marker type it doesn't know. A strict entity getter called on the wrong entity type now returns a failed `Response` instead of throwing. The new `OnEntityChanged` event reports every entity broadcast before the library guesses what kind of device sent it. Map markers also gain rotation, three new marker types, and the full raw data on unknown markers.

**If you catch exceptions from the entity getters, or rely on `0`, `false` or `""` for missing marker fields, read [Behavior changes](#behavior-changes) first.**

### Upgrading from beta.3

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.4
# …and any other RustPlusApi.* package you reference
```

If you implement `IRustPlus` yourself, a test double for example, add `GetSmartDeviceInfoAsync` and `OnEntityChanged`.

### Behavior changes

- **No exception escapes from a successful reply.** When the server answers but the result can't be mapped, the call now returns a failed `Response` with the new `RustPlusErrorCode.ClientMappingFailed` and the mapper's message. For example, `GetSmartSwitchInfoAsync(alarmId)` used to throw a raw `InvalidOperationException` that looked just like a transport failure. `OperationCanceledException` still propagates.
- **Missing optional marker fields map to `null`**, the same as every other optional field: `PlayerMarker.SteamId` (was `0`), `IsOutOfStock` (was `false`), `Name` (was `""`).
- **Unknown marker types go to `MapMarkers.UnknownMarkers`.** `GetMapMarkersAsync` used to throw on them.
- **Storage broadcasts are routed more reliably.** A broadcast counts as a storage monitor when it has items, a capacity above 0, or protection set. Tool-cupboard broadcasts sometimes leave out the capacity:
  - Broadcasts with only protection or only items now reach `OnStorageMonitorTriggered`. They used to go to `OnSmartDeviceTriggered` whenever the capacity was missing.
  - Storage broadcasts with `value == true` and no items no longer raise `OnStorageMonitorTriggered`. They carry no contents, so handling them would wipe the state you track. `OnEntityChanged` still reports them.
  - One case is still ambiguous: a storage broadcast that carries only `value` looks exactly like a switch, and it still goes to `OnSmartDeviceTriggered`.

### New

- **`GetSmartDeviceInfoAsync`** reads any switch or alarm without knowing which one it is. The server answers `getEntityInfo` with the entity's actual type, and switch and alarm payloads are identical. The strict `GetSmartSwitchInfoAsync` and `GetAlarmInfoAsync` remain.
- **`OnEntityChanged`** is raised for every `EntityChanged` broadcast, before any routing guess, with the raw payload in an `EntityChangedEventArg`: `Id`, `Value`, `Capacity`, `HasProtection`, `ProtectionExpiry` and `Items`. Missing fields are `null`. If you know which ids you paired, this is the event to rely on.
- **Markers:**
  - `Rotation` on cargo ship, CH47, patrol helicopter and travelling vendor markers. Player markers don't have it, because the server doesn't send it for players.
  - New `ExplosionMarker`, `CrateMarker` and `GenericRadiusMarker` types, with a `MarkerColor` RGBA record, in new `ExplosionMarkers`, `CrateMarkers` and `GenericRadiusMarkers` dictionaries.
  - `UnknownMarker` carries every raw `AppMarker` field, including the numeric `RawType`.
- **Docs:**
  - `ServerMap`'s dimensions are documented as pixels of `JpgImage`, together with the transform from world to pixel coordinates.
  - All entity getters now document that `getEntityInfo` subscribes the connection to that entity's broadcasts on the server, even when the read fails on a type mismatch.

### Notes

- Shipped dependencies: `System.Text.Json` and `System.Threading.Channels` 10.0.9 (were 10.0.8 and 10.0.0).

---

### What's Changed

#### Features

- beta.4: full AppMarker surface, new marker types, no-throw dispatch ([#94](https://github.com/HandyS11/RustPlusApi/pull/94))
- beta.4: entity-info reads never throw on success; raw OnEntityChanged + hardened routing ([#95](https://github.com/HandyS11/RustPlusApi/pull/95))

#### Dependencies

- Bump dotnet-stryker from 4.14.2 to 4.15.0 ([#85](https://github.com/HandyS11/RustPlusApi/pull/85))
- Bump Microsoft.NET.Test.Sdk from 18.6.0 to 18.7.0 ([#86](https://github.com/HandyS11/RustPlusApi/pull/86))
- Bump Microsoft.VisualStudio.Threading.Analyzers from 17.14.15 to 18.7.23 ([#87](https://github.com/HandyS11/RustPlusApi/pull/87))
- Bump System.Text.Json from 10.0.8 to 10.0.9 ([#88](https://github.com/HandyS11/RustPlusApi/pull/88))
- Bump System.Threading.Channels from 10.0.0 to 10.0.9 ([#89](https://github.com/HandyS11/RustPlusApi/pull/89))
- Bump dotnet-stryker from 4.15.0 to 4.16.0 ([#90](https://github.com/HandyS11/RustPlusApi/pull/90))
- Bump jetbrains.resharper.globaltools from 2026.1.3 to 2026.1.4 ([#91](https://github.com/HandyS11/RustPlusApi/pull/91))
- Bump Microsoft.CodeAnalysis.CSharp from 5.3.0 to 5.6.0 ([#92](https://github.com/HandyS11/RustPlusApi/pull/92))
- Bump SonarAnalyzer.CSharp from 10.27.0.140913 to 10.28.0.143324 ([#93](https://github.com/HandyS11/RustPlusApi/pull/93))

**Full Changelog**: [v2.0.0-beta.3...v2.0.0-beta.4](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.3...v2.0.0-beta.4)

## [2.0.0-beta.3] - 2026-06-22

beta.3 renames event and notification types to match what the protocol can actually tell apart. A smart switch and a smart alarm look identical in an entity broadcast, so the switch-named event and types become **`SmartDevice*`**. In the FCM package, **every notification now carries `ServerId` and `PersistentId`**, and alarms get their own `AlarmNotification` type. You can also read back and save the persistent ids the listener collects, so a restart no longer replays old notifications.

**This release renames public types and events, so read [Breaking changes](#breaking-changes-3) first.**

### Upgrading from beta.2

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.3
dotnet add package RustPlusApi.Fcm --version 2.0.0-beta.3
# …and any other RustPlusApi.* package you reference
```

Most of the work is renames:

| beta.2 | beta.3 |
|---|---|
| `OnSmartSwitchTriggered` | `OnSmartDeviceTriggered` |
| `SmartSwitchEventArg` | `SmartDeviceEventArg` |
| `SmartSwitchInfo`, `AlarmInfo` | `SmartDeviceInfo` |
| `EntityChangedToModel.ToSmartSwitchEvent()` | `ToSmartDeviceEvent()` |
| `AlarmEvent` (FCM) | `AlarmNotification` |
| `MessageDataToEventModel.ToAlarmEvent()` | `ToAlarmNotification(Guid serverId, string? persistentId)` |

### Breaking changes

In `RustPlusApi`:

- **`OnSmartSwitchTriggered` is now `OnSmartDeviceTriggered`**, and it raises `SmartDeviceEventArg`. The `EntityChanged` broadcast carries no entity type, so a switch and an alarm can't be told apart at that point. The old name promised more than the protocol delivers. To learn a device's type, query it.
- **`SmartSwitchInfo` and `AlarmInfo` are merged into `SmartDeviceInfo`.** Both were `{ bool IsActive }`. `GetSmartSwitchInfoAsync`, `GetAlarmInfoAsync`, `SetSmartSwitchValueAsync`, `StrobeSmartSwitchAsync` and `ToggleSmartSwitchAsync` return `Response<SmartDeviceInfo?>`. The getters still check the entity type.

In `RustPlusApi.Fcm`:

- **`OnAlarmTriggered` raises `AlarmNotification?`** instead of `AlarmEvent?`, and `AlarmEvent` is removed. `AlarmNotification` keeps `Title` and `Message` and adds `ServerId` and `PersistentId`.
- **`Notification<T>` derives from the new `NotificationBase`**, which holds `ServerId` and `PersistentId`. Existing code that reads `Notification<T>` keeps compiling.

  ```text
  NotificationBase            ServerId, PersistentId
   ├─ Notification<T>         + PlayerId, PlayerToken, Data    (pairing)
   └─ AlarmNotification       + Title, Message                 (alarms)
  ```

- **The listener no longer clears the persistent-id collection you pass in when it logs in.** You now own that collection's lifetime, including evicting old ids.

### New

- **`RustPlusFcmSocket.PersistentIds`** is a never-null `IReadOnlyCollection<string>` snapshot. **`PersistentIdReceived`** fires for each new id. Both are on `IRustPlusFcmSocket` too. Save the ids as they arrive and pass them back at the next start, so a restart doesn't replay notifications you already handled. Before this, that only worked across a reconnect.
- **`AlarmNotification.ServerId`** tells you which server an alarm came from. The alarm push carries no entity id, name or type (checked against a live payload), so the alarm that fired can't be identified.

### Notes

- Shipped dependencies: `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` and `Microsoft.Extensions.Options` 10.0.9 (were 10.0.8).
- For contributors: a netstandard2.0 `Index`/`Range` polyfill allows range syntax on both targets ([#84](https://github.com/HandyS11/RustPlusApi/issues/84)).

---

### What's Changed

#### Features

- Expose alarm server id + rename OnSmartSwitchTriggered to OnSmartDeviceTriggered ([#82](https://github.com/HandyS11/RustPlusApi/pull/82))
- FCM notification overhaul: persistentIds round-trip + unified notification hierarchy ([#83](https://github.com/HandyS11/RustPlusApi/pull/83))
- Rename SmartSwitch\* to SmartDevice\* + fix IDE0057 range-operator code smell ([#84](https://github.com/HandyS11/RustPlusApi/pull/84))

#### Dependencies

- Bump jetbrains.resharper.globaltools from 2026.1.2 to 2026.1.3 ([#76](https://github.com/HandyS11/RustPlusApi/pull/76))
- Bump Microsoft.Extensions.DependencyInjection from 10.0.8 to 10.0.9 ([#77](https://github.com/HandyS11/RustPlusApi/pull/77))
- Bump Microsoft.Extensions.Logging.Console from 10.0.8 to 10.0.9 ([#80](https://github.com/HandyS11/RustPlusApi/pull/80))
- Bump Microsoft.Extensions.DependencyInjection.Abstractions and Microsoft.Extensions.Options ([#81](https://github.com/HandyS11/RustPlusApi/pull/81))
- Bump Microsoft.Extensions.DependencyInjection.Abstractions and Microsoft.Extensions.Logging.Abstractions ([#79](https://github.com/HandyS11/RustPlusApi/pull/79))

**Full Changelog**: [v2.0.0-beta.2...v2.0.0-beta.3](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.2...v2.0.0-beta.3)

## [2.0.0-beta.2] - 2026-06-19

beta.2 fixes a type-width bug in `RustPlusApi.Fcm`. **Entity ids are 64-bit in the protocol, but the pairing notifications modeled them as `int?`.** Pairing an entity whose id is above `int.MaxValue` either lost the id or failed to deserialize, so the notification never arrived. This release also adds `ServerInfo.NexusId`, which the protocol carries but the library dropped.

### Upgrading from beta.1

All six packages ship under one version. Update the ones you use together:

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.2
dotnet add package RustPlusApi.Fcm --version 2.0.0-beta.2
# …and any other RustPlusApi.* package you reference
```

### Breaking changes

All in `RustPlusApi.Fcm`:

| Member | beta.1 | beta.2 |
|---|---|---|
| `Body.EntityId`, `EntityEvent.EntityId` | `int?` | `ulong?` |
| `EntityEvent.EntityType` | `int?` | `EntityType?`, a new enum |
| `OnSmartSwitchPairing`, `OnSmartAlarmPairing`, `OnStorageMonitorPairing` | `Notification<int?>` | `Notification<ulong?>` |
| `BodyToEventModel.ToEntityId()` | `int?` | `ulong?` |

The new `RustPlusApi.Fcm.Data.Events.EntityType` enum mirrors the protocol's `AppEntityType`. It is defined in the FCM package, so the package still doesn't depend on `RustPlusApi`.

### New

- **`ServerInfo.NexusId`** (`int?`). It is `null` when the server doesn't send the field, not `0`.

### Notes

- Shipped dependencies: `Microsoft.Bcl.AsyncInterfaces`, `Microsoft.Extensions.Configuration` and `Microsoft.Extensions.Configuration.Binder` 10.0.9 (were 10.0.8).
- For contributors:
  - The weekly mutation run had dropped to 60.66% on `RustPlusApi.Camera`, because Stryker ran only the unit tests against it. It now runs the integration tests too, and the score is 90.52% ([#68](https://github.com/HandyS11/RustPlusApi/issues/68)).
  - The pre-push format gate now enforces ReSharper's member ordering ([#69](https://github.com/HandyS11/RustPlusApi/issues/69)).

---

### What's Changed

#### Fixes

- Fix FCM entity ID type width + add ServerInfo.NexusId ([#75](https://github.com/HandyS11/RustPlusApi/pull/75))

#### Dependencies

- Bump Microsoft.CodeAnalysis.NetAnalyzers from 10.0.300 to 10.0.301 ([#72](https://github.com/HandyS11/RustPlusApi/pull/72))
- Bump dotnet-reportgenerator-globaltool from 5.4.7 to 5.5.10 ([#70](https://github.com/HandyS11/RustPlusApi/pull/70))
- Bump Microsoft.Bcl.AsyncInterfaces from 10.0.8 to 10.0.9 ([#71](https://github.com/HandyS11/RustPlusApi/pull/71))
- Bump Microsoft.Extensions.Configuration from 10.0.8 to 10.0.9 ([#73](https://github.com/HandyS11/RustPlusApi/pull/73))
- Bump Microsoft.Extensions.Configuration.Binder from 10.0.8 to 10.0.9 ([#74](https://github.com/HandyS11/RustPlusApi/pull/74))

#### Internal

- test: restore the mutation gate and lift coverage (Camera + DI packages) ([#68](https://github.com/HandyS11/RustPlusApi/pull/68))
- style: enforce ReSharper member ordering in the format gate ([#69](https://github.com/HandyS11/RustPlusApi/pull/69))

**Full Changelog**: [v2.0.0-beta.1...v2.0.0-beta.2](https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.1...v2.0.0-beta.2)

## [2.0.0-beta.1] - 2026-06-12

RustPlusApi 2.0 is a ground-up rework of the library, and beta.1 is its first preview. **It runs everywhere from .NET Framework 4.6.2 to .NET 10**, because every package now targets netstandard2.0 and net10.0. It replaces Google.Protobuf with protobuf-net and grows from two packages to six. The new packages cover **camera streaming**, **native credential registration** (no more rustplus.js CLI), and **dependency injection**. The client also gains clans, Nexus, cameras, cancellation, `IAsyncDisposable`, `ILogger` logging and typed error codes.

**If you're coming from 1.x, read [Upgrading from 1.4](#upgrading-from-14) first.** The constructor, the entity-id type and several return types have changed.

### Packages

| Package | What it does |
|---|---|
| `RustPlusApi` | WebSocket client for a server's Rust+ app port |
| `RustPlusApi.Fcm` | Listens for pairing and alarm push notifications |
| `RustPlusApi.Fcm.Registration` (**new**) | Gets the FCM and Rust+ credentials in C#: GCM check-in, Firebase/FCM/Expo registration, Steam login, Rust Companion registration |
| `RustPlusApi.Camera` (**new**) | `CameraController` sessions and `CameraRenderer` (frame → image, with ImageSharp) |
| `RustPlusApi.Extensions.DependencyInjection` (**new**) | `AddRustPlus`, `AddRustPlusFactory` |
| `RustPlusApi.Fcm.Extensions.DependencyInjection` (**new**) | `AddRustPlusFcm`, `AddRustPlusFcmFactory` |

### Upgrading from 1.4

```sh
dotnet add package RustPlusApi --version 2.0.0-beta.1
dotnet add package RustPlusApi.Fcm --version 2.0.0-beta.1
```

- **The constructor takes a `RustPlusConnection`.** Options and logging are separate, optional parameters:

  ```csharp
  // 1.4
  var rustPlus = new RustPlus(server, port, playerId, playerToken);

  // 2.0.0-beta.1
  var rustPlus = new RustPlus(
      new RustPlusConnection(server, port, playerId, playerToken),
      options,         // RustPlusSocketOptions?, null for defaults
      loggerFactory);  // ILoggerFactory?, null for no logging
  ```

  The same applies to `RustPlusFcm(credentials, persistentIds, options, loggerFactory)`.
- **`RustPlusLegacy` is removed.** It has been obsolete since 1.3. Use `RustPlus`, or `SendRequestAsync(AppRequest)` for a raw request.
- **Entity ids are `ulong`** (they were `uint`). The server's ids are 64-bit, and 1.x truncated them without warning. This affects the `entityId`, `alarmId` and `smartSwitchId` parameters, `Marker.Id`, the `MapMarkers` dictionaries, `CameraEntity.EntityId` and the event args.
- **`PromoteToLeaderAsync` and `SetSubscriptionAsync` return `Response`**, not `Response<bool?>`.
- **Every request method takes an optional `CancellationToken`** as its last parameter.
- **`SetPlayer` is removed.** A client's identity is fixed when you create it, so create a new client for a new player.
- **FCM events are spelled correctly:** `OnParing` → `OnPairing`, `OnEntityParing` → `OnEntityPairing`, `OnSmartSwitchParing` → `OnSmartSwitchPairing`, `OnSmartAlarmParing` → `OnSmartAlarmPairing`, `OnStorageMonitorParing` → `OnStorageMonitorPairing`.
- **Sending while disconnected throws `InvalidOperationException` right away.** In 1.4 the request stayed in the queue and the call never returned.
- **Disposal:** `IRustPlus` and `IRustPlusFcm` are `IDisposable` and `IAsyncDisposable`, so `await using` works.
- **Protocol renames:** `AppMap.Monument.name` is now `token`, and `AppMarkerType.Unknow` is now `Undefined`.

### New

#### Client

- **Clans:** `GetClanInfoAsync`, `GetClanChatAsync`, `SendClanMessageAsync`, `SetClanMotdAsync`, plus the `OnClanChatReceived` and `OnClanChanged` events.
- **Nexus:** `GetNexusAuthAsync`.
- **Cameras:** `SubscribeToCameraAsync`, `SendCameraInputAsync`, `UnsubscribeFromCameraAsync` and `OnCameraRaysReceived`.
- **Error codes:** `ErrorMessage.Code` returns a `RustPlusErrorCode`, so you can branch on an error without matching its text.
- **Logging:** pass an `ILoggerFactory` to get leveled, structured logs from the socket lifecycle. Without one, logging is a no-op.
- **Options:** `RustPlusSocketOptions` sets `RequestTimeout` (30 s), `KeepAliveInterval` (20 s), `TeardownTimeout` (5 s) and `ReceiveBufferSize` (64 KiB). Each client takes a copy, so changing a shared options object later doesn't affect live clients.
- **Protocol fields from server build `23601104`:** time of day, camera position and camera rotation on `CameraFrame`; `ClanInfo.Score` and the `can_access_score_events` role permission; `VendingMachineItem.PriceMultiplier`; and `TravellingVendorMarker`, which used to throw.
- `RustPlusConnection` leaves the player token out of its `ToString()`, so the token can't leak into logs.

#### Camera

- **`CameraController.SubscribeAsync(rustPlus, cameraId)`** opens a managed session. It renews the subscription before the server stops streaming, forwards frames through `OnFrameReceived`, and reports failed renewals through `OnKeepAliveFailed`. A renewal fails with `NoPlayer` after the camera is destroyed in game, for example.
- **Device kinds:** `IsAutoTurret`, `IsDrone`, `IsPtzCamera` and `IsStaticCamera`, derived from control flags observed on live devices. `IsAutoTurret` keys off `Reload`, unlike rustplus.js, which uses `Crosshair`, because a drone can show a crosshair too.
- **Inputs are checked against the device.** The server acknowledges every camera input as a success, even when the device can't perform it. So `ZoomAsync`, `ShootAsync` and `ReloadAsync` refuse with `RustPlusErrorCode.NotSupported` on the wrong kind of device, and nothing is sent. This matters most for zoom, which shares `FirePrimary` with turret fire: an unchecked zoom on a turret fires it.
- **Drones fly.** `MoveAsync(buttons, duration)` sends input every 50 ms for the hold duration (500 ms by default), because a drone only moves while it receives a continuous stream of input. `Sprint` ascends and `Duck` descends, and a parked drone responds only to `Sprint` (take-off). `LookAsync(dx, dy)` turns the view.
- **`CameraRenderer`** turns a frame into an image. Golden tests pin its output against frames captured from all four device kinds.
- Not verified: turret actuation. The test server's turret was deactivated, so the acknowledgments only prove the input reached the server.

#### Registration

```csharp
var registration = new FcmRegistration();
var credentials = await registration.AcquireCredentialsAsync();             // GCM, Firebase, FCM, Expo
var steamToken = await registration.RegisterWithRustPlusAsync(credentials); // Steam login, Rust Companion
CredentialsStore.Save("rustplus.config.json", credentials);

using var listener = new PairingListener(credentials);
var pairing = await listener.WaitForServerPairingAsync();                   // pair in game
```

- The Steam login opens Chrome or Edge. The library looks for the browser in this order: `CHROME_PATH`, the usual install paths (including Edge on Windows), `PATH`, then Flatpak.
- On .NET 10 on Unix, `CredentialsStore.Save` makes the file readable and writable by its owner only. Treat the file as a secret on every platform.

#### Dependency injection

- **`AddRustPlus`** has three overloads: an explicit `RustPlusConnection`, an `IConfiguration` section, or a connection resolved from the service provider. Each registers a singleton that the container disposes. **`AddRustPlusFactory`** gives you an `IRustPlusFactory` for connections you only know at runtime, and you own the clients it creates.
- **`AddRustPlusFcm`** has two overloads and no configuration overload, because credentials are secrets. **`AddRustPlusFcmFactory`** gives you an `IRustPlusFcmFactory`.
- Logging comes from the host's `ILoggerFactory`, and tuning comes through `IOptions<T>`. Nothing connects on its own. Registering twice is harmless: the first registration wins.

### Fixed

- **Replies go to the request that asked for them.** 1.4 handed every incoming message, broadcasts included, to the oldest waiting request. A team-chat broadcast that arrived while a request was pending could be returned as that request's reply. 2.0 matches replies to requests by sequence number.
- **Requests time out** after `RequestTimeout` (30 s by default). In 1.4, a request whose reply never came waited forever.
- **Entity ids are no longer truncated** (see the switch to `ulong` above).
- **Errors no longer vanish.** If the send loop fails, it raises `ErrorOccurred` and fails the pending requests, and connect and disconnect run one at a time instead of racing.

### Notes

- **The documentation site was redesigned** at <https://handys11.github.io/RustPlusApi/>. It has a guide for each package, a Troubleshooting page and a Recipes page.
- Shipped dependencies: protobuf-net 3.2.56 (replaces Google.Protobuf), `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options`, `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Configuration.Binder` 10.0.8, and SixLabors.ImageSharp 2.1.13 (Camera). On netstandard2.0 they also include `Microsoft.Bcl.AsyncInterfaces` 10.0.8, `System.Text.Json` 10.0.8 and `System.Threading.Channels` 10.0.0.
- New in the repository: `SECURITY.md` (private reporting through GitHub Security Advisories), issue templates and discussion forms.
- For contributors:
  - An in-process mock Rust+ server backs the integration tests, and every test project runs on both target frameworks.
  - CI enforces a coverage gate (95% line, 90% branch) and runs Stryker mutation testing.
  - A monthly ProtoRefresh workflow decompiles the Rust dedicated server and opens an issue when the protocol drifts.

---

### What's Changed

#### Features

- feat: RustPlusApi v2 — multi-targeting, protobuf-net, camera & native FCM registration ([#55](https://github.com/HandyS11/RustPlusApi/pull/55))
- feat!: ILogger logging + RustPlusConnection constructor ([#61](https://github.com/HandyS11/RustPlusApi/pull/61))
- feat!: dependency-injection support — DI packages + constructor-injected logging ([#62](https://github.com/HandyS11/RustPlusApi/pull/62))
- feat!: CameraController — keep-alive session, device-kind checks, capability-gated inputs, drone flight ([#66](https://github.com/HandyS11/RustPlusApi/pull/66))

#### Fixes

- fix: sample fixes — camera sample offset, broadcast-reply acks, FCM stream tracking, diagnostics logging ([#64](https://github.com/HandyS11/RustPlusApi/pull/64))
- fix: resolve engineering-review findings — socket hardening, error codes, registration robustness ([#65](https://github.com/HandyS11/RustPlusApi/pull/65))

#### Documentation

- docs: redesign DocFX site with Rust theme, expand articles, align READMEs ([#60](https://github.com/HandyS11/RustPlusApi/pull/60))
- docs: add SECURITY policy, issue templates, and discussion forms ([#67](https://github.com/HandyS11/RustPlusApi/pull/67))

#### Internal

- chore: resolve SonarQube code smells and improve coverage ([#59](https://github.com/HandyS11/RustPlusApi/pull/59))
- chore: ReSharper formatting, SonarQube fixes, landing-page CTA alignment ([#63](https://github.com/HandyS11/RustPlusApi/pull/63))

**Full Changelog**: [1.4.0...v2.0.0-beta.1](https://github.com/HandyS11/RustPlusApi/compare/1.4.0...v2.0.0-beta.1)

## [1.4.0] - 2025-12-08

RustPlusApi 1.4.0 moves both packages, `RustPlusApi` and `RustPlusApi.Fcm`, to **.NET 10**. The API is unchanged.

### Upgrading from 1.3

```sh
dotnet add package RustPlusApi --version 1.4.0
dotnet add package RustPlusApi.Fcm --version 1.4.0
```

**1.4.0 targets `net10.0` only**, so a project on .NET 8 or .NET 9 can't install it. Stay on 1.3.0 for those projects, or move to 2.0, which also targets netstandard2.0.

### Notes

- Shipped dependencies: Google.Protobuf 3.33.2 (was 3.31.1) and protobuf-net 3.2.56 (was 3.2.52).

---

### What's Changed

#### Features

- Update target framework to net10.0 and bump package versions to 1.4.0 ([#47](https://github.com/HandyS11/RustPlusApi/pull/47))

#### Dependencies

- Bump protobuf-net from 3.2.52 to 3.2.56 ([#42](https://github.com/HandyS11/RustPlusApi/pull/42))
- Bump Google.Protobuf from 3.31.1 to 3.32.0 ([#43](https://github.com/HandyS11/RustPlusApi/pull/43))
- Bump Google.Protobuf from 3.32.0 to 3.32.1 ([#44](https://github.com/HandyS11/RustPlusApi/pull/44))
- Bump Google.Protobuf from 3.32.1 to 3.33.0 ([#45](https://github.com/HandyS11/RustPlusApi/pull/45))
- Bump Google.Protobuf from 3.33.0 to 3.33.1 ([#46](https://github.com/HandyS11/RustPlusApi/pull/46))
- Bump Google.Protobuf from 3.33.1 to 3.33.2 ([#48](https://github.com/HandyS11/RustPlusApi/pull/48))

**Full Changelog**: [1.3.0...1.4.0](https://github.com/HandyS11/RustPlusApi/compare/1.3.0...1.4.0)

## [1.3.0] - 2025-07-02

RustPlusApi 1.3.0 tidies the API. Both packages get **interfaces** (`IRustPlus`, `IRustPlusSocket`, `IRustPlusFcm`, `IRustPlusFcmSocket`), so you can mock them and register them in a container. The FCM classes get shorter names, and **Newtonsoft.Json and BouncyCastle are no longer dependencies**. FCM pairing notifications work again, thanks to [devedse](https://github.com/devedse). `RustPlusLegacy` is marked obsolete.

**If you use `RustPlusApi.Fcm`, read [Breaking changes](#breaking-changes-5) first:** its two classes are renamed.

### Upgrading from 1.2

```sh
dotnet add package RustPlusApi --version 1.3.0
dotnet add package RustPlusApi.Fcm --version 1.3.0
```

### Breaking changes

- **The FCM classes are renamed:**

  | 1.2.1 | 1.3.0 |
  |---|---|
  | `RustPlusFcmListener` | `RustPlusFcm` |
  | `RustPlusFcmListenerClient` | `RustPlusFcmSocket` |

- **`RustPlusLegacy` is `[Obsolete]`** and will be removed in a later version. Use `RustPlus`. It was removed in 2.0.

### Fixed

- **Pairing notifications are parsed correctly again** ([#39](https://github.com/HandyS11/RustPlusApi/issues/39)). The FCM payloads Rust+ sends are no longer encrypted, so the listener stops trying to decrypt them, and that is why BouncyCastle could be dropped.

### Changed

- JSON goes through System.Text.Json, and Newtonsoft.Json is no longer a dependency.
- The repository moved to `src/` and `samples/` with central package management ([#30](https://github.com/HandyS11/RustPlusApi/issues/30)). The per-method samples became one menu-driven `RustPlus.ConsoleApp`, alongside the FCM listener samples.
- More XML documentation on the public API.

### Notes

- Targets `net8.0`.
- Shipped dependencies: Google.Protobuf 3.31.1 and protobuf-net 3.2.52.
- Credentials still come from the rustplus.js CLI (`fcm-register`), which writes `rustplus.config.json`.

---

### What's Changed

#### Features

- Merge Refacto/improveCodeQualityAndExamples into develop ([#40](https://github.com/HandyS11/RustPlusApi/pull/40))

#### Fixes

- Fixed the pairing notifications and also implemented some code to convert the generated .json config file to be used by this package by [devedse](https://github.com/devedse) ([#39](https://github.com/HandyS11/RustPlusApi/pull/39))

#### Dependencies

- Bump Google.Protobuf from 3.27.0 to 3.27.2 ([#23](https://github.com/HandyS11/RustPlusApi/pull/23))
- Bump BouncyCastle.Cryptography from 2.4.0 to 2.5.1 ([#31](https://github.com/HandyS11/RustPlusApi/pull/31))
- Bump protobuf-net from 3.2.45 to 3.2.46 ([#32](https://github.com/HandyS11/RustPlusApi/pull/32))
- Bump Google.Protobuf from 3.28.3 to 3.29.3 ([#33](https://github.com/HandyS11/RustPlusApi/pull/33))
- Bump Google.Protobuf from 3.29.3 to 3.30.0 ([#34](https://github.com/HandyS11/RustPlusApi/pull/34))
- Bump Google.Protobuf from 3.30.0 to 3.30.1 ([#35](https://github.com/HandyS11/RustPlusApi/pull/35))
- Bump Google.Protobuf from 3.30.1 to 3.30.2 ([#36](https://github.com/HandyS11/RustPlusApi/pull/36))
- Bump protobuf-net from 3.2.46 to 3.2.52 ([#37](https://github.com/HandyS11/RustPlusApi/pull/37))
- Bump BouncyCastle.Cryptography and Google.Protobuf ([#38](https://github.com/HandyS11/RustPlusApi/pull/38))

#### Internal

- Merge Refacto/project architecture into develop ([#30](https://github.com/HandyS11/RustPlusApi/pull/30))

**Full Changelog**: [1.2.1...1.3.0](https://github.com/HandyS11/RustPlusApi/compare/1.2.1...1.3.0)

## [1.2.1] - 2024-06-30

RustPlusApi 1.2.1 adds **`SetPlayer`**, which switches the player a client acts as without reconnecting. It also includes a round of code-quality cleanup.

### Upgrading from 1.2.0

```sh
dotnet add package RustPlusApi --version 1.2.1
dotnet add package RustPlusApi.Fcm --version 1.2.1
```

No code changes are needed.

### New

- **`SetPlayer(ulong playerId, int playerToken)`** on `RustPlusSocket`, and so on `RustPlus` and `RustPlusLegacy`. Requests sent after the call use the new player's credentials. (2.0 removes it: a client's identity is fixed when you create it.)

### Changed

- A repository-wide `.editorconfig`, with the code cleaned up to match it, including the FCM decryption helper.

### Notes

- Targets `net8.0`.
- Shipped dependencies: Google.Protobuf 3.27.1 (was 3.27.0).

---

### What's Changed

#### Features

- Merge feature/addUserSwap into develop ([#22](https://github.com/HandyS11/RustPlusApi/pull/22))

#### Dependencies

- Bump Google.Protobuf from 3.27.0 to 3.27.1 ([#21](https://github.com/HandyS11/RustPlusApi/pull/21))

**Full Changelog**: [1.2.0...1.2.1](https://github.com/HandyS11/RustPlusApi/compare/1.2.0...1.2.1)

## [1.2.0] - 2024-06-04

RustPlusApi 1.2.0 publishes **`RustPlusApi.Fcm`**, a second package that listens for Rust+ push notifications over Firebase Cloud Messaging. It tells you when you pair a server or a device in game, and when a smart alarm goes off.

### Install

```sh
dotnet add package RustPlusApi.Fcm --version 1.2.0
dotnet add package RustPlusApi --version 1.2.0
```

### New

- **`RustPlusFcmListener`** connects to FCM with your credentials and raises:

  | Event | Raised when |
  |---|---|
  | `OnServerPairing` | you pair a server in game. The `Notification<ServerEvent>` carries the server's name, IP and port, plus your `PlayerId` and `PlayerToken`. |
  | `OnEntityParing` | you pair any smart device. Raised before the type-specific event below. |
  | `OnSmartSwitchParing`, `OnSmartAlarmParing`, `OnStorageMonitorParing` | you pair that kind of device. The payload carries its entity id. |
  | `OnAlarmTriggered` | a paired smart alarm goes off |
  | `OnParing` | any pairing notification arrives, raw |

  ```csharp
  var listener = new RustPlusFcmListener(credentials, persistentIds);
  listener.OnServerPairing += (_, e) => Console.WriteLine($"Paired {e.Data?.Name} at {e.Data?.Ip}:{e.Data?.Port}");
  await listener.ConnectAsync();
  ```

- **Every notification carries a `NotificationId`** (`Guid`), so you can tell notifications apart.
- **Credentials** come from the rustplus.js CLI: run `fcm-register` and log in with Steam, and it writes `rustplus.config.json`. The README walks through it.
- Samples: `RustPlusFcmListener` and `RustPlusFcmListenerClient`.

### Notes

- Targets `net8.0`.
- `RustPlusApi.Fcm` depends on protobuf-net, Newtonsoft.Json and BouncyCastle.Cryptography.
- The README was rewritten to cover both packages.

---

### What's Changed

#### Features

- Merge refacto/cleanFcm into develop ([#18](https://github.com/HandyS11/RustPlusApi/pull/18))
- Merge hotfix/addNotificationId into develop ([#19](https://github.com/HandyS11/RustPlusApi/pull/19))

#### Documentation

- Merge doc/improveDocAndSetupNugget into develop ([#20](https://github.com/HandyS11/RustPlusApi/pull/20))

**Full Changelog**: [1.1.0...1.2.0](https://github.com/HandyS11/RustPlusApi/compare/1.1.0...1.2.0)

## [1.1.0] - 2024-06-02

RustPlusApi 1.1.0 gives the client **typed results**. `RustPlus` methods now return a `Response<T>` holding a mapped model (`ServerInfo`, `TeamInfo`, `MapMarkers`, …) instead of handing a raw protobuf message to a callback. The protobuf-level API moves to `RustPlusLegacy`, and both are built on a new `RustPlusSocket` base that queues requests and matches each response to its request.

**This changes every method signature, so read [Upgrading from 1.0](#upgrading-from-10) first.**

### Upgrading from 1.0

```sh
dotnet add package RustPlusApi --version 1.1.0
```

```csharp
// 1.0.2: the result arrives in a callback
await rustPlus.GetInfoAsync(message => { Console.WriteLine(message.Response.Info.Name); return true; });

// 1.1.0: await the result
var response = await rustPlus.GetInfoAsync();
if (response.IsSuccess)
    Console.WriteLine(response.Data!.Name);
else
    Console.WriteLine(response.Error?.Message);
```

- Entity ids are `uint` (they were `int`).
- If you prefer raw protobuf messages, use `RustPlusLegacy`, whose methods end in `Legacy` and return `Task<AppMessage>`. Or call `SendRequestAsync(AppRequest)` directly.

### New

- **Three layers.** The client is split into:
  - `RustPlusSocket`, an abstract base with connection, the send queue, response matching, and the events `Connecting`, `Connected`, `SendingRequest`, `RequestSent`, `MessageReceived`, `NotificationReceived`, `ResponseReceived`, `Disconnecting`, `Disconnected` and `ErrorOccurred`;
  - `RustPlusLegacy`, with raw protobuf requests;
  - `RustPlus`, with typed results.
- **Typed `RustPlus` methods:** `GetInfoAsync`, `GetTimeAsync`, `GetMapAsync`, `GetMapMarkersAsync`, `GetTeamInfoAsync`, `GetTeamChatAsync`, `SendTeamMessageAsync`, `PromoteToLeaderAsync`, `GetSmartSwitchInfoAsync`, `SetSmartSwitchValue`, `ToggleSmartSwitchAsync`, `StrobeSmartSwitchAsync`, `GetAlarmInfoAsync`, `GetStorageMonitorInfoAsync`, `CheckSubscriptionAsync` and `SetSubscriptionAsync`.
- **Events:** `OnSmartSwitchTriggered`, `OnStorageMonitorTriggered` and `OnTeamChatReceived`. A smart alarm also raises `OnSmartSwitchTriggered`, because the server's broadcast doesn't tell the two apart.
- **More raw requests on `RustPlusLegacy`:** clan chat (`GetClanChatLegacyAsync`), clan message of the day (`SetClanMotdLegacyAsync`) and Nexus auth (`GetNexusAuthLegacyAsync`).
- **Requests can run concurrently.** The socket was rewritten around a send queue and a response queue ([#11](https://github.com/HandyS11/RustPlusApi/issues/11)).
- Examples for every legacy method, and a much longer README.

### Fixed

- The return types of the set methods ([#15](https://github.com/HandyS11/RustPlusApi/issues/15)), and the receive loop together with the examples ([#13](https://github.com/HandyS11/RustPlusApi/issues/13)).

### Notes

- Targets `net8.0`.
- Shipped dependency: Google.Protobuf 3.27.0 (was 3.26.1).
- The repository also contains a first working FCM listener. It isn't published yet and ships as `RustPlusApi.Fcm` in 1.2.0.

---

### What's Changed

#### Features

- Merge feature/implementMoreConvinientMethods int develop ([#10](https://github.com/HandyS11/RustPlusApi/pull/10))
- Merge feature/thread friendly into develop ([#11](https://github.com/HandyS11/RustPlusApi/pull/11))
- Merge feature/addLegacyRequests into develop ([#12](https://github.com/HandyS11/RustPlusApi/pull/12))
- Merge feature/addTypedMethods into develop ([#14](https://github.com/HandyS11/RustPlusApi/pull/14))

#### Fixes

- Merge hotfix/fixReceiveAsyncAndExamples into develop ([#13](https://github.com/HandyS11/RustPlusApi/pull/13))
- Merge hotfix/fixReturnTypeOnSetMethods into develop ([#15](https://github.com/HandyS11/RustPlusApi/pull/15))

#### Documentation

- Merge doc/improveReadme into develop ([#16](https://github.com/HandyS11/RustPlusApi/pull/16))

#### Dependencies

- Bump Google.Protobuf from 3.26.1 to 3.27.0 ([#9](https://github.com/HandyS11/RustPlusApi/pull/9))

**Full Changelog**: [1.0.2...1.1.0](https://github.com/HandyS11/RustPlusApi/compare/1.0.2...1.1.0)

## [1.0.2] - 2024-03-29

RustPlusApi 1.0.2 fixes two bugs found while testing 1.0.1, adds an example for each request, and renames the client class to `RustPlus`.

### Upgrading from 1.0.1

```sh
dotnet add package RustPlusApi --version 1.0.2
```

- **The client class is renamed** from `RustPlusApi` to `RustPlus`. Its constructor is unchanged.

### Fixed

- **`StrobeAsync` stopped.** In 1.0.1 it called itself with the opposite value forever, so it never returned. Now it switches the entity, waits, and switches it back. The default wait is now 1000 ms (it was 100 ms).
- **The receive loop reports errors through `ErrorOccurred`** instead of letting them escape.

### New

- `GetMapMarkersAsync`.
- Examples for each request: `GetEntityChanges`, `GetEntityInfo`, `GetInfo`, `GetMap`, `GetMapMarkers`, `GetTeamInfo`, `GetTime`, `SendTeamChat`, `SetEntityValue` and `StrobeEntity`.
- The `.proto` contract is updated, and the README is expanded.

### Notes

- Targets `net8.0`. Depends on Google.Protobuf.

---

### What's Changed

#### Fixes

- Add examples & fix 2 bugs detected on testing ([#4](https://github.com/HandyS11/RustPlusApi/pull/4))

#### Documentation

- Improve readme ([#7](https://github.com/HandyS11/RustPlusApi/pull/7))

**Full Changelog**: [1.0.1...1.0.2](https://github.com/HandyS11/RustPlusApi/compare/1.0.1...1.0.2)

## [1.0.1] - 2024-03-20

The first release of **RustPlusApi**, a C# client for the Rust+ companion API. It connects to a Rust server's app port over WebSocket and sends the same requests as the official Rust+ app.

### Install

```sh
dotnet add package RustPlusApi --version 1.0.1
```

```csharp
var rustPlus = new RustPlusApi(server, port, playerId, playerToken);
await rustPlus.ConnectAsync();

await rustPlus.GetInfoAsync(message =>
{
    Console.WriteLine(message.Response.Info.Name);
    return true;
});
```

`port` is the server's Rust+ app port, not the game port. `playerId` is your Steam id, and `playerToken` comes from pairing with the server. Pass `useFacepunchProxy: true` to connect through Facepunch's relay instead of directly.

### Features

- **Requests:** `GetInfoAsync`, `GetTimeAsync`, `GetMapAsync`, `GetTeamInfoAsync`, `GetEntityInfoAsync`, `SetEntityValueAsync`, `StrobeAsync` and `SendTeamMessageAsync`. Each one hands the server's reply to an optional callback.
- **Events:** `Connecting`, `Connected`, `MessageReceived`, `RequestSent`, `Disconnected` and `ErrorOccurred`.
- Protobuf contracts generated from the Rust+ `.proto`.

### Notes

- Targets `net8.0`. Depends on Google.Protobuf.
- Known issue: `StrobeAsync` never stops. 1.0.2 fixes it.

**Full Changelog**: [commits up to 1.0.1](https://github.com/HandyS11/RustPlusApi/commits/1.0.1)

[2.0.0-beta.13]: https://github.com/HandyS11/RustPlusApi/compare/v2.0.0-beta.12...develop
[2.0.0-beta.12]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.12
[2.0.0-beta.11]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.11
[2.0.0-beta.10]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.10
[2.0.0-beta.9]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.9
[2.0.0-beta.8]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.8
[2.0.0-beta.7]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.7
[2.0.0-beta.6]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.6
[2.0.0-beta.5]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.5
[2.0.0-beta.4]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.4
[2.0.0-beta.3]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.3
[2.0.0-beta.2]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.2
[2.0.0-beta.1]: https://github.com/HandyS11/RustPlusApi/releases/tag/v2.0.0-beta.1
[1.4.0]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.4.0
[1.3.0]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.3.0
[1.2.1]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.2.1
[1.2.0]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.2.0
[1.1.0]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.1.0
[1.0.2]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.0.2
[1.0.1]: https://github.com/HandyS11/RustPlusApi/releases/tag/1.0.1
