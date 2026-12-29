using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RidingPrompts;

/// <summary>
/// One ride from the start card to the review. It gathers everything that wants the rider's attention,
/// lets HintChoice pick the one large hint, and keeps the strip and the forecast up to date.
/// </summary>
internal sealed class RideSession
{
    /// <summary>A shorter rest is over before anyone has read about it.</summary>
    private const float ShortestRest = 1.5f;

    /// <summary>The usual distance from the take-off to the middle of a jump that the game has not placed yet.</summary>
    private const float UsualTakeOffDistance = 2f;

    /// <summary>The left end of the hints for the pace.</summary>
    private static readonly Vector2 WaitPlace = new(-4.7f, 0.8f);

    private readonly Sidescroller _ride;
    private readonly RideWatch _watch;
    private readonly RidePlan _plan;
    private readonly HintBoard _board;
    private readonly TrackAhead _trackAhead;
    private readonly PraiseMark _praiseMark;
    private readonly Forecast _forecast;
    private readonly TextBox _waitBox;
    private readonly MistakeNotes _notes;
    private readonly RideLog? _log;
    private float _messageUntil;
    private readonly SteadyChoice _steady = new();
    private readonly FearGuide _fearGuide = new();
    private readonly UnheededHints _unheeded = new();
    private HintKind _shown;
    private bool _isScared;
    private float _restSeconds;
    private int _presses = 1;
    private Fork? _comparedFork;
    private bool _comparedAlternate;
    private PathAdvantage _pathAdvantage;

    public RideSession(Sidescroller ride, SidescrollerTutorial tutorial)
    {
        _ride = ride;
        _watch = new RideWatch(ride);
        _plan = new RidePlan(ride);
        _board = new HintBoard(ride, tutorial);
        _trackAhead = new TrackAhead(ride, tutorial.hintFaster);
        _praiseMark = new PraiseMark(ride, tutorial.hintFaster);
        _forecast = new Forecast(tutorial.hintFaster, ride);
        _waitBox = new TextBox(tutorial.hintFaster, ride.transform, "RidingPrompts Wait", scale: 1f);
        if (Plugin.RideLog.Value)
            _log = new RideLog(ride, _plan, _watch);
        _notes = new MistakeNotes(ride, _trackAhead, _log);
    }

    public void Update()
    {
        if (Keyboard.current?[Plugin.HelpKey.Value].wasPressedThisFrame == true)
            ChangeHelp();
        _log?.NoteKeys();
        _watch.Update(_plan.Now.Course, _plan.LengthOnBar);
        _plan.Update(_watch);
        _notes.Update(_watch, _plan.LengthOnBar);
        _log?.Update();
        if (RidePrompts.Ending != null)
            _log?.Close(RidePrompts.Ending);

        if (_ride.courseFinished)
        {
            ShowReview();
            return;
        }
        var ahead = Plugin.Pace.Value ? _plan.Guide.Changes(_watch.Soon, _watch.Busy, TrackAhead.Seconds) : new List<PaceChange>();
        if (_ride.selectedCourse.mode == SidescrollerMode.WALKING)
            LeaveThePaceToThePlayer(ahead);
        var isSlowingDown = ShowHint(ahead);
        ShowStrip(ahead);
        _praiseMark.Update(Plugin.Praise.Value && Plugin.Help.Value == HelpLevel.Full);
        ShowForecast(isSlowingDown);
    }

    /// <summary>On foot there is nothing to win by pace, so only a horse that stands gets a hint, to walk on.</summary>
    private void LeaveThePaceToThePlayer(List<PaceChange> ahead)
    {
        if (ahead.Count > 1)
            ahead.RemoveRange(1, ahead.Count - 1);
        if (ahead.Count > 0 && _watch.Soon.Pace <= Pace.Stand && ahead[0].Pace >= Pace.Walk)
            ahead[0] = ahead[0] with { Pace = Pace.Walk };
        else
            ahead.Clear();
    }

    /// <summary>The player went away before the ride ended.</summary>
    public void Close() => _log?.Close("left");

    /// <returns>Whether the hint asks for a slower pace.</returns>
    private bool ShowHint(List<PaceChange> ahead)
    {
        var full = Plugin.Help.Value == HelpLevel.Full;
        var canAct = Plugin.Help.Value != HelpLevel.Off && !_ride.isPaused && _ride.allowPlayerInput && !_ride.isFalling && !_watch.IsBalking;
        var fear = _fearGuide.Look(_ride);
        if (!full || !Plugin.ScaryThings.Value)
            fear = default;
        // The last key has not taken effect yet, and another one would only add stress.
        if (fear.Hint == HintKind.Faster && _watch.Soon.Pace >= Pace.Walk)
            fear = fear with { Hint = HintKind.None };
        var change = _plan.Guide.Hint(_watch.Soon, _watch.Busy, ahead);
        // The plan is just being made anew without a way back.
        if (change is { Pace: Pace.BackUp } && _watch.WayBack.IsNewTo(_plan.Now.Course, _watch.State.Place))
            change = null;
        if (_fearGuide.IsTense && change?.Pace > _watch.Soon.Pace)
            change = null;
        var jumpSeconds = JumpSeconds();
        var own = _watch.Announced;
        var demands = new Demands(
            fear.IsScared,
            fear.Hint,
            _watch.Soon.Pace,
            full && change is { } wish && own?.ComesFirst(_plan.Now.Course, _plan.Now.Rider, _watch.Soon, _watch.Busy, wish.Pace) != true ? change : null,
            full && ahead.Count > 0 && own?.ComesFirst(_plan.Now.Course, _plan.Now.Rider, _watch.Soon, _watch.Busy, ahead[0].Pace) != true ? ahead[0].Seconds : float.PositiveInfinity,
            jumpSeconds,
            full && Plugin.PaceWarnings.Value && own is { } whim
                ? whim.Answer(_plan.Now.Course, _plan.Now.Rider, _plan.Now.Planner, _watch.Soon, _watch.Busy, _shown is HintKind.KeepWithFaster or HintKind.KeepWithSlower)
                : HintKind.None,
            own?.Seconds ?? float.PositiveInfinity,
            _watch.Busy > 0f,
            full && Plugin.Paths.Value && AdvantageOfOtherPath() != PathAdvantage.None
        );
        var wanted = canAct ? HintChoice.Choose(demands) : HintKind.None;
        if (_unheeded.AreFutile(_watch.State.Place, _watch.State.Pace, Time.time, HasFollowed()) && wanted is HintKind.Faster or HintKind.Slower or HintKind.BackUp)
            wanted = HintKind.None;
        if (_steady.Want(wanted, Time.time))
            _presses = _ride.numTapsRequiredForGaitChange;
        var kind = _shown = _steady.At(Time.time, jumpSeconds);
        _isScared = fear.IsScared;

        var (detail, reason) = ("", "");
        if (kind is HintKind.Faster or HintKind.Slower or HintKind.BackUp)
        {
            if (fear.IsScared)
                reason = fear.Reason;
            else if (demands.Change is { } next)
            {
                detail = next.Pace > Pace.Stand ? ": " + Lang.ge((Gait)(int)next.Pace) : "";
                // The first key only takes back what the horse has announced.
                var presses = _presses + (own is { Seconds: > 0f } other && other.IsFaster != kind is HintKind.Faster ? 1 : 0);
                if (presses > 1)
                    detail += $" ({Texts.Presses(presses)})";
                reason = Describe(next.Reason);
            }
        }
        else if (kind is HintKind.KeepWithFaster or HintKind.KeepWithSlower)
        {
            reason = kind == HintKind.KeepWithFaster ? Texts.WantsSlower : Texts.WantsFaster;
        }
        else if (kind == HintKind.OtherPath)
        {
            reason = _pathAdvantage == PathAdvantage.Faster ? Texts.FasterPath : Texts.EasierPath;
        }
        // A horse that rests longer than a moment needs a word, or the rider wonders what is missing.
        var rest = canAct && full && Plugin.Pace.Value && kind == HintKind.None && !fear.IsScared && _watch.SecondsSinceStart > 0f && _watch.Soon.Pace == Pace.Stand && _ride.selectedCourse.mode == SidescrollerMode.RIDING
            ? _plan.Guide.RestSeconds(_watch.Soon)
            : 0f;
        _restSeconds = rest >= (_restSeconds > 0f ? 0.25f : ShortestRest) ? rest : 0f;
        _waitBox.ShowFrom(WaitPlace, full ? WhyToWait(kind, canAct && fear.IsScared && fear.Hint == HintKind.None) : "");
        var progress = 1f - Mathf.Clamp01(jumpSeconds / HintChoice.JumpLeadSeconds);
        var isDue = kind != HintKind.Jump || jumpSeconds <= HintChoice.ReactionSeconds;
        _board.Show(kind, detail, reason, progress, isDue);
        _log?.Shown(kind, isDue, detail, reason);
        return kind == HintKind.Slower;
    }

    /// <summary>A horse that stands without a hint needs a word, or the rider wonders what is missing.</summary>
    private string WhyToWait(HintKind hint, bool calmsDown)
    {
        if (_watch.IsBalking)
            return Waiting(Texts.Wait, Texts.Balks);
        if (_restSeconds > 0f)
            return Waiting(Texts.WaitFor(Mathf.CeilToInt(_restSeconds)), Texts.Rests);
        return calmsDown && hint == HintKind.None && _ride.currentGait < Gait.WALK ? Waiting(Texts.Wait, Texts.CalmsDown) : "";
    }

    private static string Waiting(string wait, string reason) => $"{wait}\n<size=78%>{reason}</size>";

    /// <summary>Whether the player has just pressed the key of the hint for a pace.</summary>
    private bool HasFollowed() =>
        _shown switch
        {
            HintKind.Faster => _ride.inputRidingFaster.action.WasPressedThisFrame(),
            HintKind.Slower or HintKind.BackUp => _ride.inputRidingSlower.action.WasPressedThisFrame(),
            _ => false,
        };

    /// <summary>Until the jump key is due. A horse that would refuse anyway gets no such hint, because each try costs it trust.</summary>
    private float JumpSeconds() =>
        Plugin.Jumps.Value
        && _watch.Next is { } next
        && _ride.currentGait >= Gait.WALK
        && !DataManager.i.settings.autoJump
        && !FenceReader.Read(next, 0f).IsRefusedAt(_watch.Soon.Pace)
            ? Math.Max(0f, _watch.SecondsToKey(next))
            : float.PositiveInfinity;

    /// <summary>Compares the two paths of the fork the horse has reached, while the player can still switch.</summary>
    private PathAdvantage AdvantageOfOtherPath()
    {
        var fork = RidePrompts.ReachedFork;
        if (fork == null || !fork.IsActive || fork.sge.nextGroundInstance != null)
        {
            _comparedFork = null;
            return PathAdvantage.None;
        }
        // Once per fork and choice, because the strength changes all the time.
        if (_comparedFork == fork && _comparedAlternate == fork.goAlternate)
            return _pathAdvantage;
        _comparedFork = fork;
        _comparedAlternate = fork.goAlternate;
        var needs = new PathNeeds(_plan.Now.Rider, _ride.currentStrength, _ride.selectedCourse.TimeLimit > 0f);
        var chosen = TrackPath.Through(fork.sge, alternate: false, needs);
        var other = TrackPath.Through(fork.sge, alternate: true, needs);
        return _pathAdvantage = other.AdvantageOver(chosen, needs);
    }

    private void ShowStrip(List<PaceChange> ahead)
    {
        if (!Plugin.ComingUp.Value || Plugin.Help.Value == HelpLevel.Off)
        {
            _trackAhead.Hide();
            return;
        }
        var places = _plan.JumpsAhead(_watch);
        _trackAhead.ShowJumps(places, _plan.LengthOnBar);

        var jumps = new List<float>();
        var farthest = _ride.normalizedProgress * _plan.LengthOnBar;
        foreach (var obstacle in _watch.Ahead())
        {
            farthest = _watch.OnBar(obstacle, _plan.LengthOnBar);
            var seconds = _watch.SecondsToKey(obstacle);
            if (seconds > TrackAhead.Seconds)
                break;
            jumps.Add(seconds);
        }
        // The game builds the track a little ahead of the horse. Jumps beyond that come from the map.
        var pace = _watch.State.Pace < Pace.Walk ? Pace.Trot : _watch.State.Pace;
        foreach (var place in places)
        {
            var seconds = (place - _ride.normalizedProgress * _plan.LengthOnBar - UsualTakeOffDistance) / RideRules.Speed(pace);
            if (place > farthest + 1f && seconds < TrackAhead.Seconds)
                jumps.Add(seconds);
        }

        // The large hint shows the key that is due now. The strip would only repeat it, or contradict it
        // while the horse has to back up or calm down first.
        var paces = new List<(float, string, bool)>();
        if (Plugin.Help.Value == HelpLevel.Full && _watch.SecondsSinceStart > 0f && !_watch.IsBalking && !_isScared && _shown != HintKind.BackUp)
        {
            var from = _watch.Soon.Pace;
            var own = _watch.Announced;
            foreach (var change in ahead)
            {
                if (change.Pace == Pace.BackUp || paces.Count == 0 && own?.ComesFirst(_plan.Now.Course, _plan.Now.Rider, _watch.Soon, _watch.Busy, change.Pace) == true)
                    continue;
                if (change.Seconds > 0f)
                    paces.Add((change.Seconds, Lang.ge((Gait)(int)change.Pace), change.Pace > from));
                from = change.Pace;
            }
        }
        _trackAhead.ShowStrip(jumps, paces);
    }

    private void ShowForecast(bool isSlowingDown)
    {
        if (Time.time < _messageUntil)
            _forecast.ShowOnly(Texts.HelpChanged(Plugin.Help.Value), atRightEdge: true);
        else if (Plugin.Help.Value != HelpLevel.Full || !Plugin.Forecast.Value)
            _forecast.ShowOnly("", atRightEdge: true);
        else
            _forecast.Update(_plan.Now, _plan.WhatHelps, _watch, isSlowingDown);
    }

    private void ShowReview()
    {
        _board.Show(HintKind.None, "", "", 1f, isDue: false);
        _waitBox.ShowFrom(WaitPlace, "");
        _trackAhead.Hide();
        _praiseMark.Update(false);
        _forecast.ShowOnly(
            Time.time < _messageUntil ? Texts.HelpChanged(Plugin.Help.Value)
            : Plugin.Help.Value != HelpLevel.Off ? _notes.Review()
            : "",
            atRightEdge: false
        );
    }

    private void ChangeHelp()
    {
        Plugin.ChangeHelp();
        _messageUntil = Time.time + 2f;
        _log?.Event("help", Plugin.Help.Value.ToString());
    }

    private static string Describe(PaceReason reason) =>
        reason switch
        {
            PaceReason.SaveTime => Texts.SaveTime,
            PaceReason.SaveStrength => Texts.SaveStrength,
            PaceReason.ForGate => Texts.ForGate,
            PaceReason.RestBeforeJump => Texts.RestBeforeJump,
            PaceReason.ForJump => Texts.ForJump,
            PaceReason.MakeRoom => Texts.MakeRoom,
            PaceReason.ForScare => Texts.ForScare,
            _ => "",
        };
}
