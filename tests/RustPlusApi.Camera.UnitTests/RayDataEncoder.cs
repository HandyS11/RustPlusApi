namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Test-only port of the Rust server's camera ray encoder (<c>CompanionServer.Cameras.RaycastOutputRangeCodeJob</c>,
/// build 27096015), kept as close to the decompiled original as C# allows so that round trips through
/// <see cref="RayDataDecoder"/> pin the decoder against the server's own algorithm rather than against
/// itself. A misreading shared by both ports is beyond these tests; only frames captured from a live
/// server can catch it.
/// </summary>
internal static class RayDataEncoder
{
    public const int Sky = 67043328;

    private const int ClassSky = 8;
    private const int ClassEscape = 9;
    private const int ClassNone = 10;
    private const int CopyUpContexts = 242;
    private const int ClassContexts = 363;
    private const int DistanceZeroContexts = 2299;
    private const int DistanceSignContexts = 2619;
    private const int DistanceGammas = 2699;
    private const int DistanceDirectGammas = 5259;
    private const int AlignmentZeroContexts = 6059;
    private const int AlignmentSignContexts = 6079;
    private const int AlignmentGammas = 6089;
    private const int AlignmentTrees = 6889;
    private const int GammaSize = 80;

    /// <summary>Packs a ray the way the server's ray processing job does.</summary>
    /// <param name="distance">Distance, 0–1023.</param>
    /// <param name="alignment">Alignment, 0–63.</param>
    /// <param name="material">Material index, 0–255.</param>
    public static int Pack(int distance, int alignment, int material) =>
        (distance << 16) | (alignment << 8) | material;

    /// <summary>
    /// The rays the server casts for one frame: sample <c>j</c> looks at the pixel at cycle index
    /// <c>offset + j</c> (wrapping), and padding positions are zero-length rays, which hit nothing and
    /// so come back as sky (<c>RaycastRaySetupJob</c>).
    /// </summary>
    /// <param name="pattern">The camera's sampling pattern.</param>
    /// <param name="width">The camera width.</param>
    /// <param name="offset">The frame's first cycle index, in <c>[0, pattern.CycleLength)</c>.</param>
    /// <param name="count">The frame's sample count.</param>
    /// <param name="rayAt">The scene: the packed ray seen at pixel (x, y), y counted from the bottom.</param>
    public static int[] Sample(SamplePattern pattern, int width, int offset, int count, Func<int, int, int> rayAt)
    {
        var rays = new int[count];
        for (var j = 0; j < count; j++)
        {
            var pixel = pattern.PixelAt((offset + j) % pattern.CycleLength);
            rays[j] = pixel < 0 ? Sky : rayAt(pixel % width, pixel / width);
        }

        return rays;
    }

    /// <summary>
    /// Encodes <paramref name="rays"/>, the samples of one frame starting at cycle index
    /// <paramref name="sampleOffset"/>, exactly as the server does, including the fall-back to stored mode
    /// when range coding would not be smaller.
    /// </summary>
    /// <param name="rays">The packed rays of the frame.</param>
    /// <param name="sampleOffset">The frame's first cycle index, in <c>[0, pattern.CycleLength)</c>.</param>
    /// <param name="pattern">The camera's sampling pattern.</param>
    public static byte[] Encode(int[] rays, int sampleOffset, SamplePattern pattern)
    {
        var length = rays.Length;
        var storedLength = 1 + (length * 3);
        var tilesX = pattern.TilesX;
        var tilesPerPhase = pattern.TilesPerPhase;
        var cycleLength = pattern.CycleLength;
        var encoder = new RangeEncoder();
        for (var j = 0; j < length; j++)
        {
            var num2 = sampleOffset + j;
            if (num2 >= cycleLength)
            {
                num2 -= cycleLength;
            }

            var num3 = num2 % tilesPerPhase;
            var num4 = num3 % tilesX;
            var num5 = j >= 1 && num4 > 0 ? j - 1 : -1;
            var num6 = j >= tilesX && num3 >= tilesX ? j - tilesX : -1;
            var num7 = num6 >= 0 && num4 > 0 ? num6 - 1 : -1;
            var num8 = num5 >= 0 ? 2 : 3;
            var num9 = rays[j];
            var num10 = num5 >= 0 ? Class(rays[num5]) : ClassNone;
            var num11 = num6 >= 0 ? Class(rays[num6]) : ClassNone;
            var num12 = (num10 * 11) + num11;
            if (num5 >= 0)
            {
                var num13 = num6 >= 0 && rays[num5] == rays[num6] ? 1 : 0;
                var flag = num9 == rays[num5];
                encoder.Bit((num12 * 2) + num13, flag);
                if (flag)
                {
                    continue;
                }

                if (num6 >= 0 && num13 == 0)
                {
                    flag = num9 == rays[num6];
                    encoder.Bit(CopyUpContexts + num12, flag);
                    if (flag)
                    {
                        continue;
                    }
                }
            }

            var num14 = Distance(num9);
            var num15 = Alignment(num9);
            var num16 = Class(num9);
            encoder.Tree(ClassContexts + (num12 * 16), 4, num16);
            if (num16 == ClassEscape)
            {
                encoder.Direct(num14, 10);
                encoder.Direct(num15, 6);
                encoder.Direct(Material(num9), 8);
                continue;
            }

            if (num16 == ClassSky)
            {
                continue;
            }

            var flag2 = num5 >= 0 && num10 == num16;
            var flag3 = num6 >= 0 && num11 == num16;
            var flag4 = num7 >= 0 && Class(rays[num7]) == num16;
            int num22;
            int num23;
            if (flag2 && flag3)
            {
                var num17 = Distance(rays[num5]);
                var num18 = Distance(rays[num6]);
                num22 = flag4 ? MedianPredictor(num17, num18, Distance(rays[num7])) : (num17 + num18) >> 1;

                num23 = Activity(Math.Abs(num17 - num18));
            }
            else if (flag2)
            {
                num22 = Distance(rays[num5]);
                num23 = num8 == 3 ? 7 : Math.Min(7, 1 + num8);
            }
            else if (flag3)
            {
                num22 = Distance(rays[num6]);
                num23 = Math.Min(7, 1 + num8);
            }
            else
            {
                num22 = -1;
                num23 = 0;
            }

            if (num22 >= 0)
            {
                var num24 = num14 - num22;
                encoder.Bit(DistanceZeroContexts + ((((num16 * 8) + num23) * 4) + num8), num24 != 0);
                if (num24 != 0)
                {
                    encoder.Bit(DistanceSignContexts + (num16 * 8) + num23, num24 < 0);
                    encoder.Gamma(DistanceGammas + (((num23 * 4) + num8) * GammaSize), Math.Abs(num24) - 1);
                }
            }
            else
            {
                encoder.Gamma(DistanceDirectGammas + (num16 * GammaSize), num14);
            }

            if (flag2 || flag3)
            {
                var single = flag2 ? num5 : num6;
                var num25 = flag2 && flag3
                    ? (Alignment(rays[num5]) + Alignment(rays[num6]) + 1) >> 1
                    : Alignment(rays[single]);
                var num26 = num15 - num25;
                encoder.Bit(AlignmentZeroContexts + (num16 * 2) + (num14 == num22 ? 1 : 0), num26 != 0);
                if (num26 != 0)
                {
                    encoder.Bit(AlignmentSignContexts + num16, num26 < 0);
                    encoder.Gamma(AlignmentGammas + (num16 * GammaSize), Math.Abs(num26) - 1);
                }
            }
            else
            {
                encoder.Tree(AlignmentTrees + (num16 * 64), 6, num15);
            }
        }

        var encoded = encoder.Finish();
        return encoded.Length >= storedLength ? EncodeStored(rays) : encoded;
    }

    /// <summary>Encodes <paramref name="rays"/> in stored mode: a <c>1</c>, then 3 bytes per ray.</summary>
    /// <param name="rays">The packed rays of the frame.</param>
    public static byte[] EncodeStored(int[] rays)
    {
        var data = new byte[1 + (rays.Length * 3)];
        data[0] = 1;
        for (var k = 0; k < rays.Length; k++)
        {
            var distance = Distance(rays[k]);
            data[1 + (k * 3)] = (byte)(distance >> 2);
            data[2 + (k * 3)] = (byte)(((distance & 3) << 6) | Alignment(rays[k]));
            data[3 + (k * 3)] = (byte)Material(rays[k]);
        }

        return data;
    }

    private static int MedianPredictor(int num17, int num18, int num19)
    {
        var num20 = Math.Max(num17, num18);
        var num21 = Math.Min(num17, num18);
        if (num19 >= num20)
        {
            return num21;
        }

        return num19 <= num21 ? num20 : num17 + num18 - num19;
    }

    private static int Distance(int ray) => (ray >> 16) & 0x3FF;

    private static int Alignment(int ray) => (ray >> 8) & 0x3F;

    private static int Material(int ray) => ray & 0xFF;

    private static int Class(int ray)
    {
        if (ray == Sky)
        {
            return ClassSky;
        }

        var material = Material(ray);
        return material >= 8 ? ClassEscape : material;
    }

    private static int Activity(int difference) => difference switch
    {
        <= 2 => difference,
        <= 4 => 3,
        <= 8 => 4,
        <= 16 => 5,
        <= 64 => 6,
        _ => 7
    };
}

/// <summary>
/// The server's adaptive binary range encoder (LZMA-style carry/cache), exposed to tests so they can
/// also hand-craft malformed streams symbol by symbol.
/// </summary>
internal sealed class RangeEncoder
{
    private readonly List<byte> _bytes = [];
    private readonly ushort[] _probabilities = [.. Enumerable.Repeat((ushort)2048, 7593)];
    private byte _cache;
    private int _cacheSize = 1;
    private ulong _low;
    private uint _range = uint.MaxValue;

    public void Bit(int context, bool one)
    {
        uint probability = _probabilities[context];
        var bound = (_range >> 12) * probability;
        if (!one)
        {
            _range = bound;
            _probabilities[context] = (ushort)(probability + ((4096 - probability) >> 4));
        }
        else
        {
            _low += bound;
            _range -= bound;
            _probabilities[context] = (ushort)(probability - (probability >> 4));
        }

        Normalize();
    }

    public void Direct(int value, int bits)
    {
        for (var num = bits - 1; num >= 0; num--)
        {
            _range >>= 1;
            if (((value >> num) & 1) != 0)
            {
                _low += _range;
            }

            Normalize();
        }
    }

    public void Tree(int contexts, int bits, int value)
    {
        var num = 1;
        for (var num2 = bits - 1; num2 >= 0; num2--)
        {
            var num3 = (value >> num2) & 1;
            Bit(contexts + num, num3 != 0);
            num = (num << 1) | num3;
        }
    }

    public void Gamma(int contexts, int value)
    {
        var num = value + 1;
        var num2 = 31 - LeadingZeroCount(num);
        for (var i = 0; i <= num2; i++)
        {
            Bit(contexts + Math.Min(i, 15), i < num2);
        }

        var num3 = contexts + 16 + (Math.Min(num2, 15) * 4);
        var num4 = 1;
        for (var num5 = num2 - 1; num5 >= 0; num5--)
        {
            var num6 = (num >> num5) & 1;
            switch (num2 - 1 - num5)
            {
                case 0:
                    Bit(num3, num6 != 0);
                    break;
                case 1:
                    Bit(num3 + 1 + (num4 & 1), num6 != 0);
                    break;
                default:
                    Direct(num6, 1);
                    break;
            }

            num4 = (num4 << 1) | num6;
        }
    }

    /// <summary>Flushes the coder (five low shifts, as the server does) and returns every byte written.</summary>
    public byte[] Finish()
    {
        for (var i = 0; i < 5; i++)
        {
            ShiftLow();
        }

        return [.. _bytes];
    }

    private static int LeadingZeroCount(int value)
    {
        var count = 0;
        for (var bit = 31; bit >= 0 && ((value >> bit) & 1) == 0; bit--)
        {
            count++;
        }

        return count;
    }

    private void Normalize()
    {
        while (_range < 16777216)
        {
            _range <<= 8;
            ShiftLow();
        }
    }

    private void ShiftLow()
    {
        if (_low < 4278190080u || _low >= 4294967296L)
        {
            var b = (byte)(_low >> 32);
            var b2 = _cache;
            do
            {
                _bytes.Add((byte)(b2 + b));
                b2 = byte.MaxValue;
            } while (--_cacheSize != 0);

            _cache = (byte)(_low >> 24);
        }

        _cacheSize++;
        _low = (_low & 0xFFFFFF) << 8;
    }
}
