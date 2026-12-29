using System;

namespace RidingPrompts;

/// <summary>
/// A change of pace that the horse has announced. The key in the other direction stops it, even in the
/// air, but only until it is due.
/// </summary>
/// <param name="Seconds">
/// Until it is due. It stays announced below zero, because a horse that is jumping changes its pace only
/// after the landing.
/// </param>
internal readonly record struct OwnChange(bool IsFaster, float Seconds)
{
    /// <summary>The game announces it this long before.</summary>
    public const float WarningSeconds = 2f;

    /// <summary>It is worth stopping when it costs this many seconds.</summary>
    private const float WorthStopping = 2f;

    /// <summary>In less time than this nobody notices a hint and presses its key.</summary>
    private const float TimeForKey = 0.5f;

    /// <summary>
    /// Whether the horse gets to the pace in time without a key. A press would not take the announcement
    /// back, so the horse would make two steps. Where the next jump, gate or scary thing comes before that,
    /// the key is needed all the same.
    /// </summary>
    public bool Reaches(Course course, Rider rider, in RideState state, float busySeconds, Pace wanted)
    {
        if (Seconds <= 0f || (int)wanted - (int)state.Pace != (IsFaster ? 1 : -1))
            return false;
        var place = state.Place + RideRules.FlightSpeed(state.Pace) * busySeconds;
        var then = place + RideRules.Speed(state.Pace) * Math.Max(0f, Seconds - busySeconds);
        var next = course.NextJump(place);
        if (wanted >= Pace.Walk && next < course.Jumps.Count && then >= course.Jumps[next].TakeOffAt(wanted))
            return false;
        foreach (var gate in course.Gates)
        {
            if (gate.Place >= place && gate.Place <= then)
                return false;
        }
        foreach (var scare in course.Scares)
        {
            if (scare.NoticedFrom(rider.Trust) >= place && scare.NoticedFrom(rider.Trust) <= then)
                return false;
        }
        return true;
    }

    /// <summary>
    /// The pace that is left after the change once it is due. A horse that was in the air then makes it
    /// after the landing, even if the rider has asked for another pace in the meantime.
    /// </summary>
    public Pace After(Pace pace, Pace fastest) =>
        Seconds > 0f ? pace : (Pace)Math.Clamp((int)pace + (IsFaster ? 1 : -1), (int)Pace.BackUp, (int)fastest);

    /// <summary>The key that stops the change, or none if the change does little harm.</summary>
    /// <param name="busySeconds">How long the horse is still in the air.</param>
    public HintKind Answer(Course course, Rider rider, Planner planner, in RideState state, float busySeconds)
    {
        if (Seconds < TimeForKey || (IsFaster ? state.Pace >= course.Fastest : state.Pace <= Pace.BackUp))
            return HintKind.None;
        // Near something scary every key for more speed adds stress, and a horse with too much of it runs away.
        if (!IsFaster && IsNearScare(course, rider, state.Place))
            return HintKind.None;
        // What counts is where the horse will be then, because close to a jump the wrong pace costs most.
        var before = StateThen(course, rider, state, busySeconds);
        var after = before with { Pace = IsFaster ? state.Pace + 1 : state.Pace - 1 };
        if (planner.Cost(after) < planner.Cost(before) + WorthStopping)
            return HintKind.None;
        return IsFaster ? HintKind.KeepWithSlower : HintKind.KeepWithFaster;
    }

    private static bool IsNearScare(Course course, Rider rider, float place)
    {
        foreach (var scare in course.Scares)
        {
            if (place >= scare.NoticedFrom(rider.Trust) && place < scare.Place)
                return true;
        }
        return false;
    }

    /// <summary>The horse at the moment of the change, if it goes on as it does now.</summary>
    private RideState StateThen(Course course, Rider rider, in RideState state, float busySeconds)
    {
        var (place, strength, seconds) = (state.Place, state.Strength, Seconds);
        var next = course.NextJump(place);
        if (busySeconds > 0f)
        {
            place += RideRules.FlightSpeed(state.Pace) * busySeconds;
            seconds = Math.Max(0f, seconds - busySeconds);
            next = course.NextJump(place);
        }
        if (state.Pace >= Pace.Walk && next < course.Jumps.Count)
        {
            var jump = course.Jumps[next];
            var toTakeOff = (jump.TakeOffAt(state.Pace) - place) / RideRules.Speed(state.Pace);
            if (toTakeOff >= 0f && toTakeOff <= seconds)
            {
                var flight = RideRules.ReadySeconds(jump.Airtime, rider.Trust);
                strength -= jump.Cost(state.Pace, strength);
                place = jump.TakeOffAt(state.Pace) + RideRules.FlightSpeed(state.Pace) * flight;
                seconds = Math.Max(0f, seconds - toTakeOff - flight);
            }
        }
        place = Math.Clamp(place + RideRules.Speed(state.Pace) * seconds, 0f, course.Length);
        strength += RideRules.Rate(state.Pace, rider.Endurance) * Math.Max(Seconds, busySeconds);
        return new RideState(place, state.Pace, Math.Clamp(strength, 0.1f, rider.MaxStrength));
    }
}
