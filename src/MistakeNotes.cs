using System;
using System.Collections.Generic;
using UnityEngine;

namespace RidingPrompts;

/// <summary>Finds the reason for each jump that goes wrong, marks it on the track bar and lists it after the ride.</summary>
internal sealed class MistakeNotes
{
    private const float LongestJumpSeconds = 1.5f;

    private readonly Sidescroller _ride;
    private readonly TrackAhead _trackAhead;
    private readonly RideLog? _log;
    private readonly JumpTimings _timings = new();
    private readonly JumpMistakes _mistakes = new();
    private Attempt? _last;
    private float _jumpedAt = float.NegativeInfinity;
    private float _keyPressedAt = float.NegativeInfinity;
    private SidescrollerObstacle? _nextBefore;
    private int _jumpNumber;
    private float _lastPlace = float.NegativeInfinity;
    private int _failures;
    private int _refusals;

    /// <summary>The last jump the horse took, to explain it if the fence falls.</summary>
    private sealed record Attempt(SidescrollerObstacle Obstacle, int Number, float OnBar, float Offset, Pace Pace, float Strength);

    public MistakeNotes(Sidescroller ride, TrackAhead trackAhead, RideLog? log) => (_ride, _trackAhead, _log) = (ride, trackAhead, log);

    public void Update(RideWatch watch, float lengthOnBar)
    {
        if (_ride.inputRidingJump.action.WasPressedThisFrame())
            _keyPressedAt = Time.time;
        if (watch.Jumped is { } jumped)
        {
            var onBar = watch.OnBar(jumped, lengthOnBar);
            _jumpedAt = Time.time;
            _last = new Attempt(jumped, NumberOf(onBar), onBar, watch.JumpedAfter, watch.State.Pace, watch.Before.Strength);
            _timings.Add(watch.JumpedAfter, FenceReader.Read(jumped, 0f).Try(watch.State.Pace, watch.Before.Strength).Key);
            _log?.AddJump(jumped, watch.JumpedAfter);
        }

        var failures = _ride.knocks.Count + _ride.falls.Count;
        if (failures > _failures)
        {
            if (_last is { } jump && (_ride.isJumping || Time.time < _jumpedAt + LongestJumpSeconds))
                Add(jump, refused: false, keyPressed: true, lengthOnBar);
            else if (_nextBefore != null)
                AddWithoutJump(_nextBefore, watch, keyPressed: false, lengthOnBar);
        }
        _failures = failures;

        if (_ride.refusals.Count > _refusals && watch.Next != null)
            AddWithoutJump(watch.Next, watch, keyPressed: Time.time - _keyPressedAt < 0.3f, lengthOnBar);
        _refusals = _ride.refusals.Count;
        _nextBefore = watch.Next;
    }

    /// <summary>What to show after the ride: the jumps that went wrong, or a tip about the timing.</summary>
    public string Review()
    {
        if (_mistakes.Count == 0)
            return _timings.Tip();
        var (shown, more) = _mistakes.Summary();
        var lines = new List<string> { Texts.CleanJumps(_jumpNumber - _mistakes.Count, _jumpNumber) };
        foreach (var (jump, reason) in shown)
            lines.Add(Texts.Mistake(jump, reason));
        if (more > 0)
            lines.Add(Texts.MoreMistakes(more));
        return string.Join("\n", lines);
    }

    /// <summary>The horse refused the obstacle or ran into it.</summary>
    private void AddWithoutJump(SidescrollerObstacle obstacle, RideWatch watch, bool keyPressed, float lengthOnBar)
    {
        var onBar = watch.OnBar(obstacle, lengthOnBar);
        Add(new Attempt(obstacle, NumberOf(onBar), onBar, 0f, watch.Before.Pace, watch.Before.Strength), refused: true, keyPressed, lengthOnBar);
    }

    private void Add(Attempt jump, bool refused, bool keyPressed, float lengthOnBar)
    {
        var reason = Explain(jump, refused, keyPressed);
        if (!_mistakes.Add(jump.Number, reason))
            return;
        _log?.Event("mistake", $"{jump.Number} {reason}");
        if (Plugin.ComingUp.Value && Plugin.Help.Value != HelpLevel.Off)
            _trackAhead.ShowMistake(jump.OnBar, lengthOnBar);
    }

    /// <summary>Counts the jumps of the ride. A second try at the same jump keeps its number.</summary>
    private int NumberOf(float onBar)
    {
        if (Math.Abs(onBar - _lastPlace) > 1f)
            _jumpNumber++;
        _lastPlace = onBar;
        return _jumpNumber;
    }

    private string Explain(Attempt attempt, bool refused, bool keyPressed)
    {
        var (pace, strength) = (attempt.Pace, attempt.Strength);
        var jump = FenceReader.Read(attempt.Obstacle, 0f);
        var flight = jump.Try(pace, strength);
        var cost = jump.Cost(pace, strength);
        var needed = jump.StrengthNeeded(pace);
        var problem = new JumpAttempt(
            refused,
            keyPressed,
            attempt.Offset,
            flight.Key.Earliest,
            flight.Key.Latest,
            ClearsNow: strength >= cost && flight.IsClean,
            ClearsWhenStrong: !float.IsPositiveInfinity(needed),
            Confident: _ride.horse.Data.trust >= RideRules.ConfidentTrust
        ).Problem;
        return problem switch
        {
            JumpProblem.TooEarly => Texts.Early(-attempt.Offset),
            JumpProblem.TooLate => Texts.Late(attempt.Offset),
            JumpProblem.TooWeak when jump.StrengthNeeded(BestPace(jump)) <= strength => Texts.BetterPace(Lang.ge((Gait)(int)BestPace(jump))),
            JumpProblem.TooWeak => Texts.TooWeakForJump(Mathf.FloorToInt(strength), Mathf.CeilToInt(Math.Max(cost, needed))),
            JumpProblem.WrongPace => Texts.BetterPace(Lang.ge((Gait)(int)BestPace(jump))),
            JumpProblem.KeyNotPressed => Texts.KeyNotPressed,
            JumpProblem.LowConfidence => Texts.LowConfidence,
            _ => Texts.ReasonUnclear,
        };
    }

    /// <summary>The pace that clears the jump with the least strength, and the slowest of these.</summary>
    private static Pace BestPace(in Jump jump)
    {
        var (best, least) = (Pace.Canter, float.PositiveInfinity);
        for (var pace = Pace.Walk; pace <= Pace.Gallop; pace++)
        {
            var needed = jump.StrengthNeeded(pace);
            if (needed < least)
                (best, least) = (pace, needed);
        }
        return best;
    }
}
