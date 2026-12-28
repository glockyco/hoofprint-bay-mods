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

    /// <summary>The metres the horse really covers.</summary>
    public float Length { get; private set; }

    /// <summary>
    /// The jumps, each with the metres the horse covers up to it and with its place on the game's
    /// progress bar, both from the start of the path.
    /// </summary>
    public List<(SidescrollerObstacle Obstacle, float Place, float OnBar)> Jumps { get; } = new();

    /// <summary>
    /// The length on the game's progress bar. The bar counts the longer way of a fork and skips ahead
    /// when the horse takes the shorter one.
    /// </summary>
    public float Span { get; private set; }

    public bool HasForks { get; private set; }

    public List<(ScaryThing Thing, float Place)> ScaryThings { get; } = new();

    /// <summary>The way this path takes at each fork, by the fork's prefab.</summary>
    public Dictionary<int, bool> Choices { get; } = new();

    /// <summary>The path to ride from a track piece on, with the better choice at each fork.</summary>
    /// <param name="made">Choices the player has already made, by the fork's prefab.</param>
    public static TrackPath Best(SidescrollerGroundElement element, in PathNeeds needs, IReadOnlyDictionary<int, bool>? made = null)
    {
        var path = new TrackPath();
        for (; element != null; element = element.nextGroundPrefab)
        {
            var fork = ForkOn(element);
            if (fork != null)
            {
                var usual = Through(element, fork.alternateIsDefault, needs, made);
                var other = Through(element, !fork.alternateIsDefault, needs, made);
                path.HasForks = true;
                var takesOther = made != null && made.TryGetValue(element.GetInstanceID(), out var choice)
                    ? choice != fork.alternateIsDefault
                    : other.AdvantageOver(usual, needs) != PathAdvantage.None;
                var best = takesOther ? other : usual;
                path.Span += Math.Max(usual.Span, other.Span) - best.Span;
                path.Append(best);
                break;
            }
            path.Add(element, alternate: false);
        }
        return path;
    }

    /// <summary>The path to ride when the horse takes one of the two ways of a fork.</summary>
    public static TrackPath Through(SidescrollerGroundElement forkElement, bool alternate, in PathNeeds needs, IReadOnlyDictionary<int, bool>? made = null)
    {
        var path = new TrackPath();
        path.Choices[forkElement.GetInstanceID()] = alternate;
        path.Add(forkElement, alternate);
        path.Append(Best(alternate ? forkElement.alternateNextGroundPrefab : forkElement.nextGroundPrefab, needs, made));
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
        foreach (var (jump, _, _) in Jumps)
        {
            if (!FenceReader.CanClear(jump, strength))
                count++;
        }
        return count;
    }

    private float Seconds(int trust)
    {
        var seconds = Length / RideRules.Speed(Pace.Canter);
        foreach (var (thing, _) in ScaryThings)
            seconds += new Scare(0f, thing.scariness, thing.thresholdOffset).Delay(trust);
        return seconds;
    }

    private void Add(SidescrollerGroundElement element, bool alternate)
    {
        foreach (var jump in element.GetComponentsInChildren<SidescrollerObstacle>(true))
        {
            if (!Contains(element, alternate, jump))
                continue;
            var place = jump.transform.position.x - element.transform.position.x;
            Jumps.Add((jump, Length + place, Span + place));
        }
        foreach (var thing in element.GetComponentsInChildren<ScaryThing>(true))
        {
            if (Contains(element, alternate, thing))
                ScaryThings.Add((thing, Length + thing.transform.position.x - element.transform.position.x));
        }
        Span += element.length;
        Length += element.length;
    }

    private void Append(TrackPath rest)
    {
        foreach (var (jump, place, onBar) in rest.Jumps)
            Jumps.Add((jump, Length + place, Span + onBar));
        foreach (var (thing, place) in rest.ScaryThings)
            ScaryThings.Add((thing, Length + place));
        foreach (var (fork, alternate) in rest.Choices)
            Choices[fork] = alternate;
        Span += rest.Span;
        Length += rest.Length;
        HasForks |= rest.HasForks;
    }
}
