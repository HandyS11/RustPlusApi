namespace RustPlusApi.Camera;

/// <summary>
/// The order in which a Rust server's camera casts its rays (server build 27096015 and later): the
/// image is cut into 4×5-pixel tiles, and each of 20 phases visits one fixed position inside every
/// tile, row by row. Frames walk this cycle continuously, so each one refines the whole image a little.
/// Mirrors the server's <c>RaycastSamplePositionsJob</c>.
/// </summary>
internal sealed class SamplePattern
{
    private const int TileWidth = 4;
    private const int TileHeight = 5;
    private const int Phases = 20;

    private static readonly int[] PhaseX = [0, 2, 2, 0, 1, 3, 1, 3, 1, 3, 0, 2, 1, 3, 0, 2, 0, 1, 2, 3];
    private static readonly int[] PhaseY = [0, 2, 0, 2, 1, 1, 3, 3, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 4, 4];

    /// <summary>Pixel index (<c>y * width + x</c>) of each cycle position, or -1 where a tile overhangs the image.</summary>
    private readonly int[] _pixels;

    /// <summary>Builds the cycle for a camera of the given size.</summary>
    /// <param name="width">Camera width in pixels; validated by the caller.</param>
    /// <param name="height">Camera height in pixels; validated by the caller.</param>
    public SamplePattern(int width, int height)
    {
        TilesX = (width + TileWidth - 1) / TileWidth;
        TilesPerPhase = TilesX * ((height + TileHeight - 1) / TileHeight);
        _pixels = new int[TilesPerPhase * Phases];

        var index = 0;
        for (var phase = 0; phase < Phases; phase++)
        {
            for (var tile = 0; tile < TilesPerPhase; tile++)
            {
                var x = (tile % TilesX * TileWidth) + PhaseX[phase];
                var y = (tile / TilesX * TileHeight) + PhaseY[phase];
                _pixels[index++] = x < width && y < height ? (y * width) + x : -1;
            }
        }
    }

    /// <summary>Number of tiles across the image.</summary>
    public int TilesX { get; }

    /// <summary>Number of tiles in the image, i.e. samples per phase.</summary>
    public int TilesPerPhase { get; }

    /// <summary>Length of the full cycle: <see cref="TilesPerPhase"/> × 20, padding included.</summary>
    public int CycleLength => _pixels.Length;

    /// <summary>The pixel the sample at <paramref name="cycleIndex"/> lands on, or -1 for padding.</summary>
    /// <param name="cycleIndex">Position in the cycle, in <c>[0, CycleLength)</c>.</param>
    public int PixelAt(int cycleIndex) => _pixels[cycleIndex];
}
