using System;
using RidingPrompts;
using Xunit;
using Xunit.Abstractions;

/// <summary>Rides whole courses with the game's speeds, strength rates and jump costs.</summary>
public sealed class PaceModelTests(ITestOutputHelper output)
{
    private static readonly float[] Speeds = [-1f, 0f, 1f, 2.5f, 4.25f, 6.5f];

    private readonly record struct Result(bool Finished, float Time, float LowestStrength, int PaceChanges);

    private Result Ride(PaceGoal goal, float length, int jumps, float limit, float maxStrength, float endurance)
    {
        const float step = 0.05f;
        var model = new PaceModel(goal, Speeds);
        var notice = new PaceNotice();
        var (position, time, strength, lowest) = (0f, 0f, maxStrength, maxStrength);
        var pace = Pace.Walk;
        var (jumped, changes, nextChange, jumpEnds) = (0, 0, 0f, 0f);
        while (position < length && time < 600f)
        {
            var ahead = jumps - jumped;
            var state = new RideState(length - position, ahead, strength, maxStrength, endurance, limit - time, pace, 10f);
            var jumping = time < jumpEnds;
            var wanted = model.Choose(state);
            var wait = notice.SecondsUntil(wanted, pace, time, urgent: strength + 2f * PaceModel.Rate(pace, endurance) < 4f);
            if (!jumping && time >= nextChange && wait <= 0f && wanted is { } target && target != pace)
            {
                pace += Math.Sign(target - pace);
                changes++;
                nextChange = time + 0.4f;
            }
            if (!jumping && ahead > 0 && position >= (jumped + 1) * length / (jumps + 1))
            {
                jumped++;
                strength -= PaceModel.JumpCost;
                jumpEnds = time + 0.8f;
                jumping = true;
            }
            strength = Math.Min(maxStrength, strength + PaceModel.Rate(pace, endurance) * step);
            lowest = Math.Min(lowest, strength);
            if (strength <= 0f)
                return new Result(false, time, 0f, changes);
            position += (jumping ? 5f : Speeds[(int)pace]) * step;
            time += step;
        }
        var result = new Result(position >= length, time, lowest, changes);
        output.WriteLine($"{goal} length={length} jumps={jumps} limit={limit} strength={maxStrength} endurance={endurance}: {result}");
        return result;
    }

    [Theory]
    [InlineData(15, 10)]
    [InlineData(20, 10)]
    [InlineData(45, 35)]
    [InlineData(60, 40)]
    [InlineData(95, 95)]
    public void Never_runs_out_of_strength(float strength, float endurance)
    {
        foreach (var goal in Enum.GetValues<PaceGoal>())
        foreach (var (length, jumps, limit) in new[] { (150f, 10, 44f), (270f, 27, 64f), (400f, 20, 100f) })
            Assert.True(Ride(goal, length, jumps, limit, strength, endurance).Finished);
    }

    [Theory]
    [InlineData(20, 10)]
    [InlineData(45, 35)]
    [InlineData(60, 40)]
    public void Competition_plan_beats_a_steady_trot_and_matches_the_forecast(float strength, float endurance)
    {
        var ride = Ride(PaceGoal.Fastest, 200f, 10, 0f, strength, endurance);
        var start = new RideState(200f, 10, strength, strength, endurance, 0f, Pace.Walk, 10f);
        var forecast = new PaceModel(PaceGoal.Fastest, Speeds).FastestTime(start);
        output.WriteLine($"forecast={forecast}");
        Assert.True(ride.Time < 8f + 160f / 2.5f);
        Assert.InRange(ride.Time, forecast * 0.85f, forecast * 1.15f);
        Assert.True(ride.PaceChanges <= 12);
    }

    [Fact]
    public void Training_stays_within_the_limit_without_needless_pace_changes()
    {
        var ride = Ride(PaceGoal.WithinLimit, 150f, 10, 44f, 60f, 40f);
        Assert.True(ride.Time <= 44f);
        Assert.InRange(ride.PaceChanges, 1, 8);
    }

    [Theory]
    [InlineData(60, 4, 0, 2)]
    [InlineData(150, 8, 0, 4)]
    [InlineData(90, 4, 2, 4)]
    public void Jump_cost_follows_the_games_formula(int height, int airtime, int extra, int cost) =>
        Assert.Equal(cost, PaceModel.CostOfJump(height, airtime, extra));

    [Theory]
    [InlineData(40f, 0f, 5, 5, false)] // gallop as planned
    [InlineData(40f, 0f, 5, -1, false)] // gallop, and the plan leaves the pace open
    [InlineData(60f, 20f, 5, 4, false)] // faster than planned, but the strength lasts
    [InlineData(14f, 0f, 5, 4, true)] // faster than planned, and the strength runs out
    [InlineData(0f, 0f, 2, 2, true)] // nothing left
    public void Warns_only_when_slowing_down_is_needed(float strength, float atFinish, int current, int wanted, bool expected) =>
        Assert.Equal(expected, PaceModel.MustSlowDown(strength, atFinish, (Pace)current, wanted < 0 ? null : (Pace)wanted));

    /// <summary>A rider ignores the hints and gallops on until the warning, then follows the plan.</summary>
    [Theory]
    [InlineData(false, 12, 35, 5)]
    [InlineData(true, 12, 35, 5)]
    [InlineData(false, 0, 60, 10)]
    public void Warning_comes_early_enough_to_reach_the_finish(bool competition, int jumps, float maxStrength, float endurance)
    {
        var goal = competition ? PaceGoal.Fastest : PaceGoal.Free;
        const float length = 255f;
        const float step = 0.05f;
        var model = new PaceModel(goal, Speeds);
        var (position, strength, warnedAt, jumped) = (0f, maxStrength, 0f, 0);
        var pace = Pace.Gallop;
        while (position < length && strength > 0f)
        {
            if (jumped < jumps && position >= (jumped + 1) * length / (jumps + 1))
            {
                jumped++;
                strength -= PaceModel.JumpCost;
            }
            var state = new RideState(length - position, jumps - jumped, strength, maxStrength, endurance, 0f, pace, 10f);
            var wanted = model.Choose(state);
            if (warnedAt == 0f && PaceModel.MustSlowDown(strength, model.StrengthAtFinish(state), pace, wanted))
            {
                warnedAt = strength;
                output.WriteLine($"warned at strength {strength:F1} after {position:F0} m");
            }
            if (warnedAt > 0f && wanted is { } target)
                pace = target;
            strength = Math.Min(maxStrength, strength + PaceModel.Rate(pace, endurance) * step);
            position += Speeds[(int)pace] * step;
        }
        output.WriteLine($"{goal} {maxStrength}/{endurance} ended after {position:F0} m with strength {strength:F1}");
        Assert.True(warnedAt >= 11f);
        Assert.True(position >= length);
    }

    [Fact]
    public void A_rested_horse_need_not_walk_on()
    {
        var model = new PaceModel(PaceGoal.Free, Speeds);
        Assert.Equal(Pace.Trot, model.Choose(new RideState(100f, 3, 20f, 20f, 10f, 0f, Pace.Walk, 12f)));
    }
}
