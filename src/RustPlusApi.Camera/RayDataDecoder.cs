namespace RustPlusApi.Camera;

/// <summary>
/// Decodes the <c>RayData</c> of a camera frame (server build 27096015 and later) into packed rays
/// (<c>distance &lt;&lt; 16 | alignment &lt;&lt; 8 | material</c>). The first byte picks the mode:
/// <list type="bullet">
/// <item><c>1</c>, stored: 3 bytes per ray.</item>
/// <item><c>0</c>, range coded: an adaptive binary range coder (LZMA-style) that predicts each ray from
/// its left and upper neighbours in the <see cref="SamplePattern"/> tile grid. It is the exact mirror of
/// the server's <c>RaycastOutputRangeCodeJob</c>; the context numbering below is the server's.</item>
/// </list>
/// The data comes from the server and is untrusted: anything a correct encoder cannot produce throws
/// <see cref="InvalidDataException"/>, and every loop is bounded by the sample count.
/// </summary>
internal static class RayDataDecoder
{
    /// <summary>A ray that hit nothing: distance 1023, alignment 0, material 0.</summary>
    public const int Sky = 1023 << 16;

    private const byte RangeCodedMode = 0;
    private const byte StoredMode = 1;

    private const int MaxDistance = 1023;
    private const int MaxAlignment = 63;

    /// <summary>Longest gamma prefix a valid stream holds: distances (≤ 1023) need at most 10 bits.</summary>
    private const int MaxGammaBits = 10;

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
    private const int ProbabilityCount = 7593;
    private const int GammaSize = 80;

    /// <summary>Decodes one frame.</summary>
    /// <param name="rayData">The frame's ray data.</param>
    /// <param name="sampleCount">The frame's sample count. Required for range-coded data, which does not
    /// encode its own length; stored data falls back to its length when it is <see langword="null"/>.</param>
    /// <param name="sampleOffset">The frame's first cycle index, already reduced to <c>[0, CycleLength)</c>.</param>
    /// <param name="pattern">The camera's sampling pattern.</param>
    /// <returns>One packed ray per sample.</returns>
    /// <exception cref="InvalidDataException">The data is not something the server's encoder produces.</exception>
    public static int[] Decode(byte[] rayData, int? sampleCount, int sampleOffset, SamplePattern pattern)
    {
        if (rayData.Length == 0)
        {
            throw new InvalidDataException("Ray data has no mode byte.");
        }

        switch (rayData[0])
        {
            case StoredMode:
                {
                    var count = CheckCount(sampleCount ?? ((rayData.Length - 1) / 3), pattern);
                    return DecodeStored(rayData, count);
                }
            case RangeCodedMode:
                {
                    var count = CheckCount(
                        sampleCount ??
                        throw new InvalidDataException("Range-coded ray data needs the frame's SampleCount."),
                        pattern);
                    return DecodeRangeCoded(rayData, count, sampleOffset, pattern);
                }
            default:
                throw new InvalidDataException($"Unknown ray data mode {rayData[0]}.");
        }
    }

    private static int CheckCount(int count, SamplePattern pattern) =>
        count >= 0 && count <= pattern.CycleLength
            ? count
            : throw new InvalidDataException(
                $"Sample count {count} is outside 0..{pattern.CycleLength} for this camera.");

    private static int[] DecodeStored(byte[] data, int count)
    {
        // The server writes exactly the mode byte plus 3 bytes per ray; any other length is not its output.
        if (data.Length != 1 + (3 * count))
        {
            throw new InvalidDataException(
                $"Stored ray data is {data.Length} bytes, but a sample count of {count} needs {1 + (3 * count)}.");
        }

        var rays = new int[count];
        for (var k = 0; k < count; k++)
        {
            int high = data[1 + (3 * k)], middle = data[2 + (3 * k)], material = data[3 + (3 * k)];
            rays[k] = Pack((high << 2) | (middle >> 6), middle & MaxAlignment, material);
        }

        return rays;
    }

    private static int[] DecodeRangeCoded(byte[] data, int count, int sampleOffset, SamplePattern pattern)
    {
        var decoder = new RangeDecoder(data);
        var rays = new int[count];
        for (var j = 0; j < count; j++)
        {
            var inPhase = (sampleOffset + j) % pattern.CycleLength % pattern.TilesPerPhase;
            var column = inPhase % pattern.TilesX;
            var left = column > 0 && j >= 1 ? j - 1 : -1;
            var up = inPhase >= pattern.TilesX && j >= pattern.TilesX ? j - pattern.TilesX : -1;
            rays[j] = DecodeRay(decoder, rays, left, up);
        }

        return rays;
    }

    /// <summary>Decodes one ray given the indices of its left and upper neighbours.</summary>
    /// <param name="decoder">The frame's range decoder.</param>
    /// <param name="rays">The rays decoded so far.</param>
    /// <param name="left">Index of the left neighbour, or -1.</param>
    /// <param name="up">Index of the upper neighbour, or -1.</param>
    /// <exception cref="InvalidDataException">The ray's class, distance or alignment is out of range.</exception>
    private static int DecodeRay(RangeDecoder decoder, int[] rays, int left, int up)
    {
        var leftClass = left >= 0 ? Class(rays[left]) : ClassNone;
        var upClass = up >= 0 ? Class(rays[up]) : ClassNone;
        var neighbours = (leftClass * 11) + upClass;

        if (left >= 0)
        {
            var leftIsUp = up >= 0 && rays[left] == rays[up];
            if (decoder.Bit((neighbours * 2) + (leftIsUp ? 1 : 0)))
            {
                return rays[left];
            }

            if (up >= 0 && !leftIsUp && decoder.Bit(CopyUpContexts + neighbours))
            {
                return rays[up];
            }
        }

        var rayClass = decoder.Tree(ClassContexts + (neighbours * 16), 4);
        switch (rayClass)
        {
            case ClassEscape:
                return DecodeEscaped(decoder);
            case ClassSky:
                return Sky;
            case > ClassEscape:
                throw new InvalidDataException($"Invalid ray class {rayClass}.");
        }

        // From here on the class is the material (0–7).
        var fromLeft = left >= 0 && leftClass == rayClass;
        var fromUp = up >= 0 && upClass == rayClass;
        var leftBucket = left >= 0 ? 2 : 3;
        var (predicted, activity) = PredictDistance(rays, left, up, rayClass, fromLeft, fromUp, leftBucket);

        int distance;
        if (predicted < 0)
        {
            distance = decoder.Gamma(DistanceDirectGammas + (rayClass * GammaSize));
        }
        else if (decoder.Bit(DistanceZeroContexts + (((rayClass * 8) + activity) * 4) + leftBucket))
        {
            var negative = decoder.Bit(DistanceSignContexts + (rayClass * 8) + activity);
            var magnitude = decoder.Gamma(DistanceGammas + (((activity * 4) + leftBucket) * GammaSize)) + 1;
            distance = predicted + (negative ? -magnitude : magnitude);
        }
        else
        {
            distance = predicted;
        }

        CheckRange(distance, MaxDistance, "distance");

        int alignment;
        if (!fromLeft && !fromUp)
        {
            alignment = decoder.Tree(AlignmentTrees + (rayClass * 64), 6);
        }
        else
        {
            var sameClassNeighbour = fromLeft ? left : up;
            alignment = fromLeft && fromUp
                ? (Alignment(rays[left]) + Alignment(rays[up]) + 1) >> 1
                : Alignment(rays[sameClassNeighbour]);

            if (decoder.Bit(AlignmentZeroContexts + (rayClass * 2) + (distance == predicted ? 1 : 0)))
            {
                var negative = decoder.Bit(AlignmentSignContexts + rayClass);
                var magnitude = decoder.Gamma(AlignmentGammas + (rayClass * GammaSize)) + 1;
                alignment += negative ? -magnitude : magnitude;
                CheckRange(alignment, MaxAlignment, "alignment");
            }
        }

        return Pack(distance, alignment, rayClass);
    }

    /// <summary>A ray whose material is 8 or more: distance, alignment and material sent verbatim.</summary>
    /// <param name="decoder">The frame's range decoder.</param>
    private static int DecodeEscaped(RangeDecoder decoder)
    {
        var distance = decoder.Direct(10);
        var alignment = decoder.Direct(6);
        return Pack(distance, alignment, decoder.Direct(8));
    }

    /// <summary>
    /// The server's distance predictor: from both same-class neighbours (median with the upper-left one
    /// when it is the same class too, else their average), from one, or none (-1). The activity picks
    /// the delta's context: how much the two neighbours disagree, or which one predicted.
    /// </summary>
    /// <param name="rays">The rays decoded so far.</param>
    /// <param name="left">Index of the left neighbour, or -1.</param>
    /// <param name="up">Index of the upper neighbour, or -1.</param>
    /// <param name="rayClass">The class (material) of the ray being decoded.</param>
    /// <param name="fromLeft">Whether the left neighbour has the same class.</param>
    /// <param name="fromUp">Whether the upper neighbour has the same class.</param>
    /// <param name="leftBucket">2 when a left neighbour exists, else 3 (the server's context bucket).</param>
    private static (int Predicted, int Activity) PredictDistance(
        int[] rays,
        int left,
        int up,
        int rayClass,
        bool fromLeft,
        bool fromUp,
        int leftBucket)
    {
        if (fromLeft && fromUp)
        {
            var leftDistance = Distance(rays[left]);
            var upDistance = Distance(rays[up]);
            // A left neighbour exists, so the upper one has a left neighbour too unless it is sample 0.
            var upLeft = up - 1;
            var predicted = upLeft >= 0 && Class(rays[upLeft]) == rayClass
                ? Median(leftDistance, upDistance, Distance(rays[upLeft]))
                : (leftDistance + upDistance) >> 1;

            return (predicted, Activity(Math.Abs(leftDistance - upDistance)));
        }

        if (fromLeft)
        {
            return (Distance(rays[left]), 3);
        }

        return fromUp ? (Distance(rays[up]), 1 + leftBucket) : (-1, 0);
    }

    /// <summary>
    /// The median edge detector: the upper-left value outside the left/upper range suggests an edge, so
    /// take the neighbour on the far side of it; otherwise extrapolate the gradient.
    /// </summary>
    /// <param name="left">Left neighbour's distance.</param>
    /// <param name="up">Upper neighbour's distance.</param>
    /// <param name="upLeft">Upper-left neighbour's distance.</param>
    private static int Median(int left, int up, int upLeft)
    {
        if (upLeft >= Math.Max(left, up))
        {
            return Math.Min(left, up);
        }

        return upLeft <= Math.Min(left, up) ? Math.Max(left, up) : left + up - upLeft;
    }

    private static void CheckRange(int value, int max, string name)
    {
        if (value < 0 || value > max)
        {
            throw new InvalidDataException($"Decoded {name} {value} is out of range.");
        }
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

    private static int Pack(int distance, int alignment, int material) =>
        (distance << 16) | (alignment << 8) | material;

    private static int Distance(int ray) => ray >> 16;

    private static int Alignment(int ray) => (ray >> 8) & MaxAlignment;

    private static int Class(int ray)
    {
        if (ray == Sky)
        {
            return ClassSky;
        }

        var material = ray & 0xFF;
        return material >= 8 ? ClassEscape : material;
    }

    /// <summary>The decoding half of the server's adaptive binary range coder.</summary>
    private sealed class RangeDecoder
    {
        private const int ProbabilityBits = 12;
        private const int ProbabilityOne = 1 << ProbabilityBits;
        private const int AdaptShift = 4;
        private const uint Top = 1 << 24;

        private readonly byte[] _data;
        private readonly ushort[] _probabilities = new ushort[ProbabilityCount];
        private uint _code;

        /// <summary>Next byte to read. Byte 0 is the mode byte, which is also the coder's first output byte.</summary>
        private int _position = 1;

        private uint _range = uint.MaxValue;

        public RangeDecoder(byte[] data)
        {
            _data = data;
            for (var i = 0; i < _probabilities.Length; i++)
            {
                _probabilities[i] = ProbabilityOne / 2;
            }

            for (var i = 0; i < 4; i++)
            {
                _code = (_code << 8) | NextByte();
            }
        }

        public bool Bit(int context)
        {
            uint probability = _probabilities[context];
            var bound = (_range >> ProbabilityBits) * probability;
            bool one;
            if (_code < bound)
            {
                _range = bound;
                _probabilities[context] = (ushort)(probability + ((ProbabilityOne - probability) >> AdaptShift));
                one = false;
            }
            else
            {
                _code -= bound;
                _range -= bound;
                _probabilities[context] = (ushort)(probability - (probability >> AdaptShift));
                one = true;
            }

            Normalize();
            return one;
        }

        public int Direct(int bits)
        {
            var value = 0;
            for (var i = 0; i < bits; i++)
            {
                _range >>= 1;
                var bit = 0;
                if (_code >= _range)
                {
                    _code -= _range;
                    bit = 1;
                }

                value = (value << 1) | bit;
                Normalize();
            }

            return value;
        }

        public int Tree(int contexts, int bits)
        {
            var node = 1;
            for (var i = 0; i < bits; i++)
            {
                node = (node << 1) | (Bit(contexts + node) ? 1 : 0);
            }

            return node - (1 << bits);
        }

        /// <summary>
        /// An Elias-gamma code of <c>value + 1</c>: the bit length in unary, then the bits below the
        /// leading one (the first two context-coded, the rest direct).
        /// </summary>
        /// <param name="contexts">First context of the code's 80-context block.</param>
        /// <exception cref="InvalidDataException">The unary length exceeds what a valid stream holds.</exception>
        public int Gamma(int contexts)
        {
            var bits = 0;
            while (Bit(contexts + bits))
            {
                if (++bits > MaxGammaBits)
                {
                    throw new InvalidDataException($"Gamma code longer than {MaxGammaBits} bits.");
                }
            }

            var group = contexts + 16 + (bits * 4);
            var value = 1;
            for (var k = 0; k < bits; k++)
            {
                var bit = k switch
                {
                    0 => Bit(group),
                    1 => Bit(group + 1 + (value & 1)),
                    _ => Direct(1) == 1
                };
                value = (value << 1) | (bit ? 1 : 0);
            }

            return value - 1;
        }

        private void Normalize()
        {
            while (_range < Top)
            {
                _range <<= 8;
                _code = (_code << 8) | NextByte();
            }
        }

        /// <summary>
        /// The next input byte. A correct stream is never read past its end (the encoder's five-byte
        /// flush covers every byte the decoder asks for), so running out means the data was truncated.
        /// </summary>
        /// <exception cref="InvalidDataException">The data ends.</exception>
        private byte NextByte() =>
            _position < _data.Length
                ? _data[_position++]
                : throw new InvalidDataException("Ray data ends before its last sample.");
    }
}
