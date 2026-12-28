using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>What can fail a ride or cost penalties, worst first.</summary>
internal enum RideProblem
{
    None,
    TooWeak,
    TooScared,
    TooWild,
    JumpsTooHigh,
    TooSlow,
    Overworked,
    LowConfidence,
    Mistakes,
}

/// <summary>What to expect from a ride if the player follows the hints.</summary>
/// <param name="FinishChance">The share of rides that the game counts as a success.</param>
/// <param name="Seconds">The usual time of the rides that arrive, or infinity if none does.</param>
/// <param name="JumpsTooHigh">Jumps that the horse cannot clear even with full strength.</param>
/// <param name="StrengthForJumps">The strength that would clear those jumps, or 0.</param>
/// <param name="Mistakes">The knocks, falls and refusals of a usual ride.</param>
/// <param name="Problem">The main reason why the ride may fail or cost penalties.</param>
internal readonly record struct Outlook(
    float FinishChance,
    float Seconds,
    float TimeLimit,
    int JumpsTooHigh,
    int StrengthForJumps,
    float Mistakes,
    RideProblem Problem
);

/// <summary>
/// Rides the course many times with the same plan that the hints follow, on a horse with the same moods.
/// So the forecast and the hints cannot disagree.
/// </summary>
internal static class RideForecast
{
    /// <param name="injuryChance">The chance that an overworked horse gets injured on the way.</param>
    /// <param name="progress">Where the ride is, or null before the start.</param>
    public static Outlook Of(Course course, Rider rider, Planner planner, float injuryChance, RideProgress? progress = null)
    {
        const int rides = 60;
        var random = new Random(1);
        var renewal = new PlanRenewal(course, rider, planner.TimeWeight, planner.IsRough);
        var (succeeded, weak, scared, slow, refused, knocked) = (0, 0, 0, 0, 0, 0);
        var mistakes = 0;
        var times = new List<float>();
        for (var i = 0; i < rides; i++)
        {
            var plan = planner;
            var ride = new SimulatedRide(
                course,
                rider,
                random,
                (ride, _) =>
                {
                    if (ride.Busy > 0f)
                        return null;
                    var advice = plan.Advise(ride.Soon);
                    if (advice != Pace.BackUp || renewal.For(ride.State.Place) is not { } renewed || renewed == plan)
                        return advice;
                    plan = renewed;
                    return plan.Advise(ride.Soon);
                }
            )
            {
                Tick = 0.1f,
            };
            if (progress is { } begun)
                ride.Continue(begun);
            ride.Finish();
            mistakes += ride.Knocks + ride.Falls + ride.Refusals;
            if (ride.HasArrived)
                times.Add(ride.Seconds);
            if (ride.Succeeded)
                succeeded++;
            if (ride.HasBolted)
                scared++;
            else if (!ride.HasArrived)
                weak++;
            if (course.TimeLimit > 0f && ride.Seconds > course.TimeLimit)
                slow++;
            if (ride.Refusals >= RideRules.FailingRefusals)
                refused++;
            if (ride.Knocks >= RideRules.FailingKnocks || ride.Falls >= RideRules.FailingFalls)
                knocked++;
        }
        times.Sort();

        var (tooHigh, strengthForJumps) = (0, 0f);
        foreach (var jump in course.Jumps)
        {
            var needed = LeastStrength(jump);
            if (needed <= rider.MaxStrength)
                continue;
            tooHigh++;
            if (!float.IsPositiveInfinity(needed))
                strengthForJumps = Math.Max(strengthForJumps, needed);
        }
        var often = rides / 10;
        var problem =
            rider.Temper == Temper.Explosive ? RideProblem.TooWild
            : weak > often ? RideProblem.TooWeak
            : scared > often ? RideProblem.TooScared
            : tooHigh > 0 ? RideProblem.JumpsTooHigh
            : slow > often ? RideProblem.TooSlow
            : injuryChance > 0f ? RideProblem.Overworked
            : refused > often || rider.Trust < RideRules.ConfidentTrust && course.Jumps.Count > 0 ? RideProblem.LowConfidence
            : knocked > often ? RideProblem.Mistakes
            : RideProblem.None;
        return new Outlook((float)succeeded / rides * (1f - injuryChance), times.Count > 0 ? times[times.Count / 2] : float.PositiveInfinity, course.TimeLimit, tooHigh, (int)strengthForJumps, (float)mistakes / rides, problem);
    }

    /// <summary>The strength with which the jump goes at the pace that suits it best, or infinity.</summary>
    private static float LeastStrength(in Jump jump)
    {
        var least = float.PositiveInfinity;
        for (var pace = Pace.Walk; pace <= Pace.Gallop; pace++)
            least = Math.Min(least, jump.StrengthNeeded(pace));
        return least;
    }
}
