using Xunit;

namespace RidingPrompts.Tests;

public sealed class JumpWindowTests
{
    [Theory]
    [InlineData("RidingObstacle Forest Water 200(Clone)")]
    [InlineData("RidingObstacle Forest Water 200 (1)")]
    public void WaterNeedsALaterKeyThanAFence(string water)
    {
        var fence = JumpWindow.For("RidingObstacle Fence Vertical 60(Clone)", Pace.Gallop);

        Assert.True(JumpWindow.For(water, Pace.Gallop).Cue > fence.Latest);
    }

    [Fact]
    public void AnUnknownObstacleGetsTheUsualWindow()
    {
        var usual = JumpWindow.For("", Pace.Canter);

        Assert.Equal(usual, JumpWindow.For("RidingObstacle Moon Crater 900(Clone)", Pace.Canter));
        Assert.InRange(usual.Cue, usual.Earliest, usual.Latest);
    }
}
