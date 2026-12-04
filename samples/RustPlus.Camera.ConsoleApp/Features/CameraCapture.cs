using System.Text.Json;
using RustPlusApi.Camera;
using RustPlusApi.Data;
using RustPlusApi.Data.Events;
using RustPlusApi.Interfaces;

namespace RustPlus.Camera.ConsoleApp.Features;

/// <summary>
/// Headless capture for golden-fixture generation: opens a <see cref="CameraController"/>
/// (which renews the subscription every 5 s to keep the stream alive), records every received
/// frame for a fixed duration, then writes a JSON fixture of the raw frames plus the rendered PNG.
/// </summary>
/// <param name="rustPlus">The connected Rust+ client to capture from.</param>
internal sealed class CameraCapture(IRustPlus rustPlus)
{
    private static readonly TimeSpan ResubscribeInterval = TimeSpan.FromSeconds(5);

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
        var response = await CameraController.SubscribeAsync(rustPlus, cameraId, ResubscribeInterval);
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

        void OnRays(object? _, CameraRaysEventArg frame)
        {
            lock (fixture.Frames)
            {
                // Record first: a frame the renderer cannot decode is exactly the one worth keeping.
                fixture.Frames.Add(new CapturedFrame(
                    frame.SampleOffset, frame.SampleCount, frame.SampleJitter, frame.JitterSeed,
                    Convert.ToBase64String(frame.RayData)));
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

        static void OnRenewalFailed(object? _, ErrorMessage error) =>
            Console.WriteLine($"Warning: re-subscribe failed: {error.Code} {error.Message}");

        controller.OnFrameReceived += OnRays;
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
            controller.OnKeepAliveFailed -= OnRenewalFailed;
        }

        Directory.CreateDirectory(outputDirectory);
        var safeId = string.Join("_", cameraId.Split(Path.GetInvalidFileNameChars())).ToLowerInvariant();
        var jsonPath = Path.Combine(outputDirectory, $"{safeId}-frames.json");
        var pngPath = Path.Combine(outputDirectory, $"{safeId}.png");

        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(fixture, JsonOptions));
        await File.WriteAllBytesAsync(pngPath, renderer.Render());

        Console.WriteLine(
            $"Captured {fixture.Frames.Count} frames at {info.Width}x{info.Height} ({info.ControlFlags}).");
        Console.WriteLine($"Fixture: {jsonPath}");
        Console.WriteLine($"Image:   {pngPath}");
        return fixture.Frames.Count > 0 ? 0 : 2;
    }

    internal sealed record CapturedFrame(
        int SampleOffset,
        int? SampleCount,
        float? SampleJitter,
        uint? JitterSeed,
        string RayDataBase64);

    internal sealed record CaptureFixture(
        string CameraId,
        int Width,
        int Height,
        uint? Version,
        List<CapturedFrame> Frames);
}
