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
    private int _presses;
    private Guide _guide;
    private Planner _planner;
    private PaceChange? _before;
    private float _since;
    private readonly float[] _last = [float.NegativeInfinity, float.NegativeInfinity];

    public GuidedRide(Course course, Rider rider, Planner planner, int seed, float reaction = 0.35f, double overlooks = 0, RideState? from = null, float hiddenStop = 0f)
    {
        _guide = new Guide(course, rider, planner);
        _renewal = new PlanRenewal(course, rider, planner.TimeWeight, planner.IsRough);
        _planner = planner;
        Ride = new SimulatedRide(course, rider, new Random(seed), (ride, time) => Follow(course, rider, ride, time)) { Lateness = reaction, Overlooks = overlooks, HiddenStop = hiddenStop, Story = Story };
        if (from is { } start)
            Ride.Continue(new RideProgress(start, 0f, 0, 0, 0, 0));
        Ride.Finish();
    }

    public SimulatedRide Ride { get; }

    public List<string> Story { get; } = [];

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
        _wayBack.Update(ride.State, state.Pace);
        var isFutile = _unheeded.AreFutile(ride.State.Place, ride.State.Pace, time, ride.Presses > _presses);
        _presses = ride.Presses;
        if (isFutile)
            Futile++;
        var ahead = _guide.Changes(state, ride.Busy, 3f);
        if (ahead.Count > 0 && ahead[0].Pace == Pace.BackUp && _renewal.For(ride.State.Place, _wayBack.StopsAt) is { } renewed && renewed != _planner)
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
        var changeSeconds = ahead.Count > 0 ? ahead[0].Seconds : float.PositiveInfinity;
        _steady.Want(HintChoice.Choose(new Demands(false, HintKind.None, state.Pace, hint, changeSeconds, toJump, HintKind.None, 0f, ride.Busy > 0f, false)), time);
        if (_steady.At(time) is not (HintKind.Faster or HintKind.Slower or HintKind.BackUp))
            hint = null;
        if (isFutile)
            hint = null;
        Watch(ride, hint, time);
        return hint is { } now ? (now.Pace > state.Pace ? state.Pace + 1 : state.Pace - 1) : null;
    }

    private void Watch(SimulatedRide ride, PaceChange? hint, float time)
    {
        var state = ride.Soon;
        if (hint != null)
            HintSeconds += ride.Tick;
        if (_before?.Pace == hint?.Pace)
            return;
        if (_before is { } gone && !ride.IsChanging && state.Pace != gone.Pace && time - _since < 0.5f)
            Flashes++;
        Story.Add($"      {time:F1} s {state.Place:F1} m {state.Pace} {state.Strength:F1}: hint {(hint is { } h ? $"{h.Pace} in {h.Seconds:F2} s {h.Reason}" : "off")}{(ride.IsChanging ? " (key pressed)" : "")}");
        (_before, _since) = (hint, time);
        if (hint is not { } shown)
            return;
        Hints++;
        var way = shown.Pace > state.Pace ? 1 : 0;
        if (time - _last[1 - way] < 3f)
            Reversals++;
        _last[way] = time;
    }
}
