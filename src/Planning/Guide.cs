using System;
using System.Collections.Generic;

namespace RidingPrompts;

internal enum PaceReason
{
    SaveTime,
    SaveStrength,
    ForJump,
    ForGate,
    RestBeforeJump,
    MakeRoom,
    SetOff,
}

/// <summary>A change of pace that the plan has in store.</summary>
/// <param name="Seconds">Time until the key is due.</param>
/// <param name="Pace">The pace after all steps in the same direction.</param>
internal readonly record struct PaceChange(float Seconds, Pace Pace, PaceReason Reason);

/// <summary>
/// Follows the plan from where the horse is now. The strip shows the changes it finds, and the large
/// hint shows the first of them once it is close.
/// </summary>
internal sealed class Guide
{
    private const float Tick = 0.05f;

    /// <summary>Two steps closer together than this are one change for the rider.</summary>
    private const float OneChange = 0.7f;

    /// <summary>The large hint appears this long before its key is due.</summary>
    private const float LeadSeconds = 1f;

    /// <summary>A hint that is on the screen stays until following it costs this much more than the best plan.</summary>
    private const float Patience = 2f;

    private readonly Course _course;
    private readonly Rider _rider;
    private readonly Planner _planner;
    private PaceChange? _shown;

    public Guide(Course course, Rider rider, Planner planner)
    {
        _course = course;
        _rider = rider;
        _planner = planner;
    }

    /// <summary>The change to show as the large hint now, or null.</summary>
    /// <param name="busySeconds">How long the horse cannot change its pace, because it jumps.</param>
    /// <param name="ahead">The changes from Changes for the same state.</param>
    public PaceChange? Hint(in RideState state, float busySeconds, IReadOnlyList<PaceChange> ahead)
    {
        if (_shown is { } shown)
        {
            var faster = shown.Pace > state.Pace;
            var isDone = shown.Pace == state.Pace;
            var isWrong = busySeconds <= 0f && !isDone && _planner.Regret(state, faster) > Patience;
            if (isDone || isWrong)
                _shown = null;
            else if (ahead.Count > 0 && ahead[0].Pace > state.Pace == faster)
                _shown = shown with { Seconds = ahead[0].Seconds, Pace = Nearer(shown.Pace, ahead[0].Pace, faster) };
            else
                _shown = shown with { Seconds = Math.Max(0f, shown.Seconds - Tick) };
        }
        if (_shown == null && ahead.Count > 0 && ahead[0].Seconds <= LeadSeconds)
            _shown = ahead[0];
        return _shown;
    }

    /// <summary>
    /// A hint keeps the pace it has named, so that its words stand still. Only when that would now go too
    /// far does it name the nearer one.
    /// </summary>
    private static Pace Nearer(Pace a, Pace b, bool faster) => (Pace)(faster ? Math.Min((int)a, (int)b) : Math.Max((int)a, (int)b));

    /// <summary>The changes of pace in the next seconds if the rider follows the plan.</summary>
    public List<PaceChange> Changes(RideState state, float busySeconds, float horizon)
    {
        var changes = new List<PaceChange>();
        var next = _course.NextJump(state.Place);
        var changing = 0f;
        var target = state.Pace;
        var (lastStep, wasFaster) = (float.NegativeInfinity, false);
        for (var time = 0f; time < horizon && state.Place < _course.Length && state.Strength > 0f; time += Tick)
        {
            busySeconds -= Tick;
            if (changing > 0f)
            {
                changing -= Tick;
                if (changing <= 0f)
                    state = state with { Pace = target };
            }
            else if (busySeconds <= 0f && _planner.Advise(state) is { } wanted)
            {
                target = wanted;
                changing = Planner.SecondsPerChange(_rider.Trust);
                var isFaster = wanted > state.Pace;
                // Backing up is an action of its own, not a slower pace.
                if (isFaster == wasFaster && wanted != Pace.BackUp && time - lastStep < changing + OneChange)
                    changes[^1] = changes[^1] with { Pace = wanted };
                else
                    changes.Add(new PaceChange(time, wanted, PaceReason.SaveTime));
                changes[^1] = changes[^1] with { Reason = ReasonFor(state, changes[^1].Pace, next) };
                (lastStep, wasFaster) = (time, isFaster);
            }

            var isFlying = busySeconds > 0f;
            var speed = isFlying ? RideRules.FlightSpeed(state.Pace) : RideRules.Speed(state.Pace);
            var strength = Math.Min(_rider.MaxStrength, state.Strength + RideRules.Rate(state.Pace, _rider.Endurance) * Tick);
            state = new RideState(Math.Max(0f, state.Place + speed * Tick), state.Pace, strength);
            if (state.Pace >= Pace.Walk && next < _course.Jumps.Count && state.Place >= _course.Jumps[next].TakeOffAt(state.Pace))
            {
                var jump = _course.Jumps[next++];
                state = state with { Strength = state.Strength - jump.Cost(state.Pace, state.Strength) };
                busySeconds = RideRules.ClearSeconds(jump.Airtime);
            }
        }
        return changes;
    }

    private PaceReason ReasonFor(in RideState state, Pace wanted, int next)
    {
        var hasJump = next < _course.Jumps.Count;
        if (wanted == Pace.BackUp)
            return PaceReason.MakeRoom;
        if (wanted == Pace.Stand)
            return hasJump ? PaceReason.RestBeforeJump : PaceReason.SaveStrength;
        if (_course.Goal == PaceGoal.Free && wanted > state.Pace && state.Pace <= Pace.Walk && !NeedsPace(state, wanted, next))
            return PaceReason.SetOff;
        foreach (var gate in _course.Gates)
        {
            if (gate.Pace == wanted && gate.Place > state.Place - 1f && gate.Place < state.Place + 15f)
                return PaceReason.ForGate;
        }
        if (NeedsPace(state, wanted, next))
            return PaceReason.ForJump;
        if (wanted < state.Pace)
            return PaceReason.SaveStrength;
        return state.Pace <= Pace.Stand || _course.Goal == PaceGoal.Free ? PaceReason.SetOff : PaceReason.SaveTime;
    }

    /// <summary>Whether one of the next jumps needs the wanted pace and does not go at the present one.</summary>
    private bool NeedsPace(in RideState state, Pace wanted, int next)
    {
        const float ahead = 40f;
        for (var i = next; i < _course.Jumps.Count && _course.Jumps[i].Place < state.Place + ahead; i++)
        {
            var jump = _course.Jumps[i];
            if (float.IsPositiveInfinity(jump.StrengthNeeded(state.Pace)))
                return !float.IsPositiveInfinity(jump.StrengthNeeded(wanted));
        }
        return false;
    }
}
