using System;
using System.Collections.Generic;

namespace RidingPrompts.Tests;

/// <summary>A simulated ride that follows the large hint, and how that hint behaved on the screen.</summary>
internal sealed class GuidedRide
{
    private readonly SteadyChoice _steady = new();
    private PaceChange? _before;
    private float _since;
    private readonly float[] _last = [float.NegativeInfinity, float.NegativeInfinity];

    public GuidedRide(Course course, Rider rider, Planner planner, int seed, float reaction = 0.35f, double overlooks = 0)
    {
        var guide = new Guide(course, rider, planner);
        Ride = new SimulatedRide(course, rider, new Random(seed), (ride, time) => Follow(course, guide, ride, time)) { Lateness = reaction, Overlooks = overlooks, Story = Story };
        Ride.Finish();
    }

    public SimulatedRide Ride { get; }

    public List<string> Story { get; } = [];

    public int Hints { get; private set; }

    /// <summary>Hints that vanished before anyone could read them, without the rider following them.</summary>
    public int Flashes { get; private set; }

    /// <summary>Hints that soon followed one in the other direction.</summary>
    public int Reversals { get; private set; }

    public float HintSeconds { get; private set; }

    /// <summary>The next step as soon as the hint for it is on the screen.</summary>
    private Pace? Follow(Course course, Guide guide, SimulatedRide ride, float time)
    {
        var state = ride.State;
        var ahead = guide.Changes(state, ride.Busy, 3f);
        var hint = guide.Hint(state, ride.Busy, ahead);
        if (ride.IsChanging && hint is { } last && Math.Abs(last.Pace - state.Pace) <= 1)
            hint = null;
        var next = course.NextJump(state.Place + (ride.Busy > 0f ? 2f : 0f));
        var toJump = next < course.Jumps.Count && state.Pace >= Pace.Walk
            ? (course.Jumps[next].TakeOffAt(state.Pace) - state.Place) / RideRules.Speed(state.Pace)
            : float.PositiveInfinity;
        var changeSeconds = ahead.Count > 0 ? ahead[0].Seconds : float.PositiveInfinity;
        _steady.Want(HintChoice.Choose(new Demands(false, HintKind.None, state.Pace, hint, changeSeconds, toJump, HintKind.None, ride.Busy > 0f, false)), time);
        if (_steady.At(time) is not (HintKind.Faster or HintKind.Slower or HintKind.BackUp))
            hint = null;
        Watch(ride, hint, time);
        return hint is { } now ? (now.Pace > state.Pace ? state.Pace + 1 : state.Pace - 1) : null;
    }

    private void Watch(SimulatedRide ride, PaceChange? hint, float time)
    {
        var state = ride.State;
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
