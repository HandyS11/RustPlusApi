# RustPlusApi.Camera

Renders Rust+ camera frames (`AppCameraRays`) into images. A **separate package** so the core
[`RustPlusApi`](https://www.nuget.org/packages/RustPlusApi) stays image-free — take this dependency
only if you need rendered frames. Depends on
[SixLabors.ImageSharp](https://github.com/SixLabors/ImageSharp) (the 2.1.x line, which supports
`netstandard2.0`).

**Part of [RustPlusApi](https://github.com/HandyS11/RustPlusApi)** · [Documentation](https://handys11.github.io/RustPlusApi/) · [Samples](https://github.com/HandyS11/RustPlusApi/tree/develop/samples)

Targets **.NET Standard 2.0** and **.NET 10**.

## Install

```bash
dotnet add package RustPlusApi.Camera
```

## Usage

`CameraController` manages the session (the server stops streaming rays for subscriptions
that are not renewed; the controller re-subscribes every 10 s) and exposes turret/PTZ
helpers; `CameraRenderer` turns the frames into PNGs:

```csharp
using RustPlusApi.Camera;

var response = await CameraController.SubscribeAsync(rustPlus, "CAM01");
if (!response.IsSuccess) return;

await using var camera = response.Data!;
var renderer = new CameraRenderer(camera.Info.Width, camera.Info.Height);

camera.OnFrameReceived += (_, frame) =>
{
    renderer.AddRays(frame);
    byte[] png = renderer.Render();   // save / display
};

// One check per device kind: IsAutoTurret / IsDrone / IsPtzCamera / IsStaticCamera.
// Turrets: await camera.ShootAsync(); await camera.ReloadAsync();
// PTZ cameras: await camera.ZoomAsync();
// Mouse look / drone movement: await camera.LookAsync(10f, 0f); await camera.MoveAsync(CameraButtons.Forward);
// All action helpers are capability-gated: an unsupported action is refused client-side
// (RustPlusErrorCode.NotSupported) without sending — the server acks unsupported inputs
// with success while ignoring them, and zoom shares FirePrimary with turret fire.

// AddRays throws InvalidDataException for a frame it cannot decode (the image is left as it was);
// catch it in the handler so the exception does not reach the client's receive loop.

// Raised when a renewal fails (e.g. NotFound after the camera was destroyed in game):
camera.OnKeepAliveFailed += (_, error) => Console.WriteLine($"{error.Code} {error.Message}");
```

Frames accumulate — each `AddRays` fills in more samples, so the image sharpens over time.

### Entities in view

Rust+ premium accounts can ask for view version 2, which streams the entities the camera sees;
other accounts are granted version 1, so asking is harmless. `CameraProjection` places players and
entities on the render, to mark them:

```csharp
var response = await CameraController.SubscribeAsync(rustPlus, "PTZ01",
    new CameraSubscribeOptions { ViewVersion = CameraViewVersion.Entities });
await using var camera = response.Data!;

// Every view version: the players a frame lists, relative to the camera.
camera.OnFrameReceived += (_, frame) =>
{
    foreach (var player in frame.Entities)
    {
        if (CameraProjection.TryProject(player.Position, frame.VerticalFov,
                camera.Info.Width, camera.Info.Height, out var x, out var y))
        {
            // (x, y): the player's pixel, from the top-left corner.
        }
    }
};

// View version 2: camera.Scene keeps the entities in view, in world space.
if (camera.HasEntityView)
{
    camera.OnViewReceived += (_, view) =>
    {
        foreach (var entity in camera.Scene.Entities)
        {
            CameraProjection.TryProjectWorld(entity.Position, view,
                camera.Info.Width, camera.Info.Height, out var x, out var y);
        }
    };
}
```

> Targets the camera protocol of Rust server build 27096015 and later; older servers send an
> encoding this version no longer renders. The decoder is pinned by round trips through a port
> of the server's own encoder. Record live frames with the sample's headless capture mode
> (`RustPlus.Camera.ConsoleApp … capture <cameraId> <seconds> [outDir]`).

## Documentation

- [Cameras guide](https://handys11.github.io/RustPlusApi/articles/cameras.html)
- [Troubleshooting](https://handys11.github.io/RustPlusApi/articles/troubleshooting.html)
- [API reference](https://handys11.github.io/RustPlusApi/) ·
  [source & samples](https://github.com/HandyS11/RustPlusApi)
