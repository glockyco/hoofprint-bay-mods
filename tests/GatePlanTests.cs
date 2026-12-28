using Xunit;

namespace RidingPrompts.Tests;

public class GatePlanTests
{
    private static readonly float[] Speeds = { -1f, 0f, 1f, 2.5f, 4.25f, 6.5f };

    // Two rounds of 50 m: trot from 10 m, canter from 30 m. The first 10 m are walked, later cantered.
    private static GatePlan Test() => new(new() { (30f, Pace.Canter), (10f, Pace.Trot) }, 50f, 2, Speeds);

    [Fact]
    public void Time_follows_the_gates_of_every_round()
    {
        var (seconds, _) = Test().From(0f, 80f, 80f, 50f, jumps: 0);

        var expected = 10f / 1f + 2 * (20f / 2.5f) + (20f + 10f + 20f) / 4.25f;
        Assert.Equal(expected, seconds, 0.01);
    }

    [Fact]
    public void Time_shrinks_to_what_is_left_during_the_ride()
    {
        var (seconds, _) = Test().From(90f, 80f, 80f, 50f, jumps: 0);

        Assert.Equal(10f / 4.25f, seconds, 0.01);
    }

    [Fact]
    public void Untrained_horse_runs_out_of_strength_on_jumps_and_canter()
    {
        var (_, weak) = Test().From(0f, 10f, 10f, 0f, jumps: 6);
        var (_, strong) = Test().From(0f, 60f, 60f, 0f, jumps: 6);

        Assert.True(weak <= 0f);
        Assert.True(strong > 30f);
    }
}
