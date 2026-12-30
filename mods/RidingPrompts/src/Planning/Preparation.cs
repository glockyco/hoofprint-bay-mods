using System;

namespace RidingPrompts;

/// <summary>A plan for a ride and what to expect from it.</summary>
internal sealed record Preparation(Course Course, Rider Rider, Planner Planner, Outlook Outlook, float TimeWeight)
{
    /// <summary>Below this chance the time limit is out of reach, so the plan goes for a clean ride instead.</summary>
    private const float Hopeless = 0.1f;

    private bool _ignoresLimit;

    /// <summary>
    /// How much a second may count. A ride with a time limit gets the calmest plan that arrives with
    /// time to spare, because arriving earlier gains nothing.
    /// </summary>
    private static readonly float[] WeightsWithinLimit = { 0.1f, 0.4f, 1f, 3f, 8f, Reckless };
    private const float ShareOfLimit = 0.93f;

    /// <summary>
    /// From above this weight on, the plan knocks a fence down to save time, which the game forgives
    /// three times. That has to gain a better chance.
    /// </summary>
    private const float Careful = 3f;
    private const float Reckless = 20f;
    private const float WorthTheMistakes = 0.2f;

    /// <param name="injuryChance">The chance that an overworked horse gets injured on the way.</param>
    /// <param name="progress">Where the ride is, or null before the start.</param>
    /// <param name="isRough">Enough for a list.</param>
    public static Preparation For(Course course, Rider rider, float injuryChance, RideProgress? progress = null, bool isRough = false)
    {
        var weights = course.Goal switch
        {
            PaceGoal.WithinLimit => WeightsWithinLimit,
            // The score of a Caprilli test counts only the paces.
            PaceGoal.Fastest when !course.HoldsGatePace => new[] { 1f },
            // The gates set the pace, so time only keeps the horse from changing sooner than it has to.
            PaceGoal.Free when course.Gates.Count > 0 && !course.HoldsGatePace => new[] { 0.1f },
            _ => new[] { 0f },
        };
        Preparation? best = null;
        foreach (var weight in weights)
        {
            var planner = new Planner(course, rider, weight, isRough);
            var outlook = RideForecast.Of(course, rider, planner, injuryChance, progress);
            if (best == null || outlook.FinishChance >= best.Outlook.FinishChance + (weight > Careful ? WorthTheMistakes : 0f))
                best = new Preparation(course, rider, planner, outlook, weight);
            if (outlook.Seconds < course.TimeLimit * ShareOfLimit)
                break;
        }
        if (course.Goal != PaceGoal.WithinLimit || best!.Outlook.FinishChance >= Hopeless)
            return best!;
        var clean = new Planner(course, rider, weights[0], isRough);
        return new Preparation(course, rider, clean, RideForecast.Of(course, rider, clean, injuryChance, progress), weights[0]) { _ignoresLimit = true };
    }

    /// <summary>
    /// The strength, in steps of 5, with which a horse that is otherwise the same would probably finish
    /// the course. Null when strength alone would not be enough.
    /// </summary>
    public static int? StrengthToFinish(Course course, Rider rider)
    {
        const float probably = 0.8f;
        const int step = 5;
        for (var strength = ((int)rider.MaxStrength / step + 1) * step; strength <= 100; strength += step)
        {
            if (For(course, rider with { MaxStrength = strength }, 0f, isRough: true).Outlook.FinishChance >= probably)
                return strength;
        }
        return null;
    }

    /// <summary>
    /// Whether the same horse would do clearly better on the course if it were not frightened. A horse
    /// that has to walk past something scary has no run-up for a high jump right behind it.
    /// </summary>
    public static bool NeedsConfidence(Course course, Rider rider)
    {
        const float confident = 95f;
        if (course.Scares.Count == 0 || rider.Trust >= confident)
            return false;
        var now = For(course, rider, 0f, isRough: true).Outlook;
        var then = For(course, rider with { Trust = confident }, 0f, isRough: true).Outlook;
        return then.FinishChance >= now.FinishChance + 0.2f || then.Mistakes <= now.Mistakes - 1.5f;
    }

    /// <summary>The same plan with the prospects from where the ride is now.</summary>
    public Preparation Continue(float injuryChance, in RideProgress progress) =>
        this with { Outlook = RideForecast.Of(Course, Rider, Planner, injuryChance, progress) };

    /// <summary>Whether the plan has become too slow for the time limit and a faster one is left to try.</summary>
    public bool NeedsMoreHaste =>
        !_ignoresLimit && Course.Goal == PaceGoal.WithinLimit && TimeWeight < Reckless && Outlook.Seconds > Course.TimeLimit * 0.97f;

    /// <summary>The strength left at the finish if the horse keeps its pace, or 0 when it does not last.</summary>
    public float StrengthAtFinish(in RideState state)
    {
        var pace = state.Pace < Pace.Walk ? Pace.Walk : state.Pace;
        var strength = state.Strength;
        var place = state.Place;
        for (var i = Course.NextJump(state.Place); i < Course.Jumps.Count; i++)
        {
            var jump = Course.Jumps[i];
            strength = Math.Min(Rider.MaxStrength, strength + RideRules.Rate(pace, Rider.Endurance) * Math.Max(0f, jump.Place - place) / RideRules.Speed(pace));
            strength -= jump.Cost(pace, strength);
            place = jump.Place;
        }
        strength += RideRules.Rate(pace, Rider.Endurance) * Math.Max(0f, Course.Length - place) / RideRules.Speed(pace);
        return Math.Clamp(strength, 0f, Rider.MaxStrength);
    }
}
