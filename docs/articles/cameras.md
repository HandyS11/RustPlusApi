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
> pinned by round trips through a port of the server's own encoder. Golden tests against frames
> captured from a live server will return once a current server has been recorded.

## Data flow

```mermaid
flowchart LR
    A[SubscribeToCameraAsync id] --> B[CameraInfo<br/>width / height / flags]
    S[(Server)] -- broadcasts --> C[OnCameraRaysReceived<br/>CameraFrame]
    C --> D[CameraRenderer.AddRays]
    D --> E["Render() → PNG bytes"]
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

The client subscribes with camera view version 1, the lowest a current server accepts. Since
build 27096015 the server also streams the trees around the camera, cell by cell (`AppTreeCells`).
The client tracks which cells it has received and lists them when it re-subscribes, so the server
only sends what changed. Trees are not exposed by the API yet. Version 2 (the entities in view,
`AppCameraView`) is limited to Rust+ premium subscribers and is not requested.

Besides `NoPlayer` (see the note under [CameraController](#cameracontroller)), a camera subscribe
can fail with:

| Code | Raw identifier | Meaning |
| --- | --- | --- |
| `NotEnabled` | `not_enabled` | Cameras are disabled on this server. |
| `UpdateApp` | `update_app` | The server no longer accepts the camera view version the client asked for. |
| `InvalidId` | `invalid_id` | The camera identifier is empty. |
| `PlayerOnline` | `player_online` | The paired player is connected to the server; cameras are only viewable while they are offline. |
| `NotFound` | `not_found` | No device has this identifier, the paired player may not control it, or the player is out of its range. |

### `CameraInfo` properties

`SubscribeToCameraAsync` returns `CameraInfo` describing the camera:

| Property | Type | Description |
| --- | --- | --- |
| `Width` | `int` | Render width in pixels. |
| `Height` | `int` | Render height in pixels. |
| `NearPlane` | `float` | Near clip-plane distance. |
| `FarPlane` | `float` | Far clip-plane distance (maximum ray-cast range). |
| `ControlFlags` | `CameraControlFlags` | Bitmask of inputs the camera accepts. |
| `Version` | `uint?` | Camera view version the server granted: `1` for ray data and trees, `2` for those plus the entities in view (Rust+ premium subscribers only). `null` if the server is too old to report it. |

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
- `Distance` — how far the viewing player is from the camera, as a fraction (0–1) of the device's
  control range; `0` when the server cannot place the viewer.
- `Entities` — list of `CameraEntity` objects visible in the frame (id, type, position/rotation/size, name).
- `TimeOfDay` — in-game time of day when captured (`null` if not reported).
- `CameraPosition` / `CameraRotation` — world-space position and rotation (`null` if not reported).
- `SampleRotation` — world-space rotation the frame's rays were sampled with (`null` if not reported).
- `SampleCount` — number of rays encoded in `RayData` (`null` if not reported).
- `SampleJitter` / `JitterSeed` — how far (in pixels per axis) the server moved each ray within its
  pixel, and the seed of those offsets; `SampleJitter` is `0` when the server has jitter disabled
  (`null` if not reported).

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
>   `RustPlusErrorCode.NoPlayer` (the entity is gone). Fly gently and land with short `Duck`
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
| `IsDrone` | has `SprintAndDuck` (the drone's vertical movement controls) | `Movement, Mouse, SprintAndDuck` |
| `IsPtzCamera` | has `Mouse` but is neither turret nor drone (`Fire` drives the zoom) | `Mouse, Fire` |
| `IsStaticCamera` | `ControlFlags` is `None` | `None` |

The four checks are mutually exclusive for every flag combination observed in game.

A failed renewal raises `OnKeepAliveFailed` with the server's `ErrorMessage` (for example
`NoPlayer` after the camera was destroyed in game; a disconnected client reports `Unknown`
with the exception message). The controller keeps retrying, so a later reconnect recovers on
its own — but frames going quiet after this event means the subscription is dead:

```csharp
turret.OnKeepAliveFailed += (_, error) =>
    Console.WriteLine($"Keep-alive failed: {error.Code} {error.Message}");
```

Disposing the controller stops the keep-alive and unsubscribes. Create at most one live
controller per client — the server tracks a single camera subscription per connection.

> [!NOTE]
> Cameras are accessed while the paired player is **disconnected** from the server. If the
> camera entity itself has been destroyed in game, subscribing fails with
> `RustPlusErrorCode.NoPlayer` (`no_player`) — despite the name, the error is about the
> missing camera entity, not the player.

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
