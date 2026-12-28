using System;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class JumpMapTests
{
    [Fact]
    public void OnlyTheJumpsAheadCountNearestFirst()
    {
        var map = new JumpMap(new[] { 60f, 20f, 160f, 120f, 260f, 220f }, hasForks: false);

        Assert.Equal(new[] { 120f, 160f, 220f, 260f }, map.Ahead(70f, Array.Empty<float>(), 0f));
    }

    [Fact]
    public void AJumpThatStandsWhereItWasPlannedCountsOnce()
    {
        var map = new JumpMap(new[] { 20f, 120f }, hasForks: false);

        Assert.Equal(new[] { 20.3f, 120f }, map.Ahead(0f, new[] { 20.3f }, 50f));
    }

    [Fact]
    public void AfterAForkOnlyTheJumpsOnTheChosenPathCount()
    {
        var map = new JumpMap(new[] { 20f, 30f, 80f }, hasForks: true);

        Assert.Equal(new[] { 25f, 80f }, map.Ahead(10f, new[] { 25f }, 50f));
    }
}
