using System;
using System.Collections.Generic;

namespace RidingPrompts.Tests;

/// <summary>A simulated ride that follows the large hint, and how that hint behaved on the screen.</summary>
internal sealed class GuidedRide
{
    private PaceChange? _before;
    private float _since;
    private readonly float[] _last = [float.NegativeInfinity, float.NegativeInfinity];

    public GuidedRide(Course course, Rider rider, Planner planner, int seed, float lateness = 0.25f)
    {
        var guide = new Guide(course, rider, planner);
        Ride = new SimulatedRide(course, rider, new Random(seed), (state, time) => Follow(course, guide, state, time)) { Lateness = lateness, Story = Story };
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

    private Pace? Follow(Course course, Guide guide, in RideState state, float time)
    {
        var hint = guide.Hint(state, Ride.Busy, guide.Changes(state, Ride.Busy, 3f));
        var next = course.NextJump(state.Place + (Ride.Busy > 0f ? 2f : 0f));
        var toJump = next < course.Jumps.Count && state.Pace >= Pace.Walk
            ? (course.Jumps[next].TakeOffAt(state.Pace) - state.Place) / RideRules.Speed(state.Pace)
            : float.PositiveInfinity;
        var choice = HintChoice.Choose(new Demands(false, HintKind.None, state.Pace, hint, toJump, HintKind.None, Ride.Busy > 0f, false));
        if (choice is not (HintKind.Faster or HintKind.Slower or HintKind.BackUp))
            hint = null;
        if (Ride.IsChanging && hint is { } last && Math.Abs(last.Pace - state.Pace) <= 1)
            hint = null;
        Watch(hint, state, time);
        return hint is { Seconds: <= 0.05f } due ? (due.Pace > state.Pace ? state.Pace + 1 : state.Pace - 1) : null;
    }

    private void Watch(PaceChange? hint, in RideState state, float time)
    {
        if (hint != null)
            HintSeconds += Ride.Tick;
        if (_before?.Pace == hint?.Pace)
            return;
        if (_before is { } gone && !Ride.IsChanging && state.Pace != gone.Pace && time - _since < 0.5f)
            Flashes++;
        Story.Add($"      {time:F1} s {state.Place:F1} m {state.Pace} {state.Strength:F1}: hint {(hint is { } h ? $"{h.Pace} in {h.Seconds:F2} s {h.Reason}" : "off")}{(Ride.IsChanging ? " (key pressed)" : "")}");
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
