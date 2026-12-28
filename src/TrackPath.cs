using System;
using System.Collections.Generic;
using UnityEngine;

namespace RidingPrompts;

/// <summary>What decides which path at a fork suits a horse.</summary>
/// <param name="InHurry">The ride has a time limit, so the faster path is better.</param>
internal readonly record struct PathNeeds(float Strength, int Trust, bool InHurry);

internal enum PathAdvantage
{
    None,
    Easier,
    Faster,
}

/// <summary>A way along track pieces, with everything the horse meets on it.</summary>
internal sealed class TrackPath
{
    /// <summary>A difference below this many seconds is not worth a hint.</summary>
    private const float WorthwhileSeconds = 0.5f;

    private float _length;

    public List<SidescrollerObstacle> Jumps { get; } = new();

    /// <summary>Where each jump stands on the game's progress bar, in metres from the start of the path.</summary>
    public List<float> Places { get; } = new();

    /// <summary>
    /// The length on the game's progress bar. The bar counts the longer way of a fork and skips ahead
    /// when the horse takes the shorter one.
    /// </summary>
    public float Span { get; private set; }

    public bool HasForks { get; private set; }

    public List<ScaryThing> ScaryThings { get; } = new();

    /// <summary>The path to ride from a track piece on, with the better choice at each fork.</summary>
    public static TrackPath Best(SidescrollerGroundElement element, in PathNeeds needs)
    {
        var path = new TrackPath();
        for (; element != null; element = element.nextGroundPrefab)
        {
            var fork = ForkOn(element);
            if (fork != null)
            {
                var usual = Through(element, fork.alternateIsDefault, needs);
                var other = Through(element, !fork.alternateIsDefault, needs);
                path.HasForks = true;
                var best = other.AdvantageOver(usual, needs) == PathAdvantage.None ? usual : other;
                path.Span += Math.Max(usual.Span, other.Span) - best.Span;
                path.Append(best);
                break;
            }
            path.Add(element, alternate: false);
        }
        return path;
    }

    /// <summary>The path to ride when the horse takes one of the two ways of a fork.</summary>
    public static TrackPath Through(SidescrollerGroundElement forkElement, bool alternate, in PathNeeds needs)
    {
        var path = new TrackPath();
        path.Add(forkElement, alternate);
        path.Append(Best(alternate ? forkElement.alternateNextGroundPrefab : forkElement.nextGroundPrefab, needs));
        return path;
    }

    public PathAdvantage AdvantageOver(TrackPath other, in PathNeeds needs)
    {
        var tooHigh = JumpsTooHigh(needs.Strength);
        var othersTooHigh = other.JumpsTooHigh(needs.Strength);
        if (tooHigh != othersTooHigh)
            return tooHigh < othersTooHigh ? PathAdvantage.Easier : PathAdvantage.None;
        return needs.InHurry && Seconds(needs.Trust) + WorthwhileSeconds < other.Seconds(needs.Trust) ? PathAdvantage.Faster : PathAdvantage.None;
    }

    /// <summary>Whether something on a track piece stands on the given way. Without a fork there is only one.</summary>
    public static bool Contains(SidescrollerGroundElement element, bool alternate, Component thing)
    {
        if (ForkOn(element) == null)
            return true;
        var position = thing.transform.position - element.transform.position;
        var usual = element.elevation.Evaluate(position.x);
        var other = element.alternateElevation.Evaluate(position.x);
        // Before the ways part they have the same elevation.
        return Math.Abs(usual - other) < 0.5f || Math.Abs(position.y - other) < Math.Abs(position.y - usual) == alternate;
    }

    private static Fork? ForkOn(SidescrollerGroundElement element) => element.GetComponentInChildren<Fork>(true);

    private int JumpsTooHigh(float strength)
    {
        var count = 0;
        foreach (var jump in Jumps)
        {
            if (!JumpLimits.CanClear(jump, strength))
                count++;
        }
        return count;
    }

    private float Seconds(int trust)
    {
        var seconds = _length / ValueLibrary.i.gaitSpeeds[(int)Gait.CANTER];
        foreach (var thing in ScaryThings)
            seconds += Fright.Delay(thing, trust);
        return seconds;
    }

    private void Add(SidescrollerGroundElement element, bool alternate)
    {
        _length += element.length;
        foreach (var jump in element.GetComponentsInChildren<SidescrollerObstacle>(true))
        {
            if (!Contains(element, alternate, jump))
                continue;
            Jumps.Add(jump);
            Places.Add(Span + jump.transform.position.x - element.transform.position.x);
        }
        foreach (var thing in element.GetComponentsInChildren<ScaryThing>(true))
        {
            if (Contains(element, alternate, thing))
                ScaryThings.Add(thing);
        }
        Span += element.length;
    }

    private void Append(TrackPath rest)
    {
        _length += rest._length;
        Jumps.AddRange(rest.Jumps);
        foreach (var place in rest.Places)
            Places.Add(Span + place);
        Span += rest.Span;
        HasForks |= rest.HasForks;
        ScaryThings.AddRange(rest.ScaryThings);
    }
}
