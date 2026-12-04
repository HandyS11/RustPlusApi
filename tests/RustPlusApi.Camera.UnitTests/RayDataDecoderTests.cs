using Xunit;
using static RustPlusApi.Camera.UnitTests.RayDataEncoder;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Pins <see cref="RayDataDecoder"/> against <see cref="RayDataEncoder"/>, the test-only port of the
/// server's encoder: every scene must survive a round trip bit-exactly, through both the range coder
/// and the stored fall-back, and malformed data must fail fast instead of decoding garbage.
/// </summary>
public class RayDataDecoderTests
{
    // ── helpers ───────────────────────────────────────────────────────────────

    /// <summary>The class tree context of a frame's first sample: no left (10) and no upper (10) neighbour.</summary>
    private const int FirstClassContexts = 363 + (((10 * 11) + 10) * 16);

    private static readonly (int Width, int Height)[] Sizes = [(160, 90), (320, 180), (7, 6), (8, 10)];

    private static readonly string[] Scenes =
        ["flat", "sky", "slope", "steps", "rough", "gradients", "escape", "regions", "steep", "noise"];

    public static TheoryData<string, int, int, int, int> RoundTrips()
    {
        var data = new TheoryData<string, int, int, int, int>();
        foreach (var scene in Scenes)
        {
            foreach (var (width, height) in Sizes)
            {
                var cycle = new SamplePattern(width, height).CycleLength;
                data.Add(scene, width, height, 1, 0);
                data.Add(scene, width, height, Math.Min(37, cycle), 1);
                data.Add(scene, width, height, Math.Min(3000, cycle), 777 % cycle);
                data.Add(scene, width, height, cycle, 0);
                data.Add(scene, width, height, 40, cycle - 5); // runs past the end of the cycle
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(RoundTrips))]
    public void Decode_RoundTripsTheServerEncoding(string scene, int width, int height, int count, int offset)
    {
        var pattern = new SamplePattern(width, height);
        var rays = Sample(pattern, width, offset, count, SceneRay(scene));

        var decoded = RayDataDecoder.Decode(Encode(rays, offset, pattern), count, offset, pattern);

        Assert.Equal(rays, decoded);
    }

    [Fact]
    public void Decode_WrapsAroundTheEndOfTheCycle()
    {
        var pattern = new SamplePattern(160, 90);
        var offset = pattern.CycleLength - 5;
        var rays = Sample(pattern, 160, offset, 40, SceneRay("steep"));
        var encoded = Encode(rays, offset, pattern);
        Assert.Equal(0, encoded[0]); // range coded, so the neighbour rules really wrap

        Assert.Equal(rays, RayDataDecoder.Decode(encoded, 40, offset, pattern));
    }

    [Fact]
    public void SkylineFrame_IsRangeCoded()
    {
        // Guards the round trips above: they must exercise the range coder, not only stored mode.
        var pattern = new SamplePattern(160, 90);
        var rays = Sample(pattern, 160, 0, 3000, SceneRay("regions"));

        var encoded = Encode(rays, 0, pattern);

        Assert.Equal(0, encoded[0]);
        Assert.True(encoded.Length < rays.Length, "a skyline frame should compress below one byte per ray");
    }

    [Fact]
    public void IncompressibleFrame_FallsBackToStoredMode()
    {
        // Escape rays cost 24 raw bits plus their class, so range coding never beats 3 bytes per ray.
        var pattern = new SamplePattern(160, 90);
        var rays = Sample(pattern, 160, 0, 3000, SceneRay("escape"));

        var encoded = Encode(rays, 0, pattern);

        Assert.Equal(1, encoded[0]);
        Assert.Equal(1 + (3 * 3000), encoded.Length);
        Assert.Equal(rays, RayDataDecoder.Decode(encoded, 3000, 0, pattern));
    }

    [Fact]
    public void Decode_StoredMode_UnpacksThreeBytesPerRay()
    {
        // distance = 0x80 << 2 | 0xFF >> 6 = 515, alignment = 0xFF & 63 = 63, material = 2.
        var decoded = RayDataDecoder.Decode([1, 0x80, 0xFF, 0x02], 1, 0, new SamplePattern(8, 10));

        Assert.Equal([Pack(515, 63, 2)], decoded);
    }

    [Fact]
    public void Decode_StoredModeWithoutSampleCount_TakesTheCountFromTheLength()
    {
        var rays = new[]
        {
            Pack(1, 2, 3), Sky, Pack(1023, 63, 255)
        };

        var decoded = RayDataDecoder.Decode(EncodeStored(rays), null, 0, new SamplePattern(8, 10));

        Assert.Equal(rays, decoded);
    }

    [Fact]
    public void Decode_ZeroSamples_ReturnsNothing()
    {
        Assert.Empty(RayDataDecoder.Decode([1], 0, 0, new SamplePattern(8, 10)));
    }

    // ── malformed data ────────────────────────────────────────────────────────

    [Fact]
    public void Decode_EmptyData_Throws() =>
        AssertInvalid("mode byte", [], 1);

    [Fact]
    public void Decode_UnknownModeByte_Throws() =>
        AssertInvalid("mode", [2, 0, 0, 0], 1);

    [Fact]
    public void Decode_RangeCodedWithoutSampleCount_Throws()
    {
        // The range coder does not encode its own length: without the count it cannot know where to stop.
        var pattern = new SamplePattern(160, 90);
        var encoded = Encode(Sample(pattern, 160, 0, 3000, SceneRay("gradients")), 0, pattern);
        Assert.Equal(0, encoded[0]);

        AssertInvalid("SampleCount", encoded, null, pattern);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(81)] // the 8×10 cycle is 80 long
    public void Decode_SampleCountOutsideTheCycle_Throws(int count) =>
        AssertInvalid($"Sample count {count} is outside 0..80", [1], count);

    [Fact]
    public void Decode_StoredPayloadShorterThanItsCount_Throws() =>
        AssertInvalid("is 6 bytes, but a sample count of 2 needs 7.", [1, 0x80, 0xFF, 0x02, 0x80, 0xFF], 2);

    [Theory]
    [InlineData(1)]
    [InlineData(null)] // the count then comes from the length, which still leaves a partial ray
    public void Decode_StoredPayloadWithTrailingBytes_Throws(int? count) =>
        // The server writes exactly 1 + 3n bytes; anything longer is not its output.
        AssertInvalid("is 5 bytes, but a sample count of 1 needs 4.", [1, 0x80, 0xFF, 0x02, 0x00], count);

    [Fact]
    public void Decode_TruncatedRangeCodedData_Throws()
    {
        var pattern = new SamplePattern(160, 90);
        var encoded = Encode(Sample(pattern, 160, 0, 3000, SceneRay("gradients")), 0, pattern);
        Assert.Equal(0, encoded[0]);

        AssertInvalid("ends", encoded[..^1], 3000, pattern);
    }

    [Fact]
    public void Decode_RangeCodedDataShorterThanTheCoderHeader_Throws() =>
        AssertInvalid("ends", [0, 0, 0], 1);

    [Fact]
    public void Decode_ClassAboveEscape_Throws() =>
        AssertInvalid("class", Crafted(encoder => encoder.Tree(FirstClassContexts, 4, 12)), 1);

    [Fact]
    public void Decode_GammaCodeLongerThanTenBits_Throws() =>
        AssertInvalid("Gamma", Crafted(encoder =>
        {
            encoder.Tree(FirstClassContexts, 4, 0);
            encoder.Gamma(5259, 5000); // direct distance of class 0: an 12-bit gamma code
        }), 1);

    [Fact]
    public void Decode_DirectDistanceAboveRange_Throws() =>
        AssertInvalid("distance", Crafted(encoder =>
        {
            encoder.Tree(FirstClassContexts, 4, 0);
            encoder.Gamma(5259, 1500);
        }), 1);

    [Theory]
    [InlineData(false, 99)] // 1000 + 100 = 1100
    [InlineData(true, 1000)] // 1000 - 1001 = -1
    public void Decode_DistanceDeltaOutOfRange_Throws(bool negative, int magnitudeMinusOne) =>
        AssertInvalid("distance", Crafted(encoder =>
        {
            WriteFirstSample(encoder, 1000, 10);
            WriteSecondSampleHeader(encoder);
            encoder.Bit(2299 + (((0 * 8) + 3) * 4) + 2, true); // distance differs from the left neighbour
            encoder.Bit(2619 + (0 * 8) + 3, negative);
            encoder.Gamma(2699 + (((3 * 4) + 2) * 80), magnitudeMinusOne);
        }), 2);

    [Theory]
    [InlineData(false, 60)] // 10 + 61 = 71
    [InlineData(true, 10)] // 10 - 11 = -1
    public void Decode_AlignmentDeltaOutOfRange_Throws(bool negative, int magnitudeMinusOne) =>
        AssertInvalid("alignment", Crafted(encoder =>
        {
            WriteFirstSample(encoder, 1000, 10);
            WriteSecondSampleHeader(encoder);
            encoder.Bit(2299 + (((0 * 8) + 3) * 4) + 2, false); // same distance as the left neighbour
            encoder.Bit(6059 + (0 * 2) + 1, true); // alignment differs
            encoder.Bit(6079 + 0, negative);
            encoder.Gamma(6089 + (0 * 80), magnitudeMinusOne);
        }), 2);

    /// <summary>A class-0 first sample with the given distance and alignment, on the 8×10 pattern.</summary>
    /// <param name="encoder">The encoder to write to.</param>
    /// <param name="distance">The sample's distance.</param>
    /// <param name="alignment">The sample's alignment.</param>
    private static void WriteFirstSample(RangeEncoder encoder, int distance, int alignment)
    {
        encoder.Tree(FirstClassContexts, 4, 0);
        encoder.Gamma(5259, distance);
        encoder.Tree(6889, 6, alignment);
    }

    /// <summary>
    /// Second sample on the 8×10 pattern at offset 0: its left neighbour is sample 0 (class 0) and it has
    /// no upper neighbour, so the neighbour context is 0 × 11 + 10. Not a copy of the left ray, class 0.
    /// </summary>
    /// <param name="encoder">The encoder to write to.</param>
    private static void WriteSecondSampleHeader(RangeEncoder encoder)
    {
        encoder.Bit((((0 * 11) + 10) * 2) + 0, false);
        encoder.Tree(363 + (((0 * 11) + 10) * 16), 4, 0);
    }

    private static byte[] Crafted(Action<RangeEncoder> write)
    {
        var encoder = new RangeEncoder();
        write(encoder);
        return encoder.Finish();
    }

    private static void AssertInvalid(string messagePart, byte[] data, int? count, SamplePattern? pattern = null)
    {
        var ex = Assert.Throws<InvalidDataException>(() =>
            RayDataDecoder.Decode(data, count, 0, pattern ?? new SamplePattern(8, 10)));
        Assert.Contains(messagePart, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static Func<int, int, int> SceneRay(string scene) => scene switch
    {
        "flat" => (_, _) => Pack(300, 40, 1),
        "sky" => (_, _) => Sky,
        // Left (4 px across) and upper (5 px up) neighbours differ by |8 - 5| = 3: activity level 3.
        "slope" => (x, y) => Pack(100 + (2 * x) + y, 30, 1),
        // Material 0 in 4×5 steps: the left and upper neighbours are equal and the sample one higher,
        // so the copy-left bit takes its "left equals up" context.
        "steps" => (x, y) => Pack(300 + (x / 4) + (y / 5), 20, 0),
        // One material, distances scattered over 160: every activity level, adjacent ones in the same
        // frame and class, so a sample filed under the wrong level desynchronises the decoder.
        "rough" => (x, y) => Pack(300 + (Hash(x, y) % 160), 20 + (Hash(y, x) % 8), 1),
        // Every material class, in blocks, with smooth distance and alignment ramps.
        "gradients" => (x, y) => Pack((200 + (3 * x) + (5 * y)) % 1024, (x + (2 * y)) % 64, ((x / 6) + (y / 5)) % 8),
        "escape" => (x, y) => Pack((500 + x) % 1024, y % 64, 8 + (((x * 7) + y) % 248)),
        // Sky, a terrain ramp, and a noisy third, like a real scene with a skyline.
        "regions" => (x, y) => (x % 30) switch
        {
            < 10 => Sky,
            < 20 => Pack(Math.Min(1023, 100 + (y * 9)), 20 + (x % 5), 1),
            _ => Hash(x, y) % 4 == 0 ? Pack(Hash(x, y) % 1024, Hash(y, x) % 64, Hash(x, x) % 8) : Pack(700, 63, 7)
        },
        // Large jumps between neighbours: big gamma codes and every activity level.
        "steep" => (x, y) => Pack(((x * 200) + (y * 37)) % 1024, ((x * 13) + (y * 29)) % 64, x % 2 == 0 ? 3 : 5),
        "noise" => (x, y) => Hash(x, y) % 9 == 0
            ? Sky
            : Pack(Hash(x, y) % 1024, Hash(y, x) % 64, Hash(x + y, x) % 12),
        _ => throw new ArgumentOutOfRangeException(nameof(scene), scene, null)
    };

    private static int Hash(int a, int b)
    {
        unchecked
        {
            var h = (a * 73856093) ^ (b * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return h & int.MaxValue;
        }
    }
}
