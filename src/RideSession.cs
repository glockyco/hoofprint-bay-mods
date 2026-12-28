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
    /// <summary>Above this trust praise after a change of pace gains too little.</summary>
    private const int TrustWorthRaising = 50;

    /// <summary>A hint appears only when it has been wanted this long.</summary>
    private const float SteadySeconds = 0.15f;

    /// <summary>The horse's own change of pace is worth stopping when it costs this many seconds.</summary>
    private const float WorthKeeping = 2f;

    /// <summary>The usual distance from the take-off to the middle of a jump that the game has not placed yet.</summary>
    private const float UsualTakeOffDistance = 2f;

    private readonly Sidescroller _ride;
    private readonly RideWatch _watch;
    private readonly RidePlan _plan;
    private readonly HintBoard _board;
    private readonly TrackAhead _trackAhead;
    private readonly Forecast _forecast;
    private readonly MistakeNotes _notes;
    private readonly RideLog? _log;
    private float _messageUntil;
    private HintKind _wanted;
    private float _wantedSince;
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
        _forecast = new Forecast(tutorial.hintFaster, ride);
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
        // Before its first step the horse is about to trot off.
        var ahead = Plugin.Pace.Value && _ride.selectedCourse.mode != SidescrollerMode.WALKING
            ? _plan.Guide.Changes(_watch.State, _watch.Busy, TrackAhead.Seconds)
            : new List<PaceChange>();
        var isSlowingDown = ShowHint(ahead);
        ShowStrip(ahead);
        ShowForecast(isSlowingDown);
    }

    /// <summary>The player went away before the ride ended.</summary>
    public void Close() => _log?.Close("left");

    /// <returns>Whether the hint asks for a slower pace.</returns>
    private bool ShowHint(List<PaceChange> ahead)
    {
        var full = Plugin.Help.Value == HelpLevel.Full;
        var canAct = Plugin.Help.Value != HelpLevel.Off && !_ride.isPaused && _ride.allowPlayerInput && !_ride.isFalling;
        var fear = full && Plugin.ScaryThings.Value ? FearGuide.Look(_ride) : default;
        var change = _plan.Guide.Hint(_watch.State, _watch.Busy, ahead);
        var jumpSeconds = JumpSeconds();
        var demands = new Demands(
            fear.IsScared,
            fear.Hint,
            _watch.State.Pace,
            full && change is { } wish && !IsTakingLastStep(wish.Pace) ? change : null,
            jumpSeconds,
            full && Plugin.PaceWarnings.Value ? KeepPace() : HintKind.None,
            _watch.Busy > 0f,
            full && Plugin.Paths.Value && AdvantageOfOtherPath() != PathAdvantage.None
        );
        var kind = Steady(canAct ? HintChoice.Choose(demands) : HintKind.None);

        var (detail, reason, isDue) = ("", "", true);
        if (kind is HintKind.Faster or HintKind.Slower or HintKind.BackUp)
        {
            if (fear.IsScared)
                reason = fear.Reason;
            else if (demands.Change is { } next)
            {
                detail = next.Pace > Pace.Stand ? ": " + Lang.ge((Gait)(int)next.Pace) : "";
                if (_presses > 1)
                    detail += $" ({_presses}x)";
                reason = Describe(next.Reason);
                isDue = next.Seconds <= 0.05f;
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
        var progress = 1f - Mathf.Clamp01(jumpSeconds / HintChoice.JumpLeadSeconds);
        _board.Show(kind, detail, reason, kind == HintKind.Jump ? progress : 1f);
        _log?.Shown(kind, isDue && (kind != HintKind.Jump || progress >= 1f), detail, reason);
        return kind == HintKind.Slower;
    }

    /// <summary>
    /// Waits a moment before a new kind of hint, so that nothing flashes up for an instant. A jump comes
    /// at once, because its bar has to start on time.
    /// </summary>
    private HintKind Steady(HintKind kind)
    {
        if (kind != _wanted)
        {
            _wanted = kind;
            _wantedSince = Time.time;
            _presses = _ride.numTapsRequiredForGaitChange;
        }
        return kind == HintKind.Jump || Time.time >= _wantedSince + SteadySeconds ? kind : HintKind.None;
    }

    private float JumpSeconds() =>
        Plugin.Jumps.Value && _watch.Next is { } next && _ride.currentGait >= Gait.WALK && !DataManager.i.settings.autoJump
            ? Math.Max(0f, _watch.SecondsToKey(next))
            : float.PositiveInfinity;

    /// <summary>
    /// Whether the horse reaches the pace without another key, because the last one has not taken effect
    /// yet or because it is about to change its pace by itself. A further press would be a step too much.
    /// </summary>
    private bool IsTakingLastStep(Pace pace)
    {
        var steps = (int)pace - (int)_ride.currentGait;
        if (Time.time < RidePrompts.PaceChangeDue)
            return Math.Abs(steps) <= 1;
        return WillChangeItself() && steps == (_ride.unplannedGaitChangeFaster ? 1 : -1);
    }

    private bool WillChangeItself() =>
        _ride.showedGaitChangeWarning && !_ride.isExplosive && _ride.currentGait >= Gait.WALK && Time.time < _ride.timestampNextUnplannedGaitChange;

    /// <summary>The key against the horse's own change of pace cancels it. It matters only when that change hurts.</summary>
    private HintKind KeepPace()
    {
        if (!WillChangeItself())
            return HintKind.None;
        var state = _watch.State;
        var faster = _ride.unplannedGaitChangeFaster;
        if (faster ? state.Pace >= _plan.Now.Course.Fastest : state.Pace <= Pace.Walk)
            return HintKind.None;
        var after = state with { Pace = faster ? state.Pace + 1 : state.Pace - 1 };
        if (_plan.Now.Planner.Cost(after) < _plan.Now.Planner.Cost(state) + WorthKeeping)
            return HintKind.None;
        return faster ? HintKind.KeepWithSlower : HintKind.KeepWithFaster;
    }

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
        var needs = new PathNeeds(_ride.currentStrength, _ride.horse.Data.trust, _ride.selectedCourse.TimeLimit > 0f);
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
        if (Time.time < _messageUntil)
        {
            _trackAhead.HideStrip();
            return;
        }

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

        var paces = new List<(float, string, bool)>();
        if (Plugin.Help.Value == HelpLevel.Full && _watch.SecondsSinceStart > 0f)
        {
            var from = _watch.State.Pace;
            foreach (var change in ahead)
            {
                if (change.Pace == Pace.BackUp || paces.Count == 0 && IsTakingLastStep(change.Pace))
                    continue;
                paces.Add((change.Seconds, Lang.ge((Gait)(int)change.Pace), change.Pace > from));
                from = change.Pace;
            }
        }
        _trackAhead.ShowStrip(jumps, paces, CanPraise());
    }

    /// <summary>
    /// The game rewards praise within a second of a change of pace, at most every three seconds. It is a
    /// small gain, so it gets only a small key on the strip.
    /// </summary>
    private bool CanPraise() =>
        Plugin.Praise.Value
        && Plugin.Help.Value == HelpLevel.Full
        && _ride.horse.mood == Mood.NORMAL
        && _ride.horse.Data.trust < TrustWorthRaising
        && Time.time < _ride.timestampLastCorrectGaitChange + 1f
        && Time.time > _ride.timestampLastPraise + 3f;

    private void ShowForecast(bool isSlowingDown)
    {
        if (Time.time < _messageUntil)
            _forecast.ShowOnly(Texts.HelpChanged(Plugin.Help.Value));
        else if (Plugin.Help.Value != HelpLevel.Full || !Plugin.Forecast.Value)
            _forecast.ShowOnly("");
        else
            _forecast.Update(_plan.Now, _watch, isSlowingDown);
    }

    private void ShowReview()
    {
        _board.Show(HintKind.None, "", "", 1f);
        _trackAhead.Hide();
        _forecast.ShowOnly(
            Time.time < _messageUntil ? Texts.HelpChanged(Plugin.Help.Value)
            : Plugin.Help.Value != HelpLevel.Off ? _notes.Review()
            : ""
        );
    }

    private void ChangeHelp()
    {
        Plugin.Help.Value = Plugin.Help.Value switch
        {
            HelpLevel.Full => HelpLevel.JumpsOnly,
            HelpLevel.JumpsOnly => HelpLevel.Off,
            _ => HelpLevel.Full,
        };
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
            _ => "",
        };
}
