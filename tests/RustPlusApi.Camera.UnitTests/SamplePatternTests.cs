using Xunit;

namespace RustPlusApi.Camera.UnitTests;

/// <summary>
/// Pins <see cref="SamplePattern"/> to the server's <c>RaycastSamplePositionsJob</c> (build 27096015):
/// 4×5-pixel tiles visited in 20 fixed phases, padded with -1 where a tile overhangs the image.
/// </summary>
public class SamplePatternTests
{
    [Fact]
    public void ExactTileMultiple_HasNoPadding()
    {
        var pattern = new SamplePattern(8, 10);

        Assert.Equal(2, pattern.TilesX);
        Assert.Equal(4, pattern.TilesPerPhase);
        Assert.Equal(80, pattern.CycleLength);
        Assert.Equal(Enumerable.Range(0, 80), Pixels(pattern).Order());
    }

    [Fact]
    public void OverhangingTiles_ArePaddedWithMinusOne_AndEveryPixelAppearsOnce()
    {
        var pattern = new SamplePattern(7, 6);

        Assert.Equal(2, pattern.TilesX);
        Assert.Equal(4, pattern.TilesPerPhase);
        Assert.Equal(80, pattern.CycleLength);
        var pixels = Pixels(pattern).ToList();
        Assert.Equal(38, pixels.Count(pixel => pixel == -1));
        Assert.Equal(Enumerable.Range(0, 42), pixels.Where(pixel => pixel >= 0).Order());
    }

    [Fact]
    public void FirstPhase_VisitsTheTopLeftCornerOfEachTile_InRowMajorTileOrder()
    {
        var pattern = new SamplePattern(8, 10);

        // Phase 0 offset (0, 0): tiles (0,0), (4,0), (0,5), (4,5) as y * width + x.
        Assert.Equal([0, 4, 40, 44], Enumerable.Range(0, 4).Select(pattern.PixelAt));
    }

    [Fact]
    public void SecondPhase_StartsAtItsPhaseOffset()
    {
        // Phase 1 offset is (2, 2) in the server's PhaseX/PhaseY tables.
        Assert.Equal((2 * 8) + 2, new SamplePattern(8, 10).PixelAt(4));
    }

    [Fact]
    public void LastPhase_UsesTheBottomTileRow()
    {
        // Phase 19 offset is (3, 4): the last entry of the cycle is tile (4, 5) + (3, 4) = (7, 9).
        Assert.Equal((9 * 8) + 7, new SamplePattern(8, 10).PixelAt(79));
    }

    private static IEnumerable<int> Pixels(SamplePattern pattern) =>
        Enumerable.Range(0, pattern.CycleLength).Select(pattern.PixelAt);
}
