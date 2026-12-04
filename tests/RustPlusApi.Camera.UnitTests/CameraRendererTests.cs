using RustPlusApi.Data.Cameras;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;
using static RustPlusApi.Camera.UnitTests.RayDataEncoder;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Pins <see cref="CameraRenderer"/>: where each sample lands (the server's tile cycle, image y flipped
/// because pixel row 0 is the bottom of the view), what colour it gets, and how bad frames are refused.
/// Frames are built with <see cref="RayDataEncoder"/>, the port of the server's encoder, so the tests
/// feed the renderer the same bytes a build 27096015 server sends.
/// </summary>
public class CameraRendererTests
{
    private static readonly Rgba32 Transparent = new(0, 0, 0, 0);
    private static readonly Rgba32 SkyColour = new(208, 230, 252);

    /// <summary>Material 2 at full alignment: palette [0.3, 0.7, 1.0] × 255.</summary>
    private static readonly Rgba32 Water = new(76, 178, 255);

    /// <summary>The renderer's palette, copied so placement tests can predict every pixel.</summary>
    private static readonly float[][] Palette =
    [
        [0.5f, 0.5f, 0.5f], [0.8f, 0.7f, 0.7f], [0.3f, 0.7f, 1f], [0.6f, 0.6f, 0.6f],
        [0.7f, 0.7f, 0.7f], [0.8f, 0.6f, 0.4f], [1f, 0.4f, 0.4f], [1f, 0.1f, 0.1f],
    ];

    // ──────────────────────────────────────────────────────────────────────────
    // Dimension validation (server-supplied, so untrusted)
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, 90)] // zero
    [InlineData(160, 0)] // zero
    [InlineData(-1, -1)] // negative
    [InlineData(-5, 3)] // negative
    [InlineData(32769, 1)] // one past the largest accepted width
    [InlineData(1, 32769)] // one past the largest accepted height
    [InlineData(40000, 1)] // well past the largest accepted width
    [InlineData(1, 40000)] // well past the largest accepted height
    [InlineData(4097, 4097)] // area past the 4096 x 4096 cap
    [InlineData(1, 20_000_000)] // area past the cap along one axis
    public void Constructor_RejectsOutOfRangeServerDimensions(int width, int height)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new CameraRenderer(width, height));

        Assert.StartsWith("Camera ", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(320, 180)] // the server's default camera
    [InlineData(1, 1)] // minimum
    [InlineData(4096, 4096)] // the cap itself
    [InlineData(1, 32768)] // the largest accepted height
    public void Constructor_AcceptsDimensionsWithinRange(int width, int height)
    {
        using var image = Load(new CameraRenderer(width, height).Render());

        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
    }

    [Fact]
    public void AddRays_AtTheLargestAcceptedWidth_PaintsEveryPixel()
    {
        // One pixel high: 16 of the 20 phases fall below the image, so most of the cycle is padding.
        const int width = 32768;
        var renderer = new CameraRenderer(width, 1);
        var pattern = new SamplePattern(width, 1);

        renderer.AddRays(FrameOf(pattern, width, 0, pattern.CycleLength, (_, _) => Pack(512, 63, 2)));

        using var image = Load(renderer.Render());
        Assert.All(Enumerable.Range(0, width), x => Assert.Equal(Water, image[x, 0]));
    }

    [Fact]
    public void Render_EmptyBuffer_ProducesImageOfRequestedSize()
    {
        using var image = Load(new CameraRenderer(32, 24).Render());

        Assert.Equal(32, image.Width);
        Assert.Equal(24, image.Height);
    }

    [Fact]
    public void Render_EmptyBuffer_AllPixelsTransparent()
    {
        using var image = Load(new CameraRenderer(4, 4).Render());

        AssertEveryPixel(image, (_, _) => Transparent);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Placement: sample j lands on the pattern's pixel at SampleOffset + j
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AddRays_FirstSampleOfTheCycle_PaintsTheBottomLeftPixel()
    {
        var renderer = new CameraRenderer(8, 10);

        renderer.AddRays(Stored(0, Pack(512, 63, 2)));

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (x, y) => x == 0 && y == 9 ? Water : Transparent);
    }

    [Fact]
    public void AddRays_SampleOffset_PaintsThatCycleEntry_WithYFlipped()
    {
        // Cycle index 4 on 8×10 is phase 1's first tile: pixel (2, 2), so image row 10 - 1 - 2 = 7.
        var renderer = new CameraRenderer(8, 10);

        renderer.AddRays(Stored(4, Pack(512, 63, 2)));

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (x, y) => x == 2 && y == 7 ? Water : Transparent);
    }

    [Theory]
    [InlineData(-76)] // negative: -76 ≡ 4 (mod 80)
    [InlineData(84)] // past the end: 84 ≡ 4 (mod 80)
    [InlineData(-156)] // more than one cycle below zero
    public void AddRays_SampleOffsetOutsideTheCycle_IsReducedModuloTheCycle(int offset)
    {
        var renderer = new CameraRenderer(8, 10);

        renderer.AddRays(Stored(offset, Pack(512, 63, 2)));

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (x, y) => x == 2 && y == 7 ? Water : Transparent);
    }

    [Fact]
    public void AddRays_FrameRunningPastTheEndOfTheCycle_WrapsToItsStart()
    {
        // Cycle indices 78, 79, 0, 1 on 8×10: pixels (3, 9), (7, 9), (0, 0), (4, 0).
        var renderer = new CameraRenderer(8, 10);

        renderer.AddRays(Stored(78, Pack(512, 63, 2), Pack(512, 63, 2), Pack(512, 63, 2), Pack(512, 63, 2)));

        using var image = Load(renderer.Render());
        (int X, int Y)[] painted = [(3, 9), (7, 9), (0, 0), (4, 0)];
        AssertEveryPixel(image, (x, y) => painted.Contains((x, 10 - 1 - y)) ? Water : Transparent);
    }

    [Theory]
    [InlineData(8, 10)] // whole tiles
    [InlineData(7, 6)] // overhanging tiles, so the cycle carries padding
    [InlineData(160, 90)]
    public void AddRays_FullRangeCodedCycle_PaintsEveryPixelWithItsOwnRay(int width, int height)
    {
        var renderer = new CameraRenderer(width, height);
        var pattern = new SamplePattern(width, height);
        var frame = FrameOf(pattern, width, 0, pattern.CycleLength, DistinctRays);
        Assert.Equal(0, frame.RayData[0]); // range coded

        renderer.AddRays(frame);

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (x, y) => Expected(DistinctRays(x, height - 1 - y)));
    }

    [Fact]
    public void AddRays_FramesWalkingTheCycle_AddUpToTheWholeImage()
    {
        // The server sends the cycle in consecutive slices; each frame refines the image.
        var renderer = new CameraRenderer(160, 90);
        var pattern = new SamplePattern(160, 90);
        for (var offset = 0; offset < pattern.CycleLength; offset += 1000)
        {
            var count = Math.Min(1000, pattern.CycleLength - offset);
            renderer.AddRays(FrameOf(pattern, 160, offset, count, DistinctRays));
        }

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (x, y) => Expected(DistinctRays(x, 90 - 1 - y)));
    }

    [Fact]
    public void AddRays_PaddingSamples_AreNotPainted()
    {
        // On 7×6 the tiles overhang the image; padding entries carry sky rays that must go nowhere.
        var pattern = new SamplePattern(7, 6);
        var padding = Enumerable.Range(0, pattern.CycleLength).First(index => pattern.PixelAt(index) < 0);
        var renderer = new CameraRenderer(7, 6);

        renderer.AddRays(Stored(padding, Sky));

        using var image = Load(renderer.Render());
        AssertEveryPixel(image, (_, _) => Transparent);
    }

    [Fact]
    public void AddRays_LaterFrame_OverwritesTheSamePixel()
    {
        var renderer = new CameraRenderer(8, 10);

        renderer.AddRays(Stored(0, Pack(512, 63, 2)));
        renderer.AddRays(Stored(0, Pack(512, 63, 6)));

        using var image = Load(renderer.Render());
        Assert.Equal(new Rgba32(255, 102, 102), image[0, 9]);
    }

    [Fact]
    public void AddRays_RangeCodedFrame_RendersLikeItsStoredEquivalent()
    {
        var pattern = new SamplePattern(160, 90);
        var rays = Sample(pattern, 160, 500, 3000, DistinctRays);
        var rangeCoded = new CameraRenderer(160, 90);
        var stored = new CameraRenderer(160, 90);

        rangeCoded.AddRays(new CameraFrame
        {
            RayData = Encode(rays, 500, pattern), SampleOffset = 500, SampleCount = 3000
        });
        stored.AddRays(new CameraFrame
        {
            RayData = EncodeStored(rays), SampleOffset = 500, SampleCount = 3000
        });

        Assert.Equal(stored.Render(), rangeCoded.Render());
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Colour: palette × alignment, sky, escape materials
    // ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, 127, 127, 127)] // [0.5, 0.5, 0.5]
    [InlineData(1, 204, 178, 178)] // [0.8, 0.7, 0.7]
    [InlineData(2, 76, 178, 255)] // [0.3, 0.7, 1.0]
    [InlineData(3, 153, 153, 153)] // [0.6, 0.6, 0.6]
    [InlineData(4, 178, 178, 178)] // [0.7, 0.7, 0.7]
    [InlineData(5, 204, 153, 102)] // [0.8, 0.6, 0.4]
    [InlineData(6, 255, 102, 102)] // [1.0, 0.4, 0.4]
    [InlineData(7, 255, 25, 25)] // [1.0, 0.1, 0.1]
    [InlineData(10, 76, 178, 255)] // escape material: 10 % 8 = 2
    [InlineData(255, 255, 25, 25)] // escape material: 255 % 8 = 7
    public void Material_FullAlignment_ExactPixelColour(int material, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgba32(r, g, b), RenderOne(Pack(512, 63, material)));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)] // facing away: black, but opaque
    [InlineData(32, 38, 90, 129)] // 32 / 63 of [0.3, 0.7, 1.0] × 255, truncated
    public void Alignment_ScalesThePaletteColour(int alignment, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgba32(r, g, b), RenderOne(Pack(512, alignment, 2)));
    }

    [Fact]
    public void SkyRay_RendersSkyColour()
    {
        Assert.Equal(SkyColour, RenderOne(Sky));
    }

    [Fact]
    public void FarRayThatIsNotSky_RendersItsMaterial()
    {
        // Same distance as sky, but material 1 at alignment 0: black, not the sky colour.
        Assert.Equal(new Rgba32(0, 0, 0), RenderOne(Pack(1023, 0, 1)));
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Frames that carry nothing, and frames that are broken
    // ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AddRays_EmptyRayData_IsANoOp()
    {
        var renderer = new CameraRenderer(8, 10);
        renderer.AddRays(Stored(0, Pack(512, 63, 2)));
        var before = renderer.Render();

        renderer.AddRays(new CameraFrame
        {
            RayData = [], SampleOffset = 4, SampleCount = 3
        });

        Assert.Equal(before, renderer.Render());
    }

    [Fact]
    public void AddRays_MalformedRayData_ThrowsAndLeavesTheImageUnchanged()
    {
        var renderer = new CameraRenderer(8, 10);
        renderer.AddRays(Stored(0, Pack(512, 63, 2)));
        var before = renderer.Render();

        Assert.Throws<InvalidDataException>(() =>
            renderer.AddRays(new CameraFrame
            {
                RayData = [2, 0, 0, 0], SampleOffset = 4, SampleCount = 1
            }));

        Assert.Equal(before, renderer.Render());
    }

    [Fact]
    public void AddRays_RangeCodedFrameWithoutSampleCount_Throws()
    {
        var pattern = new SamplePattern(160, 90);
        var frame = FrameOf(pattern, 160, 0, 3000, DistinctRays) with
        {
            SampleCount = null
        };

        Assert.Throws<InvalidDataException>(() => new CameraRenderer(160, 90).AddRays(frame));
    }

    [Fact]
    public void AddRays_TruncatedRayData_Throws()
    {
        var pattern = new SamplePattern(160, 90);
        var frame = FrameOf(pattern, 160, 0, 3000, DistinctRays);

        Assert.Throws<InvalidDataException>(() =>
            new CameraRenderer(160, 90).AddRays(frame with
            {
                RayData = frame.RayData[..^1]
            }));
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────────────────

    private static Image<Rgba32> Load(byte[] png) => Image.Load<Rgba32>(png);

    /// <summary>A stored-mode frame carrying <paramref name="rays"/> from <paramref name="offset"/> on.</summary>
    /// <param name="offset">The frame's <see cref="CameraFrame.SampleOffset"/>, as the server sends it.</param>
    /// <param name="rays">The packed rays.</param>
    private static CameraFrame Stored(int offset, params int[] rays) =>
        new()
        {
            RayData = EncodeStored(rays), SampleOffset = offset, SampleCount = rays.Length
        };

    /// <summary>The frame a server sends for <paramref name="rayAt"/>, encoded exactly as the server does.</summary>
    /// <param name="pattern">The camera's sampling pattern.</param>
    /// <param name="width">The camera width.</param>
    /// <param name="offset">The frame's first cycle index.</param>
    /// <param name="count">The frame's sample count.</param>
    /// <param name="rayAt">The scene: the packed ray at pixel (x, y), y counted from the bottom.</param>
    private static CameraFrame FrameOf(
        SamplePattern pattern,
        int width,
        int offset,
        int count,
        Func<int, int, int> rayAt) =>
        new()
        {
            RayData = Encode(Sample(pattern, width, offset, count, rayAt), offset, pattern),
            SampleOffset = offset,
            SampleCount = count
        };

    /// <summary>The colour of one ray, rendered at the first pixel of an 8×10 camera.</summary>
    /// <param name="ray">The packed ray.</param>
    private static Rgba32 RenderOne(int ray)
    {
        var renderer = new CameraRenderer(8, 10);
        renderer.AddRays(Stored(0, ray));
        using var image = Load(renderer.Render());
        return image[0, 9];
    }

    /// <summary>A scene whose neighbouring pixels all render differently, so a misplaced sample shows.</summary>
    /// <param name="x">Pixel column.</param>
    /// <param name="y">Pixel row, counted from the bottom.</param>
    private static int DistinctRays(int x, int y) =>
        (x + y) % 11 == 10 ? Sky : Pack(100 + x + y, ((x * 5) + (y * 3)) % 64, (x + (2 * y)) % 8);

    /// <summary>The colour the renderer should give <paramref name="ray"/>.</summary>
    /// <param name="ray">The packed ray.</param>
    private static Rgba32 Expected(int ray)
    {
        if (ray == Sky)
        {
            return SkyColour;
        }

        var alignment = ((ray >> 8) & 63) / 63f;
        var palette = Palette[(ray & 255) % 8];
        return new Rgba32(
            (byte)(alignment * palette[0] * 255f),
            (byte)(alignment * palette[1] * 255f),
            (byte)(alignment * palette[2] * 255f));
    }

    /// <summary>Asserts every pixel of <paramref name="image"/>, in image coordinates (row 0 at the top).</summary>
    /// <param name="image">The rendered image.</param>
    /// <param name="expected">The colour each pixel should have.</param>
    private static void AssertEveryPixel(Image<Rgba32> image, Func<int, int, Rgba32> expected)
    {
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                Assert.True(expected(x, y) == image[x, y],
                    $"pixel ({x}, {y}): expected {expected(x, y)}, got {image[x, y]}");
            }
        }
    }
}
