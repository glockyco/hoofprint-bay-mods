using GroomingHints;
using Xunit;

public class SpotsTests
{
    [Fact]
    public void NamesEveryDirtySpot() => Assert.Equal(new[] { 0, 2 }, Spots.Left(new[] { true, false, true }, 3));

    [Fact]
    public void LeavesOutSpotsThatNoToolCanReach() => Assert.Equal(new[] { 1 }, Spots.Left(new[] { false, true, true, true }, 2));

    [Fact]
    public void FindsNothingOnACleanHorse() => Assert.Empty(Spots.Left(new bool[9], 9));
}
