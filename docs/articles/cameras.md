# Cameras

Rust's CCTV cameras, drones and auto-turrets stream depth/entity data over the companion API.
RustPlusApi splits this into two layers:

- **Protocol layer** (in `RustPlusApi`) — subscribe, send input, and receive typed `CameraFrame`s.
- **Session & rendering layer** (in `RustPlusApi.Camera`) — manage a camera session
  (`CameraController`: keep-alive, turret/PTZ helpers) and turn frames into images. Optional,
  so the core stays image-free.

> [!NOTE]
> Targets the camera protocol of Rust server build 27096015 (December 2026) and later. Older
> servers send a different ray encoding, which this version no longer renders. The decoder is
> pinned by round trips through a port of the server's own encoder. Golden tests replay frames
> captured on 2026-12-04 from every device type on a live build 27133316 server, and re-encoding
> each of those frames with the encoder port gives back the server's bytes exactly.

## Data flow

```mermaid
flowchart LR
    A[SubscribeToCameraAsync id] --> B[CameraInfo<br/>width / height / flags]
    S[(Server)] -- broadcasts --> C[OnCameraRaysReceived<br/>CameraFrame]
    S -- "broadcasts (view version 2)" --> V[OnCameraViewReceived<br/>CameraView]
    C --> D[CameraRenderer.AddRays]
    D --> E["Render() → PNG bytes"]
    V --> SC["CameraScene.Apply<br/>entities in view"]
    C -. players .-> P["CameraProjection<br/>markers on the image"]
    SC -. entities .-> P
    F[SendCameraInputAsync<br/>buttons + mouse deltas] --> S
```

## Identifiers

Camera identifiers are the in-game string codes configured on the camera entity via a computer
station (for example `CAM01`, `DOOR1`, `TURRET_N`). The exact string is case-sensitive and must
match what is set on the in-game computer station.

- **CCTV cameras** use the code typed into the computer station.
- **Auto-turrets** and **drones** exposed through the Rust+ API also accept string identifiers,
  but those are assigned per entity rather than user-configured; the source does not encode further
  naming conventions for them.

## Protocol layer

```csharp
var info = await rustPlus.SubscribeToCameraAsync("CAM01");   // Response<CameraInfo?>
if (!info.IsSuccess) return;

rustPlus.OnCameraRaysReceived += (_, frame) =>
{
    // frame.VerticalFov, frame.SampleOffset, frame.RayData (compressed depth+material), frame.Entities
};

await rustPlus.SendCameraInputAsync(CameraButtons.Forward | CameraButtons.FirePrimary,
                                    mouseDeltaX: 0.1f, mouseDeltaY: 0f);

await rustPlus.UnsubscribeFromCameraAsync();
```

`SubscribeToCameraAsync(cameraId)` asks for camera view version 1 (`CameraViewVersion.Rays`),
the lowest a current server accepts. Since build 27096015 the server also streams the trees
around the camera, cell by cell (`AppTreeCells`). Since build 27502668 the server remembers which
cells it has sent to each connection, so a subscribe no longer lists them. Trees are not exposed by
the API yet. Version 2 adds the entities in view; see
[The entity view](#the-entity-view-view-version-2-rust-premium).

A camera subscribe can fail with the following codes, listed in the order the server checks
them. Rows marked *live* were reproduced against a build 27133316 server; the rest come from
the decompiled server:

| Code | Raw identifier | Meaning |
| --- | --- | --- |
| `NotEnabled` | `not_enabled` | Cameras are disabled on this server. |
| `UpdateApp` | `update_app` | The server no longer accepts the camera view version the client asked for (*live*: version 0). |
| `ServerError` | `server_error` | The server's camera renderer is not running. |
| `InvalidId` | `invalid_id` | The camera identifier is empty (*live*). |
| `NoPlayer` | `no_player` | The server cannot find the paired player's character, awake or asleep. |
| `PlayerOnline` | `player_online` | The paired player is connected to the server; cameras are only viewable while they are offline. |
| `NotFound` | `not_found` | No device has this identifier (*live*), for example because it was destroyed; or the paired player may not control it, or is out of its range. |
| `AccessDenied` | `access_denied` | The identifier belongs to a monument's fixed CCTV camera, which the companion app may not view. |

### `CameraInfo` properties

`SubscribeToCameraAsync` returns `CameraInfo` describing the camera:

| Property | Type | Description |
| --- | --- | --- |
| `Width` | `int` | Render width in pixels. |
| `Height` | `int` | Render height in pixels. |
| `NearPlane` | `float` | Near clip-plane distance. |
| `FarPlane` | `float` | Far clip-plane distance (maximum ray-cast range). |
| `ControlFlags` | `CameraControlFlags` | Bitmask of inputs the camera accepts. |
| `Version` | `uint?` | Camera view version the server granted: `1` for ray data and trees, `2` for those plus the entities in view (Rust premium subscribers only). `null` if the server is too old to report it. |

### `CameraControlFlags` values

| Member | Value | Meaning |
| --- | --- | --- |
| `None` | `0` | No controls available. |
| `Movement` | `1` | WASD movement is supported. |
| `Mouse` | `2` | Mouse look is supported. |
| `SprintAndDuck` | `4` | Sprint and duck inputs are supported (drones: vertical movement). |
| `Fire` | `8` | Fire inputs are supported. |
| `Reload` | `16` | Reload input is supported. |
| `Crosshair` | `32` | The camera renders a crosshair overlay. |

### `CameraButtons` enum

`CameraButtons` is a `[Flags]` enum used with `SendCameraInputAsync`:

| Member | Value | Meaning |
| --- | --- | --- |
| `None` | `0` | No button pressed. |
| `Forward` | `2` | Move forward. |
| `Backward` | `4` | Move backward. |
| `Left` | `8` | Strafe left. |
| `Right` | `16` | Strafe right. |
| `Jump` | `32` | Jump. |
| `Duck` | `64` | Crouch / duck. |
| `Sprint` | `128` | Sprint. |
| `Use` | `256` | Use / interact. |
| `FirePrimary` | `1024` | Fire primary weapon. |
| `FireSecondary` | `2048` | Fire secondary (ADS / alt-fire). |
| `Reload` | `8192` | Reload. |
| `FireThird` | `134217728` | Fire tertiary (underbarrel / melee). |

### `CameraFrame` fields

Each `CameraFrame` (delivered via `OnCameraRaysReceived`) contains:

- `VerticalFov` — vertical field-of-view in degrees.
- `SampleOffset` — where this frame's rays start in the camera's sampling cycle (see
  [How frames fill the image](#how-frames-fill-the-image)).
- `RayData` — the frame's rays (distance, surface alignment and material each). The first byte
  selects the encoding: `0` for adaptive range coding, `1` for 3 stored bytes per ray.
- `Distance` — how far the player controlling the device is from it, as a fraction (0–1) of the
  device's control range; `0` when no one controls it (a static CCTV camera) or the server cannot
  find that player.
- `Entities` — the players near the camera (within 30 m by default) that its rays have hit, as
  `CameraEntity` objects: id, position in the camera's frame (metres; x right, y up, z forward),
  rotation relative to the camera (radians), bounds size, and the name within 10 m. Trees are not
  listed: they arrive cell by cell since build 27096015.
- `TimeOfDay` — the server sky's day–night blend when the frame was rendered: `0` at night, `1` in
  full daylight. It is not the in-game hour (`null` if not reported).
- `CameraPosition` / `CameraRotation` — world-space position, and rotation as Euler angles in radians
  (`null` if not reported).
- `SampleRotation` — world-space rotation the frame's rays were sampled with, as Euler angles in
  radians (`null` if not reported).
- `SampleCount` — number of rays encoded in `RayData` (`null` if not reported).
- `SampleJitter` / `JitterSeed` — how far (in pixels per axis) the server moved each ray within its
  pixel, and the seed of those offsets; `SampleJitter` is `0` when the server has jitter disabled
  (`null` if not reported).

## The entity view (view version 2, Rust premium)

Version 2 streams, next to the ray frames, what the camera sees as entities: one `CameraView` per
render (about 20 a second) through `OnCameraViewReceived`. Each entity carries its prefab id, world
position and rotation, and the state that changes how it looks. That covers building grades and
skins, open/on flags, a turret's aim, crop growth, and for players their pose, clothing, body
parts and what they hold. This is what lets a client draw a scene with real models instead of
coloured rays. Since build 27502668 it also covers wallpaper, what a player is mounted on, and how an
entity's moving parts are posed (`Pivots`, `Values`, `LastEvent`).

Ask for it with `CameraSubscribeOptions`:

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

> [!IMPORTANT]
> Version 2 is for **Rust premium** subscribers. The server checks the paired Steam account's
> Premium Pass with Facepunch (`api.facepunch.com/api/public/premiumpass/verify`, cached for five
> minutes) and, for any other account, **silently grants version 1**: the subscribe succeeds and
> rays keep streaming, even with `SkipRays`. Always read `CameraInfo.Version`.
>
> This is not the "verified" account status that premium servers require (`server.verified`), and
> no server setting grants version 2. A server can only withhold it: when its
> `camerarenderer.version` is set below 2 (2 is the default), or when it cannot reach Facepunch to
> check.
>
> Seen live on a build 27133316 server. On 2026-12-04, an account without the Premium Pass asked for
> version 2, with and without `SkipRays`, and was granted version 1 with rays only. On 2026-12-05,
> the same account with the Premium Pass was granted version 2 on all six device types (CCTV, PTZ,
> both turrets, both drones). It received a view with every render, about 17 a second, and with
> `SkipRays` no rays at all.

How the views combine:

- Most views are **deltas**. `Entities` lists only the entities that appeared or changed, and
  `RemovedEntityIds` the ones that left.
- A view with `IsFullSnapshot` lists **every** entity in view. The server sends one when the
  client starts viewing and then every 10 seconds, so a client that missed deltas catches up.
  Replace your whole set with it.
- An entity stays in view for about 2 seconds after the camera's rays last hit it. Players count
  only within 30 m, and trees never do: they still arrive cell by cell.
- Entity ids are obscured with a key the server picks each time the camera starts rendering. They
  are stable while you watch, but do not match them against other requests.

`CameraView.Time` and `CameraFrame.Time` say when each was captured, in seconds on the same server
clock, so you can line views up with frames or interpolate between them. Both are `null` on servers
before build 27502668.

Units differ from the ray frames: `CameraView.CameraRotation` is in radians, but each entity's
`Rotation` is in **degrees**. An entity's `Scale`, `FruitScale` and `Health` default to `1`. The
server leaves fields out when they hold their default, and the mapper restores it. `Name` is
`null` for anything but a player within 10 m of the camera: the server sends an empty name for
every other entity.

> [!NOTE]
> Prefab ids identify models in the game's own assets, which this library does not ship. Without
> them you can still list, count, track and place what the camera sees.

`CameraScene` (in `RustPlusApi.Camera`) does the combining for you: feed it every view in arrival
order with `Apply`. `Entities` returns a copy of the set, `TryGetEntity` looks one up by id, and
`HasSnapshot` turns true at the first full snapshot; until then the scene holds only what deltas
have shown. `LatestView` keeps the last view's camera pose and field of view, which
[`CameraProjection`](#marking-what-the-camera-sees) needs to place the entities on the image. The
scene is thread-safe, so it can be read while views keep arriving. `CameraController` keeps one for
you.

## CameraController

`SubscribeToCameraAsync` alone is not enough for long sessions: the server stops streaming
rays for subscriptions that are not renewed. `CameraController` (in the `RustPlusApi.Camera`
package) wraps the full session — it re-subscribes every 10 seconds (configurable), forwards
frames, and exposes the press-and-release gestures PTZ cameras and auto-turrets expect:

```csharp
var response = await CameraController.SubscribeAsync(rustPlus, "TURRET01");
if (!response.IsSuccess) return;

await using var turret = response.Data!;
turret.OnFrameReceived += (_, frame) => renderer.AddRays(frame);

if (turret.IsAutoTurret)        // ControlFlags has Reload (turret-only input)
{
    await turret.ShootAsync();  // FirePrimary press + release
    await turret.ReloadAsync(); // Reload press + release
}
else
{
    // PTZ cameras only. Cycles the zoom levels and wraps.
    await turret.ZoomAsync();
}

await turret.LookAsync(10f, 0f);                  // mouse look (Mouse flag)
await turret.MoveAsync(CameraButtons.Forward);    // drone nudge (Movement flag)
```

The action helpers are **capability-gated**: an action the device does not advertise is refused
client-side with `RustPlusErrorCode.NotSupported` and **nothing is sent**. This matters because
the live server acknowledges unsupported inputs with success while silently ignoring them — and
because zoom shares the `FirePrimary` button with turret fire, an ungated zoom sent to a turret
would actually shoot it. `ZoomAsync` requires `IsPtzCamera`; `ShootAsync`/`ReloadAsync` require
`IsAutoTurret`; `LookAsync` requires the `Mouse` flag; `MoveAsync` requires `Movement` (WASD)
and/or `SprintAndDuck` (jump/duck/sprint). The raw `SendInputAsync`/`PressAsync` remain ungated
escape hatches.

> [!IMPORTANT]
> An accepted input is not necessarily an **actuated** one — the server acks everything with
> success. Live-tested (2026-06, player disconnected):
>
> - **PTZ look and zoom act** — the frame's `CameraRotation` pans and `VerticalFov` cycles
>   through the four zoom levels (65 → 43.33 → 26 → 16.25, wrapping).
> - **Drones fly, but only under a continuous input stream** — `MoveAsync` streams frames for
>   its hold duration for exactly this reason; a single press-and-release is acked and ignored.
>   Vertical controls are `Sprint` (ascend) and `Duck` (descend) — that is what the
>   `SprintAndDuck` control flag refers to; `Jump` did nothing on a live drone. A parked drone
>   responds to `Sprint` (take-off) only: planar movement and mouse look are ignored until it
>   is airborne. Looking mid-flight changes the heading `Forward`/`Backward` move along — land
>   before looking around if you need to return to the starting spot.
> - **Drones take damage** — hitting the ground or structures and incoming fire all cost the
>   drone HP, and a destroyed drone fails subsequent subscribes with
>   `RustPlusErrorCode.NotFound` (the entity is gone). Fly gently and land with short `Duck`
>   bursts. A player can attach a package for the drone to carry; a `FirePrimary` click drops
>   it — use the raw `PressAsync(CameraButtons.FirePrimary)` for that (the gated
>   `ShootAsync`/`ZoomAsync` deliberately refuse on drones).
> - **Turret inputs proved nothing on the test server** (the turret was deactivated there) —
>   shoot/reload/look acks are transport-proof only; verify in game.
>
> When you need proof an input acted, watch the frame's
> `CameraPosition`/`CameraRotation`/`VerticalFov` — never the ack.

One device-kind check exists per camera type, derived from live-observed control flags:

| Check | Rule | Live-observed flags |
| --- | --- | --- |
| `IsAutoTurret` | has `Reload` (turret-only input — a drone may render a crosshair, so `Crosshair` is not a reliable marker) | `Mouse, Fire, Reload, Crosshair` |
| `IsDrone` | has `SprintAndDuck` (the drone's vertical movement controls) | `Movement, Mouse, SprintAndDuck` (June 2026); `Movement, Mouse, SprintAndDuck, Fire` (build 27133316) |
| `IsPtzCamera` | has `Mouse` but is neither turret nor drone (`Fire` drives the zoom) | `Mouse, Fire` |
| `IsStaticCamera` | `ControlFlags` is `None` | `None` |

The four checks are mutually exclusive for every flag combination observed in game.

A failed renewal raises `OnKeepAliveFailed` with the server's `ErrorMessage` (for example
`NotFound` after the camera was destroyed in game; a disconnected client reports `Unknown`
with the exception message). The controller keeps retrying, so a later reconnect recovers on
its own — but frames going quiet after this event means the subscription is dead:

```csharp
turret.OnKeepAliveFailed += (_, error) =>
    Console.WriteLine($"Keep-alive failed: {error.Code} {error.Message}");
```

Disposing the controller stops the keep-alive and unsubscribes. Create at most one live
controller per client — the server tracks a single camera subscription per connection.

### The entity view in a session

Pass [`CameraSubscribeOptions`](#the-entity-view-view-version-2-rust-premium) to
`CameraController.SubscribeAsync`, and every renewal sends them again. `HasEntityView` tells
whether the server granted view version 2. It is read from `Info`, so it follows each renewal.
`Scene` holds the entities in view, and each view is applied to it before `OnViewReceived` is
raised:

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

Asking is harmless without Rust premium: the server grants version 1, `HasEntityView` stays
`false`, and the rays stream as usual.

> [!NOTE]
> Cameras are accessed while the paired player is **disconnected** from the server. If the
> camera entity itself has been destroyed in game, subscribing fails with
> `RustPlusErrorCode.NotFound` (`not_found`). Servers before build 27096015 were seen answering
> `RustPlusErrorCode.NoPlayer` (`no_player`) instead; current ones keep it for a paired player
> the server cannot find.

## Rendering layer (RustPlusApi.Camera)

`CameraRenderer` decodes the ray stream and produces a PNG. Create one per camera, sized from the
subscription, feed frames, and render:

```csharp
using RustPlusApi.Camera;

var info = (await rustPlus.SubscribeToCameraAsync("CAM01")).Data!;
var renderer = new CameraRenderer(info.Width, info.Height);

rustPlus.OnCameraRaysReceived += (_, frame) =>
{
    renderer.AddRays(frame);
    byte[] png = renderer.Render();   // save or display
};
```

### How frames fill the image

The server cuts the image into 4×5-pixel tiles and casts rays in a fixed cycle of 20 phases: each
phase visits one position inside every tile. A frame carries the next `SampleCount` rays of that
cycle, starting at `SampleOffset` and wrapping at its end. Early frames therefore paint a coarse grid
across the whole image, and later ones fill it in. `AddRays` keeps the latest ray for each pixel;
pixels no frame has reached yet render transparent.

`AddRays` throws `InvalidDataException` for a frame whose ray data it cannot decode, before
painting anything, so the image keeps its previous state. Catch it in your frame handler: an
exception that escapes a client event handler is reported on `ErrorOccurred`, and the receive
loop pauses briefly before reading the next message.

```csharp
rustPlus.OnCameraRaysReceived += (_, frame) =>
{
    try
    {
        renderer.AddRays(frame);
    }
    catch (InvalidDataException ex)
    {
        Console.WriteLine($"Skipped a frame: {ex.Message}");
    }
};
```

### Marking what the camera sees

`CameraProjection` places points on the image, so you can draw over a render: a box around each
player a ray frame lists, or a marker on each entity of a `CameraScene`. It inverts how the server
aims each pixel's ray, so a projected point lands on the pixel whose ray hit it.

```csharp
// A ray frame's players are relative to the camera already: x right, y up, z forward, in metres.
foreach (var player in frame.Entities)
{
    if (CameraProjection.TryProject(player.Position, frame.VerticalFov, info.Width, info.Height,
            out var x, out var y))
    {
        // (x, y) is where the player stands, in pixels from the image's top-left corner.
    }
}

// A view's entities are in world space: project them with the view's camera pose.
var view = camera.Scene.LatestView;
foreach (var entity in camera.Scene.Entities)
{
    if (view is not null &&
        CameraProjection.TryProjectWorld(entity.Position, view, info.Width, info.Height, out var x, out var y))
    {
        // (x, y) is where the entity sits on the image.
    }
}
```

`TryProject` returns `false` for a point level with or behind the camera. A point in front of it
can still fall outside the image, so clip what you draw. `WorldToCamera` and `CameraToWorld`
convert between the two frames with a camera's position and rotation. A camera rotation is Euler
angles in radians, applied the way the game engine applies them: around z, then x, then y.

The projection is checked against live captures. A PTZ camera saw the paired player's sleeping
character from two headings 40° apart. Turned back into world space with each frame's own pose,
every frame of both captures puts the player on the same point to within 5 cm. A box projected
from the player's position and `Size` covers every pixel the player's rays hit.

![PTZ01's render with the sleeping player boxed in yellow](../images/cameras/ptz01-marked.png)

The sample's capture mode made the image above on a live server, from `PTZ01` facing the sleeping
character. The box is drawn from the frame's `Entities` with `CameraProjection`. It runs off the
top edge because the head is above the frame.

![CAM01's render with each entity of the entity view marked by a cyan cross](../images/cameras/cam01-entities-marked.png)

The image above comes from the same capture mode with the entity view granted (Rust premium),
on 2026-12-05. It shows `CAM01` with a cross on each of the 95 entities in its `CameraScene`,
placed with `TryProjectWorld`. An entity's position is its model's origin, usually at its base,
so the crosses sit at the foot of each structure, pole and deployable the rays reach. Replayed
from a recording of the same camera, the scene's deltas give exactly the server's next full
snapshot.

### What each device looks like

Each image below is the render of the first 40 frames (two sampling cycles, about 2 seconds)
from a device on a live build 27133316 server, captured on 2026-12-04. They are the approved
images the golden tests compare against. The colours come from the material palette, and each
surface is darkened by how far it faces away from the camera's forward axis. Level ground seen
by a level camera therefore renders nearly black; that is the server's data, not a decoding
error.

| Device | Control flags | Render |
| --- | --- | --- |
| Static CCTV (`CAM01`) | `None` | ![CAM01](../images/cameras/cam01.png) |
| PTZ camera (`PTZ01`) | `Mouse, Fire` | ![PTZ01](../images/cameras/ptz01.png) |
| Auto-turret (`TURRET01`) | `Mouse, Fire, Reload, Crosshair` | ![TURRET01](../images/cameras/turret01.png) |
| Auto-turret (`TURRET02`) | `Mouse, Fire, Reload, Crosshair` | ![TURRET02](../images/cameras/turret02.png) |
| Drone (`DRONE01`) | `Movement, Mouse, SprintAndDuck, Fire` | ![DRONE01](../images/cameras/drone01.png) |
| Drone (`DRONE02`) | `Movement, Mouse, SprintAndDuck, Fire` | ![DRONE02](../images/cameras/drone02.png) |
