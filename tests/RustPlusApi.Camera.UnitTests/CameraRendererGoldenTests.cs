using System.Text.Json;
using RustPlusApi.Data.Cameras;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Golden tests against frames captured live on 2026-12-04 from a server on build 27133316 (the
/// camera protocol of build 27096015), one fixture per device: a static CCTV camera (cam01), a PTZ
/// camera (ptz01), two auto-turrets (turret01, turret02) and two drones (drone01, drone02). Each
/// fixture holds the first 40 frames of a capture, two full sampling cycles at the server's 3000 rays
/// per frame; each golden PNG is the visually approved render of exactly those frames. Refresh a
/// fixture with the sample's headless capture mode, keeping its first 40 frames:
///   dotnet run --project samples/RustPlus.Camera.ConsoleApp -- capture &lt;cameraId&gt; 8 out/
/// </summary>
public class CameraRendererGoldenTests
{
    /// <summary>Fixtures are copied next to the test assembly; resolve them from there rather
    /// than the working directory, which varies by test runner.</summary>
    private static readonly string FixturesDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    [Theory]
    [InlineData("cam01")] // static CCTV
    [InlineData("ptz01")] // PTZ camera
    [InlineData("turret01")] // auto-turret
    [InlineData("turret02")] // auto-turret
    [InlineData("drone01")] // drone
    [InlineData("drone02")] // drone
    public void Render_LiveFrames_MatchesApprovedGoldenImage(string fixtureId)
    {
        var fixture = LoadFixture(fixtureId);

        using var rendered = Image.Load<Rgba32>(RenderAll(fixture));
        using var golden = Image.Load<Rgba32>(Path.Combine(FixturesDirectory, $"{fixtureId}-golden.png"));

        Assert.Equal(golden.Width, rendered.Width);
        Assert.Equal(golden.Height, rendered.Height);
        for (var y = 0; y < golden.Height; y++)
        {
            for (var x = 0; x < golden.Width; x++)
            {
                if (golden[x, y] != rendered[x, y])
                {
                    Assert.Fail($"Pixel mismatch at ({x},{y}): golden={golden[x, y]} rendered={rendered[x, y]}");
                }
            }
        }
    }

    [Theory]
    [InlineData("cam01")]
    [InlineData("ptz01")]
    [InlineData("turret01")]
    [InlineData("turret02")]
    [InlineData("drone01")]
    [InlineData("drone02")]
    public void Render_TwoLiveSamplingCycles_PaintsEveryPixel(string fixtureId)
    {
        // 40 frames of 3000 rays walk the 57 600-entry cycle twice, so the tile pattern must have
        // reached every pixel: a transparent one means the sampling order drifted from the server's.
        var fixture = LoadFixture(fixtureId);

        using var rendered = Image.Load<Rgba32>(RenderAll(fixture));

        for (var y = 0; y < rendered.Height; y++)
        {
            for (var x = 0; x < rendered.Width; x++)
            {
                if (rendered[x, y].A != 255)
                {
                    Assert.Fail($"Pixel ({x},{y}) was never painted.");
                }
            }
        }
    }

    [Theory]
    [InlineData("cam01")]
    [InlineData("ptz01")]
    [InlineData("turret01")]
    [InlineData("turret02")]
    [InlineData("drone01")]
    [InlineData("drone02")]
    public void Encode_DecodedLiveFrames_ReproducesTheServerBytes(string fixtureId)
    {
        // Decoding a live frame and re-encoding it with the port of the server's encoder must give
        // back the exact bytes the server sent: the decoder read every ray as the server meant it,
        // the encoder port matches the live server, and no frame carries trailing bytes.
        var fixture = LoadFixture(fixtureId);
        var pattern = new SamplePattern(fixture.Width, fixture.Height);

        foreach (var frame in fixture.Frames)
        {
            var bytes = Convert.FromBase64String(frame.RayDataBase64);
            var start = frame.SampleOffset % pattern.CycleLength;

            var rays = RayDataDecoder.Decode(bytes, frame.SampleCount, start, pattern);

            Assert.Equal(bytes, RayDataEncoder.Encode(rays, start, pattern));
        }
    }

    [Theory]
    [InlineData("cam01")]
    [InlineData("ptz01")]
    [InlineData("turret01")]
    [InlineData("turret02")]
    [InlineData("drone01")]
    [InlineData("drone02")]
    public void Fixture_IsAContiguousVersion1Capture(string fixtureId)
    {
        // Guards the fixtures themselves: a trimmed or re-recorded capture that skipped a frame or
        // came from another view version would make the tests above pin something else.
        var fixture = LoadFixture(fixtureId);
        var cycleLength = new SamplePattern(fixture.Width, fixture.Height).CycleLength;

        Assert.Equal(1u, fixture.Version);
        Assert.Equal(40, fixture.Frames.Count);
        Assert.Equal(0, fixture.Frames[0].SampleOffset);
        for (var i = 1; i < fixture.Frames.Count; i++)
        {
            // The server wraps the offset at the end of the cycle.
            var previous = fixture.Frames[i - 1];
            Assert.Equal((previous.SampleOffset + previous.SampleCount) % cycleLength, fixture.Frames[i].SampleOffset);
        }
    }

    private static CaptureFixture LoadFixture(string fixtureId) =>
        JsonSerializer.Deserialize<CaptureFixture>(
            File.ReadAllText(Path.Combine(FixturesDirectory, $"{fixtureId}-frames.json")))
        ?? throw new InvalidOperationException($"{fixtureId}-frames.json deserialized to null");

    private static byte[] RenderAll(CaptureFixture fixture)
    {
        var renderer = new CameraRenderer(fixture.Width, fixture.Height);
        foreach (var frame in fixture.Frames)
        {
            renderer.AddRays(new CameraFrame
            {
                SampleOffset = frame.SampleOffset,
                SampleCount = frame.SampleCount,
                SampleJitter = frame.SampleJitter,
                JitterSeed = frame.JitterSeed,
                RayData = Convert.FromBase64String(frame.RayDataBase64)
            });
        }

        return renderer.Render();
    }

#pragma warning disable CA1812 // instantiated by JsonSerializer.Deserialize<T>
    /// <summary>One frame as the sample's capture mode records it.</summary>
    /// <param name="SampleOffset">Where the frame's rays start in the sampling cycle.</param>
    /// <param name="SampleCount">How many rays the frame carries.</param>
    /// <param name="SampleJitter">How far the server moved each ray within its pixel.</param>
    /// <param name="JitterSeed">Seed of the per-ray jitter offsets.</param>
    /// <param name="RayDataBase64">The frame's ray data, base64-encoded.</param>
    private sealed record CapturedFrame(
        int SampleOffset,
        int? SampleCount,
        float? SampleJitter,
        uint? JitterSeed,
        string RayDataBase64);

    /// <summary>A capture as the sample's capture mode records it.</summary>
    /// <param name="CameraId">The camera identifier subscribed to.</param>
    /// <param name="Width">Camera image width in pixels.</param>
    /// <param name="Height">Camera image height in pixels.</param>
    /// <param name="Version">Camera view version the server granted.</param>
    /// <param name="Frames">The recorded frames, in arrival order.</param>
    private sealed record CaptureFixture(
        string CameraId,
        int Width,
        int Height,
        uint? Version,
        List<CapturedFrame> Frames);
#pragma warning restore CA1812
}
