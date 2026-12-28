using Xunit;

namespace RidingPrompts.Tests;

public sealed class FenceTests
{
    [Theory]
    [InlineData("RidingObstacle Forest Water 200(Clone)")]
    [InlineData("RidingObstacle Forest Water 200 (1)")]
    public void WaterNeedsALaterKeyThanAFence(string water)
    {
        var fence = Fence.Of("RidingObstacle Fence Vertical 60(Clone)").Window(Pace.Gallop);

        Assert.True(Fence.Of(water).Window(Pace.Gallop).Cue > fence.Cue + 0.05f);
    }

    [Fact]
    public void AnUnknownFenceGetsTheUsualValues()
    {
        var unknown = Fence.Of("RidingObstacle Moon Crater 900(Clone)");
        var window = unknown.Window(Pace.Canter);

        Assert.InRange(unknown.TakeOff, -3f, -2f);
        Assert.InRange(window.Cue, window.Earliest, window.Latest);
    }
}
