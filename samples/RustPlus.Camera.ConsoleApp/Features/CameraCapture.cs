using System.Text.Json;
using RustPlus.Camera.ConsoleApp.Utils;
using RustPlusApi.Camera;
using RustPlusApi.Data;
using RustPlusApi.Data.Cameras;
using RustPlusApi.Data.Events;
using RustPlusApi.Interfaces;

namespace RustPlus.Camera.ConsoleApp.Features;

/// <summary>
/// Headless capture for golden-fixture generation: opens a <see cref="CameraController"/>
/// (which renews the subscription every 5 s to keep the stream alive), records every received
/// frame for a fixed duration, then writes a JSON fixture of the raw frames, with the camera pose and
/// the players each lists, plus the rendered PNG. It asks for the entity view: when the server grants
/// it (Rust premium) the views are recorded too, and a second PNG marks what was in view.
/// </summary>
/// <remarks>Player names in the output are replaced with <c>"Player"</c>, so a capture can be
/// committed as a fixture without naming anyone.</remarks>
/// <param name="rustPlus">The connected Rust+ client to capture from.</param>
internal sealed class CameraCapture(IRustPlus rustPlus)
{
    private const string RedactedName = "Player";

    private static readonly TimeSpan ResubscribeInterval = TimeSpan.FromSeconds(5);

    private static readonly CameraSubscribeOptions Options = new()
    {
        ViewVersion = CameraViewVersion.Entities
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>Subscribes to <paramref name="cameraId"/>, captures frames for <paramref name="duration"/>, and writes the fixture to <paramref name="outputDirectory"/>.</summary>
    /// <param name="cameraId">The identifier of the camera to subscribe to.</param>
    /// <param name="duration">How long to record before unsubscribing and writing output.</param>
    /// <param name="outputDirectory">Directory where the JSON fixture and PNG are written.</param>
    /// <returns>0 on success, 1 when the subscription fails, 2 when no frames arrived.</returns>
    public async Task<int> RunAsync(string cameraId, TimeSpan duration, string outputDirectory)
    {
        var response = await CameraController.SubscribeAsync(rustPlus, cameraId, Options, ResubscribeInterval);
        if (!response.IsSuccess)
        {
            Console.WriteLine(
                $"SubscribeToCamera('{cameraId}') failed: {response.Error?.Code} {response.Error?.Message}");
            return 1;
        }

        await using var controller = response.Data!;
        var info = controller.Info;
        var renderer = new CameraRenderer(info.Width, info.Height);
        var fixture = new CaptureFixture(cameraId, info.Width, info.Height, info.Version, []);
        var views = new List<CameraView>();
        CameraFrame? latestFrame = null;
        Console.WriteLine(controller.HasEntityView
            ? $"Granted view version {info.Version}: recording the entity view too."
            : $"Granted view version {info.Version ?? 1}: rays only (the entity view needs Rust premium).");

        void OnRays(object? _, CameraRaysEventArg frame)
        {
            lock (fixture.Frames)
            {
                // Record first: a frame the renderer cannot decode is exactly the one worth keeping.
                var players = frame.Entities.Select(Redact).ToList();
                fixture.Frames.Add(new CapturedFrame(
                    frame.SampleOffset, frame.SampleCount, frame.SampleJitter, frame.JitterSeed, frame.VerticalFov,
                    frame.CameraPosition, frame.CameraRotation, frame.SampleRotation, frame.Distance,
                    frame.TimeOfDay, players, Convert.ToBase64String(frame.RayData)));
                latestFrame = frame with
                {
                    Entities = players
                };
                try
                {
                    renderer.AddRays(frame);
                }
                catch (InvalidDataException ex)
                {
                    Console.WriteLine($"Warning: frame {fixture.Frames.Count} not rendered: {ex.Message}");
                }
            }
        }

        void OnView(object? _, CameraViewEventArg view)
        {
            lock (views)
            {
                views.Add(new CameraView
                {
                    VerticalFov = view.VerticalFov,
                    CameraPosition = view.CameraPosition,
                    CameraRotation = view.CameraRotation,
                    Hour = view.Hour,
                    IsFullSnapshot = view.IsFullSnapshot,
                    Time = view.Time,
                    Entities = [.. view.Entities.Select(Redact)],
                    RemovedEntityIds = view.RemovedEntityIds
                });
            }
        }

        static void OnRenewalFailed(object? _, ErrorMessage error) =>
            Console.WriteLine($"Warning: re-subscribe failed: {error.Code} {error.Message}");

        controller.OnFrameReceived += OnRays;
        controller.OnViewReceived += OnView;
        controller.OnKeepAliveFailed += OnRenewalFailed;
        try
        {
            var started = DateTime.UtcNow;
            var deadline = started + duration;
            for (var remaining = duration; remaining > TimeSpan.Zero; remaining = deadline - DateTime.UtcNow)
            {
                // Round the wait up to whole milliseconds: a timer can fire a hair early, and the
                // sub-millisecond remainder would otherwise complete at once and spin until the deadline.
                var slice = remaining < ResubscribeInterval ? remaining : ResubscribeInterval;
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(slice.TotalMilliseconds)));

                int count;
                lock (fixture.Frames)
                {
                    count = fixture.Frames.Count;
                }

                Console.WriteLine($"[{(int)(DateTime.UtcNow - started).TotalSeconds,3}s] frames so far: {count}");
            }
        }
        finally
        {
            controller.OnFrameReceived -= OnRays;
            controller.OnViewReceived -= OnView;
            controller.OnKeepAliveFailed -= OnRenewalFailed;
        }

        Directory.CreateDirectory(outputDirectory);
        var safeId = string.Join("_", cameraId.Split(Path.GetInvalidFileNameChars())).ToLowerInvariant();
        var jsonPath = Path.Combine(outputDirectory, $"{safeId}-frames.json");
        var pngPath = Path.Combine(outputDirectory, $"{safeId}.png");

        var png = renderer.Render();
        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(fixture, JsonOptions));
        await File.WriteAllBytesAsync(pngPath, png);

        Console.WriteLine(
            $"Captured {fixture.Frames.Count} frames at {info.Width}x{info.Height} ({info.ControlFlags}).");
        Console.WriteLine($"Fixture: {jsonPath}");
        Console.WriteLine($"Image:   {pngPath}");

        if (views.Count > 0)
        {
            var viewsPath = Path.Combine(outputDirectory, $"{safeId}-views.json");
            await File.WriteAllTextAsync(viewsPath, JsonSerializer.Serialize(views, JsonOptions));
            Console.WriteLine(
                $"Views:   {viewsPath} ({views.Count}, {controller.Scene.Entities.Count} entities in view at the end)");
        }

        var marked = CameraOverlay.Draw(png, latestFrame, controller.Scene.LatestView, controller.Scene.Entities,
            out var markers);
        if (markers > 0)
        {
            var markedPath = Path.Combine(outputDirectory, $"{safeId}-marked.png");
            await File.WriteAllBytesAsync(markedPath, marked);
            Console.WriteLine($"Marked:  {markedPath} ({markers} marked)");
        }

        return fixture.Frames.Count > 0 ? 0 : 2;
    }

    private static CameraEntity Redact(CameraEntity player) =>
        player.Name is null
            ? player
            : player with
            {
                Name = RedactedName
            };

    private static CameraViewEntity Redact(CameraViewEntity entity) =>
        entity.Player is null || entity.Name is null
            ? entity
            : entity with
            {
                Name = RedactedName
            };

    internal sealed record CapturedFrame(
        int SampleOffset,
        int? SampleCount,
        float? SampleJitter,
        uint? JitterSeed,
        float VerticalFov,
        Vector3? CameraPosition,
        Vector3? CameraRotation,
        Vector3? SampleRotation,
        float Distance,
        float? TimeOfDay,
        List<CameraEntity> Entities,
        string RayDataBase64);

    internal sealed record CaptureFixture(
        string CameraId,
        int Width,
        int Height,
        uint? Version,
        List<CapturedFrame> Frames);
}
