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
    ForScare,
    SetOff,
}

/// <summary>A change of pace that the plan has in store.</summary>
/// <param name="Seconds">Time until the key is due.</param>
/// <param name="Pace">The pace after all steps in the same direction.</param>
/// <param name="From">Where and how the horse is when the key is due.</param>
internal readonly record struct PaceChange(float Seconds, Pace Pace, PaceReason Reason, RideState From);

/// <summary>
/// Follows the plan from where the horse is now. The strip shows the changes it finds, and the large
/// hint shows the first of them once it is close.
/// </summary>
internal sealed class Guide
{
    private const float Tick = 0.05f;

    /// <summary>Two steps closer together than this are one change for the rider.</summary>
    private const float OneChange = 0.7f;

    /// <summary>
    /// The large hint means "press now", so it leads only by the time it takes to appear and to be read.
    /// What comes later is on the strip.
    /// </summary>
    private const float LeadSeconds = SteadyChoice.Seconds + 0.3f;

    /// <summary>A hint that is on the screen stays until following it costs this much more than the best plan.</summary>
    private const float Patience = 2f;

    /// <summary>Losing this much without the change makes even a rushed hint worth showing.</summary>
    private const float Vital = 5f;

    /// <summary>How late a slow and a quick rider press the key.</summary>
    private const float SlowRider = 0.5f;
    private const float QuickRider = 0.35f;

    private readonly Course _course;
    private readonly Rider _rider;
    private readonly Planner _planner;
    private PaceChange? _shown;
    private Pace _shownAt;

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
                _shown = shown with
                {
                    // Another moment may be just as good later, but the hint is already there.
                    Seconds = ahead[0].Seconds <= shown.Seconds ? ahead[0].Seconds : 0f,
                    // Its words stand still until the horse has taken a step.
                    Pace = state.Pace != _shownAt ? Nearer(shown.Pace, ahead[0].Pace, faster) : shown.Pace,
                };
            else
                _shown = shown with { Seconds = 0f };
            _shownAt = state.Pace;
        }
        if (_shown == null && ahead.Count > 0 && ahead[0].Seconds <= LeadSeconds && IsWorthShowing(ahead[0]))
            (_shown, _shownAt) = (ahead[0], state.Pace);
        return _shown;
    }

    /// <summary>
    /// Whether a rider who is a little late still gains from the change, or would lose much without it. A
    /// small gain that is gone before anyone can react is not worth a hint, and neither is a large one that
    /// even a quick rider misses.
    /// </summary>
    private bool IsWorthShowing(in PaceChange change)
    {
        var late = After(change.From, SlowRider);
        // Behind something scary the horse hurries away by itself.
        if (change.Pace > change.From.Pace && late.Pace > change.From.Pace)
            return false;
        if (Regret(late, change) <= Patience)
            return true;
        return _planner.Cost(late) > _planner.Cost(change.From) + Vital && Regret(After(change.From, QuickRider), change) <= Patience;
    }

    private float Regret(in RideState state, in PaceChange change) => _planner.Regret(state, change.Pace > change.From.Pace);

    /// <summary>The horse a little later if nobody presses a key, but still in front of the next jump.</summary>
    private RideState After(in RideState from, float seconds)
    {
        var place = Math.Max(0f, from.Place + RideRules.Speed(from.Pace) * seconds);
        var next = _course.NextJump(from.Place);
        if (from.Pace >= Pace.Walk && next < _course.Jumps.Count)
            place = Math.Min(place, _course.Jumps[next].TakeOffAt(from.Pace) - 0.1f);
        var strength = Math.Clamp(from.Strength + RideRules.Rate(from.Pace, _rider.Endurance) * seconds, 0.1f, _rider.MaxStrength);
        return new RideState(place, _course.PaceAfterScares(from.Place, place, from.Pace, _rider.Trust) ?? Pace.Stand, strength);
    }

    /// <summary>How long the plan lets a standing horse gather strength before it goes on, or 0.</summary>
    public float RestSeconds(in RideState state)
    {
        const float step = 0.25f;
        const float longest = 60f;
        if (state.Pace != Pace.Stand)
            return 0f;
        var rate = RideRules.Rate(Pace.Stand, _rider.Endurance);
        var seconds = 0f;
        while (seconds < longest && _planner.Advise(state with { Strength = Math.Min(_rider.MaxStrength, state.Strength + rate * seconds) }) == null)
            seconds += step;
        return seconds;
    }

    /// <summary>A hint keeps the pace it has named, unless that would now go too far.</summary>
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
                    changes.Add(new PaceChange(time, wanted, PaceReason.SaveTime, state));
                changes[^1] = changes[^1] with { Reason = ReasonFor(state, changes[^1].Pace, next) };
                (lastStep, wasFaster) = (time, isFaster);
            }

            var isFlying = busySeconds > 0f;
            var speed = isFlying ? RideRules.FlightSpeed(state.Pace) : RideRules.Speed(state.Pace);
            var strength = Math.Min(_rider.MaxStrength, state.Strength + RideRules.Rate(state.Pace, _rider.Endurance) * Tick);
            var place = Math.Max(0f, state.Place + speed * Tick);
            var pace = _course.PaceAfterScares(state.Place, place, state.Pace, _rider.Trust);
            if (pace == null)
                busySeconds = Scare.BalkSeconds;
            state = new RideState(place, pace ?? Pace.Stand, strength);
            if (state.Pace >= Pace.Walk && next < _course.Jumps.Count && state.Place >= _course.Jumps[next].TakeOffAt(state.Pace))
            {
                var jump = _course.Jumps[next++];
                if (jump.Try(state.Pace, state.Strength) is { IsClean: false, Falls: true })
                    break;
                state = state with { Strength = state.Strength - jump.Cost(state.Pace, state.Strength) };
                busySeconds = RideRules.ReadySeconds(jump.Airtime, _rider.Trust);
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
        foreach (var scare in _course.Scares)
        {
            var ahead = scare.NoticedFrom(_rider.Trust) - state.Place;
            if (wanted < state.Pace && ahead is > 0f and < 15f && scare.Meet(state.Pace, _rider.Trust) == null)
                return PaceReason.ForScare;
        }
        foreach (var gate in _course.Gates)
        {
            if (gate.Place < state.Place - 1f || gate.Pace == state.Pace)
                continue;
            // A step on the way to the pace of the gate is for the gate, too.
            if (gate.Place < state.Place + 15f && gate.Pace > state.Pace == wanted > state.Pace)
                return PaceReason.ForGate;
            break;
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
            if (jump.StrengthNeeded(state.Pace) > _rider.MaxStrength)
                return jump.StrengthNeeded(wanted) <= _rider.MaxStrength;
        }
        return false;
    }
}
