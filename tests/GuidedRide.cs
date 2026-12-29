using System;
using System.Collections.Generic;

namespace RidingPrompts.Tests;

/// <summary>A simulated ride that follows the large hint, and how that hint behaved on the screen.</summary>
internal sealed class GuidedRide
{
    private readonly SteadyChoice _steady = new();
    private readonly PlanRenewal _renewal;
    private readonly WayBack _wayBack = new();
    private readonly UnheededHints _unheeded = new();
    private Preparation? _plan;
    private float _nextCheck = 3f;
    private int _presses;
    private Guide _guide;
    private Planner _planner;
    private (HintKind Kind, Pace Pace)? _before;
    private int _pressesBefore;
    private float _since;
    private float _farthest = -1f;
    private float _stall;
    private readonly float[] _last = [float.NegativeInfinity, float.NegativeInfinity];

    public GuidedRide(Course course, Rider rider, Planner planner, int seed, float reaction = 0.35f, double overlooks = 0, RideState? from = null, float hiddenStop = 0f, Preparation? plan = null)
    {
        _plan = plan;
        _guide = new Guide(course, rider, planner);
        _renewal = new PlanRenewal(course, rider, planner.TimeWeight, planner.IsRough);
        _planner = planner;
        Ride = new SimulatedRide(course, rider, new Random(seed), (ride, time) => Follow(course, rider, ride, time)) { HeedsWarnings = true, Lateness = reaction, Overlooks = overlooks, HiddenStop = hiddenStop, Story = Story };
        if (from is { } start)
            Ride.Continue(new RideProgress(start, 0f, 0, 0, 0, 0));
        Ride.Finish();
    }

    public SimulatedRide Ride { get; }

    public List<string> Story { get; } = [];

    /// <summary>The longest time without getting on, not counting the time in which the plan lets the horse rest.</summary>
    public float LongestStall { get; private set; }

    public int Hints { get; private set; }

    /// <summary>The steps of the ride without hints, because following them did not help.</summary>
    public int Futile { get; private set; }

    /// <summary>Hints that vanished before anyone could read them, without the rider following them.</summary>
    public int Flashes { get; private set; }

    /// <summary>Hints that soon followed one in the other direction.</summary>
    public int Reversals { get; private set; }

    public float HintSeconds { get; private set; }

    /// <summary>The next step as soon as the hint for it is on the screen.</summary>
    private Pace? Follow(Course course, Rider rider, SimulatedRide ride, float time)
    {
        var state = ride.Soon;
        _stall = ride.State.Place > _farthest + 0.5f ? 0f : ride.State.Pace == Pace.Stand && _before == null ? _stall : _stall + ride.Tick;
        LongestStall = Math.Max(LongestStall, _stall);
        _farthest = _stall == 0f ? ride.State.Place : _farthest;
        _wayBack.Update(ride.State, state.Pace);
        var isFutile = _unheeded.AreFutile(ride.State.Place, ride.State.Pace, time, ride.Presses > _presses);
        _presses = ride.Presses;
        if (isFutile)
            Futile++;
        KeepUpWithTheLimit(course, rider, ride, time);
        var ahead = _guide.Changes(state, ride.Busy, 3f);
        if (ahead.Count > 0 && ahead[0].Pace == Pace.BackUp && _renewal.For(_wayBack.StopsAt) is { } renewed && renewed != _planner)
        {
            _planner = renewed;
            _guide = new Guide(renewed.Course, rider, renewed);
            ahead = _guide.Changes(state, ride.Busy, 3f);
        }
        var hint = _guide.Hint(state, ride.Busy, ahead);
        var next = course.NextJump(state.Place + (ride.Busy > 0f ? 2f : 0f));
        var toJump = next < course.Jumps.Count && state.Pace >= Pace.Walk
            ? (course.Jumps[next].TakeOffAt(state.Pace) - state.Place) / RideRules.Speed(state.Pace)
            : float.PositiveInfinity;
        var own = ride.Announced;
        if (hint is { } wish && own?.ComesFirst(_planner.Course, rider, state, ride.Busy, wish.Pace) == true)
            hint = null;
        var changeSeconds = ahead.Count > 0 && own?.ComesFirst(_planner.Course, rider, state, ride.Busy, ahead[0].Pace) != true ? ahead[0].Seconds : float.PositiveInfinity;
        var keep = own?.Answer(_planner.Course, rider, _planner, state, ride.Busy, _steady.At(time, toJump) is HintKind.KeepWithFaster or HintKind.KeepWithSlower) ?? HintKind.None;
        var demands = new Demands(false, HintKind.None, state.Pace, hint, changeSeconds, toJump, keep, own?.Seconds ?? float.PositiveInfinity, ride.Busy > 0f, false);
        _steady.Want(HintChoice.Choose(demands), time);
        var kind = _steady.At(time, toJump);
        if (isFutile && kind is HintKind.Faster or HintKind.Slower or HintKind.BackUp)
            kind = HintKind.None;
        Pace? wanted = kind switch
        {
            HintKind.Faster or HintKind.KeepWithFaster => state.Pace + 1,
            HintKind.Slower or HintKind.BackUp or HintKind.KeepWithSlower => state.Pace - 1,
            _ => null,
        };
        Watch(ride, wanted == null ? null : (kind, kind is HintKind.KeepWithFaster or HintKind.KeepWithSlower ? state.Pace : hint!.Value.Pace), time);
        return wanted;
    }

    /// <summary>Makes a faster plan when the time gets short, as the mod does.</summary>
    private void KeepUpWithTheLimit(Course course, Rider rider, SimulatedRide ride, float time)
    {
        if (_plan == null || time < _nextCheck)
            return;
        _nextCheck = time + 3f;
        var progress = new RideProgress(ride.State, ride.Seconds, ride.Knocks, ride.Refusals, ride.Falls, ride.MissedGates);
        _plan = _plan.Continue(0f, progress);
        if (!_plan.NeedsMoreHaste)
            return;
        _plan = Preparation.For(course, rider, 0f, progress);
        _planner = _plan.Planner;
        _guide = new Guide(course, rider, _planner);
    }

    private void Watch(SimulatedRide ride, (HintKind Kind, Pace Pace)? hint, float time)
    {
        var state = ride.Soon;
        if (hint != null)
            HintSeconds += ride.Tick;
        if (_before == hint)
            return;
        if (_before is { } gone && ride.Presses == _pressesBefore && time - _since < 0.5f)
        {
            Flashes++;
            Story.Add($"      FLASH {gone.Kind} {time - _since:F2} s");
        }
        Story.Add($"      {time:F1} s {state.Place:F1} m {state.Pace} {state.Strength:F1}: hint {(hint is { } h ? $"{h.Kind} {h.Pace}" : "off")}{(ride.Announced is { } own ? $", own {(own.IsFaster ? "faster" : "slower")} in {own.Seconds:F2} s" : "")}");
        (_before, _since, _pressesBefore) = (hint, time, ride.Presses);
        if (hint is not { } shown)
            return;
        Hints++;
        if (shown.Kind is HintKind.KeepWithFaster or HintKind.KeepWithSlower)
            return;
        var way = shown.Pace > state.Pace ? 1 : 0;
        if (time - _last[1 - way] < 3f)
            Reversals++;
        _last[way] = time;
    }
}
