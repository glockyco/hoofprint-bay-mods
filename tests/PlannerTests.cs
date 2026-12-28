using System;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace RidingPrompts.Tests;

public sealed class PlannerTests(ITestOutputHelper output)
{
    private const int Any = 0b111000, Canter = 0b10000, Gallop = 0b100000;

    private static Jump Fence(float place, int height, int airtime, int suited, float takeOff = -2.3f) =>
        new(place, height, airtime, 0, suited, takeOff, takeOff - 0.5f, -1.2f);

    /// <summary>Places from a recorded ride on the fourth forest trail.</summary>
    internal static readonly Course Trail4 = new(
        220f,
        PaceGoal.Free,
        0f,
        [
            Fence(14f, 60, 4, Any), Fence(45f, 60, 4, Any), Fence(57f, 90, 4, Canter), Fence(85f, 90, 4, Gallop, -1.9f),
            Fence(105f, 120, 4, Canter), Fence(113f, 90, 6, Canter), Fence(146f, 90, 4, Gallop, -1.9f), Fence(164f, 90, 6, Gallop, -2f),
            Fence(188f, 60, 4, Any), Fence(203f, 60, 4, Any), Fence(211f, 90, 4, Any), Fence(218f, 120, 6, Canter),
        ],
        [],
        []
    );

    [Theory]
    [InlineData(20, 10, 40, 0f)]
    [InlineData(20, 10, 60, 0f)]
    [InlineData(35, 5, 25, 0f)]
    [InlineData(80, 60, 60, 0f)]
    [InlineData(80, 60, 60, 1f)]
    [InlineData(20, 10, 40, 1f)]
    public void Trail(float strength, float endurance, float trust, float timeWeight)
    {
        var rider = new Rider(strength, endurance, trust);
        var watch = Stopwatch.StartNew();
        var planner = new Planner(Trail4, rider, timeWeight);
        var solve = watch.Elapsed.TotalMilliseconds;
        for (var seed = 0; seed < 3; seed++)
        {
            var guided = new GuidedRide(Trail4, rider, planner, seed);
            var ride = guided.Ride;
            output.WriteLine($"RIDE {strength}/{endurance}/{trust} w={timeWeight}: solve {solve:F0} ms, {(ride.Succeeded ? "ok" : "FAILED")} {ride.Seconds:F0} s, knocks {ride.Knocks}, refusals {ride.Refusals}, falls {ride.Falls}, hints {guided.Hints}, flashes {guided.Flashes}, reversals {guided.Reversals}, visible {guided.HintSeconds / ride.Seconds:P0}");
            if (seed == 0)
                foreach (var line in guided.Story)
                    output.WriteLine("  " + line);
        }
        watch.Restart();
        var outlook = RideForecast.Of(Trail4, rider, planner, 0f);
        output.WriteLine($"RIDE   {outlook} in {watch.Elapsed.TotalMilliseconds:F0} ms");
    }
}

public sealed class PreparationSpeed(ITestOutputHelper output)
{
    [Fact]
    public void Lists()
    {
        var rider = new Rider(80, 60, 60);
        for (var i = 0; i < 4; i++)
        {
            var watch = Stopwatch.StartNew();
            var rough = Preparation.For(PlannerTests.Trail4, rider, 0f, isRough: true);
            var a = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            var fine = Preparation.For(PlannerTests.Trail4, rider, 0f);
            output.WriteLine($"RIDE rough {a:F0} ms {rough.Outlook}\nRIDE fine {watch.Elapsed.TotalMilliseconds:F0} ms {fine.Outlook}");
        }
    }
}
