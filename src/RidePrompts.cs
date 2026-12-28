using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RidingPrompts;

/// <summary>
/// Shows which key helps right now during a ride. At most one hint about the pace and one about an
/// action are visible at a time.
/// </summary>
public sealed class RidePrompts : MonoBehaviour
{
    /// <summary>How long before its key is due a hint appears and starts to fill its bar.</summary>
    private const float HintLeadSeconds = 1.5f;

    /// <summary>The time from the key press to the next pace, and for each further press the horse needs.</summary>
    private const float SecondsPerPace = 0.5f;
    private const float SecondsPerPress = 0.25f;

    /// <summary>
    /// From the take-off until the horse can change its pace again, and what is left of that for a
    /// horse in the air.
    /// </summary>
        private const float LandingDistance = 3f;
    private const float LongestJumpSeconds = 1.5f;

    /// <summary>
    /// The strip counts a change of pace down, so its large hint appears only shortly before the key
    /// is due, and only when it lasts.
    /// </summary>
    private const float PaceLeadSeconds = 1f;
    private const float SteadySeconds = 0.2f;

    /// <summary>How far ahead the schedule looks, so that it knows whether a sprint is worth it.</summary>
    private const float ScheduleDistance = 60f;

    /// <summary>Obstacles closer together than this leave no room to change the pace in between.</summary>
    private const float NoTimeForPaceChange = 8f;

    /// <summary>Above this confidence praise after a pace change gains too little for another key press.</summary>
    private const int TrustWorthRaising = 50;

    /// <summary>The usual distance from the take-off to the middle of a jump that the game has not placed yet.</summary>
    private const float UsualTakeOffDistance = 2f;

    /// <summary>The fork whose path the player can switch, set when the horse reaches or leaves it.</summary>
    internal static Fork? ReachedFork;

    /// <summary>How the ride ended, or null while it lasts.</summary>
    internal static string? Ending;

    /// <summary>When the pace change the player last asked for takes effect.</summary>
    internal static float PaceChangeDue;

    private Sidescroller _ride = null!;
    private SidescrollerTutorial _tutorial = null!;
    private ObstacleTiming? _timing;
    private RidePlan _plan = null!;
    private Forecast _forecast = null!;
    private TrackAhead _trackAhead = null!;
    private JumpMap _jumpMap = null!;
    private List<float> _jumpsAhead = new();
    private IReadOnlyList<RestRule.Jump> _plannedJumps = Array.Empty<RestRule.Jump>();
    private float _nextLookAhead;
    private float _length;
    private readonly JumpTimings _timings = new();
    private readonly JumpMistakes _mistakes = new();
    private readonly PaceNotice _notice = new();
    private PaceSchedule _schedule = null!;
    private List<PaceChange> _changes = new();
    private readonly List<SidescrollerObstacle> _onPath = new();
    private Attempt? _attempt;
    private int _jumpNumber;
    private float _lastJumpPlace = float.NegativeInfinity;
    private float _jumpPressedAt = float.NegativeInfinity;
    private Gait _gaitBefore;
    private float _strengthBefore;
    private int _failures;
    private float _jumpedAt = float.NegativeInfinity;
    private SidescrollerObstacle? _nextBefore;
    private int _refusals;
    private bool _wasJumping;
    private SidescrollerObstacle? _jumpedOver;
    private float _slowerHintsFrom;
    private PaceHint _steady;
    private float _steadySince;
    private int _steadyPresses;
    private float _messageUntil;
    private RideLog? _log;
    private readonly RunUp _runUp = new();
    private SidescrollerObstacle? _runUpFor;
    private readonly RestRule _rest = new();
    private Fork? _comparedFork;
    private bool _comparedAlternate;
    private PathAdvantage _pathAdvantage;

    /// <summary>The last jump the horse took, to explain it if the fence falls.</summary>
    private sealed record Attempt(SidescrollerObstacle Obstacle, int Number, float Place, float Offset, Gait Gait, float Strength);

    /// <summary>The default value stands for no hint.</summary>
    /// <param name="IsEarly">The key is not due yet.</param>
    /// <param name="Holds">The key keeps the pace against the horse's own change.</param>
    private readonly record struct PaceHint(PaceKey Key, Gait Target = Gait.NONE, string? Reason = null, bool IsEarly = false, bool Holds = false);

    private Hint _faster = null!;
    private Hint _slower = null!;
    private Hint _backUp = null!;
    private Hint _jump = null!;
    private Hint _select = null!;
    private Hint _praise = null!;

    public RidePrompts(IntPtr pointer)
        : base(pointer) { }

    private void Start()
    {
        _ride = GetComponent<Sidescroller>();
        Ending = null;
        _tutorial = FindAnyObjectByType<SidescrollerTutorial>(FindObjectsInactive.Include);
        // The tutorial shows the same hints itself.
        if (_tutorial == null || _tutorial.gameObject.activeInHierarchy)
        {
            enabled = false;
            return;
        }

        _timing = new ObstacleTiming(_ride.horse);
        _schedule = new PaceSchedule(ValueLibrary.i.gaitSpeeds);
        var game = DataManager.i;
        var horse = _ride.horse.Data;
        var layout = new CourseLayout(
            _ride.selectedCourse,
            game.currentlySelectedCourseType,
            game.currentlySelectedCourseIndex,
            horse,
            _ride.randomForegroundElementOrder
        );
        _plan = new RidePlan(layout, horse);
        _length = layout.Length;
        _jumpMap = layout.MapJumps(PlacesOfRolledJumps());
        _plannedJumps = layout.DescribeJumps(horse.GetStrength(true), withRolled: false);
        if (Plugin.RideLog.Value)
            _log = new RideLog(_ride, _plan);
        _forecast = new Forecast(_tutorial.hintFaster, _ride);
        _trackAhead = new TrackAhead(_ride, _tutorial.hintFaster);
        var action = new Vector3(-2.2f, -3.25f, -20f);
        var pace = new Vector3(-1.8f, 0.8f, -20f);
        _faster = new Hint(_tutorial.hintFaster, transform, _ride.inputRidingFaster, "ui.riding.tutorial.speedUp", pace);
        _slower = new Hint(_tutorial.hintSlower, transform, _ride.inputRidingSlower, "ui.riding.tutorial.slowDown", pace);
        _backUp = new Hint(_tutorial.hintBackup, transform, _ride.inputRidingSlower, "ui.riding.tutorial.backUp", pace);
        _jump = new Hint(_tutorial.hintJump, transform, _ride.inputRidingJump, "ui.riding.tutorial.jump", action, withBar: true);
        _select = new Hint(_tutorial.hintSelect, transform, _ride.inputRidingSelect, "ui.riding.tutorial.select", action);
        _praise = new Hint(_tutorial.hintFaster, transform, _ride.inputRidingPraise, "ui.riding.tutorial.praise", action);
    }

    private void Update()
    {
        if (_timing == null)
            return;

        if (!_ride.courseFinished)
            _plan.Update(_ride);
        if (_log != null)
            LogKeys(_log);
        if (Keyboard.current?[Plugin.HelpKey.Value].wasPressedThisFrame == true)
            ChangeHelp();

        LookAhead();
        var next = NextObstacle();
        if (_ride.inputRidingJump.action.WasPressedThisFrame())
            _jumpPressedAt = Time.time;
        // The game also marks a refusing horse as jumping.
        var jumped = _ride.isJumping && !_wasJumping && !_ride.isFalling && _ride.currentGait >= Gait.WALK ? next : null;
        if (_wasJumping && !_ride.isJumping)
            _slowerHintsFrom = Time.time + PaceSchedule.ClearanceSeconds;
        _wasJumping = _ride.isJumping;
        if (jumped != null)
        {
            _jumpedOver = jumped;
            next = NextObstacle();
            var seconds = -_timing.DistanceToTakeOff(jumped, _ride.currentGait) / _ride.movementSpeed;
            _timings.Add(seconds, JumpWindow.For(jumped.name, (Pace)(int)_ride.currentGait));
            _log?.AddJump(jumped, seconds);
            var place = PlaceOf(jumped);
            _jumpedAt = Time.time;
            _attempt = new Attempt(jumped, NumberOf(place), place, seconds, _ride.currentGait, _strengthBefore);
        }
        NoteMistakes(next);
        _gaitBefore = _ride.currentGait;
        _strengthBefore = _ride.currentStrength;

        _log?.Update();
        if (Ending != null)
            _log?.Close(Ending);
        var canAct = Plugin.Help.Value != HelpLevel.Off && !_ride.isPaused && !_ride.courseFinished && _ride.allowPlayerInput && !_ride.isJumping && !_ride.isFalling;
        var obstacle = canAct ? next : null;
        _changes = _ride.courseFinished ? new List<PaceChange>() : ScheduleChanges(next);
        var progress = 0f;
        // In a combination the next jump comes right after the landing, so its hint starts in the air.
        var inTheAir = _ride.isJumping && !_ride.isFalling && !_ride.isPaused && !_ride.courseFinished && Plugin.Help.Value != HelpLevel.Off;
        var action = canAct ? ChooseAction(obstacle, out progress)
            : inTheAir && IsJumpNear(next, out progress) ? Action.Jump
            : Action.None;
        // One thing at a time: right before a jump only the jump counts, and praise can wait.
        var pace = Steady(canAct && action != Action.Jump && Plugin.Help.Value == HelpLevel.Full ? ChoosePace(obstacle) : default);
        ShowPace(pace);
        ShowAction(action == Action.Praise && pace.Key != PaceKey.None ? Action.None : action, progress);

        // The tip after the ride and the message about the help level use the same corner.
        ShowTrackAhead();

        if (Time.time < _messageUntil)
        {
            _forecast.ShowOnly(Texts.HelpChanged(Plugin.Help.Value));
        }
        else if (_ride.courseFinished || Plugin.Help.Value != HelpLevel.Full || !Plugin.Forecast.Value)
        {
            _forecast.ShowOnly(_ride.courseFinished && Plugin.Help.Value != HelpLevel.Off ? Review() : "");
        }
        else
        {
            // The pointer must not warn while a jump needs the pace, so it follows the hint.
            _forecast.Update(_plan, _plan.MustSlowDown && (pace.Key == PaceKey.Slower || !Plugin.Pace.Value));
        }
    }

    /// <summary>The player went away before the ride ended.</summary>
    private void OnDestroy() => _log?.Close("left");

    [HideFromIl2Cpp]
    private void LogKeys(RideLog log)
    {
        LogKey(log, _ride.inputRidingFaster, "Faster");
        LogKey(log, _ride.inputRidingSlower, "Slower");
        LogKey(log, _ride.inputRidingJump, "Jump");
        LogKey(log, _ride.inputRidingSelect, "Select");
        LogKey(log, _ride.inputRidingPraise, "Praise");
    }

    [HideFromIl2Cpp]
    private void LogKey(RideLog log, InputActionReference input, string key)
    {
        if (input.action.WasPressedThisFrame())
            log.Event("key", _ride.isPaused || !_ride.allowPlayerInput ? key + " ignored" : key);
    }

    [HideFromIl2Cpp]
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

    /// <summary>Finds the reason for a jump that has just gone wrong and marks it on the track bar.</summary>
    /// <param name="next">The jump in front of the horse, which it has refused if a refusal was counted.</param>
    [HideFromIl2Cpp]
    private void NoteMistakes(SidescrollerObstacle? next)
    {
        var failures = _ride.knocks.Count + _ride.falls.Count;
        if (failures > _failures)
        {
            if (_attempt is { } jump && (_ride.isJumping || Time.time < _jumpedAt + LongestJumpSeconds))
                AddMistake(jump.Number, jump.Place, Explain(jump, refused: false, keyPressed: true));
            else if (_nextBefore != null)
                AddMistakeWithoutJump(_nextBefore, keyPressed: false);
        }
        _failures = failures;

        if (_ride.refusals.Count > _refusals)
        {
            _runUp.Reset();
            if (next != null)
                AddMistakeWithoutJump(next, keyPressed: Time.time - _jumpPressedAt < 0.3f);
        }
        _refusals = _ride.refusals.Count;
        _nextBefore = next;
    }

    /// <summary>The horse refused the obstacle or ran into it.</summary>
    [HideFromIl2Cpp]
    private void AddMistakeWithoutJump(SidescrollerObstacle obstacle, bool keyPressed)
    {
        var place = PlaceOf(obstacle);
        var attempt = new Attempt(obstacle, NumberOf(place), place, 0f, _gaitBefore, _strengthBefore);
        AddMistake(attempt.Number, place, Explain(attempt, refused: true, keyPressed));
    }

    [HideFromIl2Cpp]
    private void AddMistake(int number, float place, string reason)
    {
        if (!_mistakes.Add(number, reason))
            return;
        _log?.Event("mistake", $"{number} {reason}");
        if (Plugin.ComingUp.Value && Plugin.Help.Value != HelpLevel.Off)
            _trackAhead.ShowMistake(place, _length);
    }

    /// <summary>Counts the jumps of the ride. A second try at the same jump keeps its number.</summary>
    [HideFromIl2Cpp]
    private int NumberOf(float place)
    {
        if (Math.Abs(place - _lastJumpPlace) > 1f)
            _jumpNumber++;
        _lastJumpPlace = place;
        return _jumpNumber;
    }

    [HideFromIl2Cpp]
    private string Explain(Attempt jump, bool refused, bool keyPressed)
    {
        var (obstacle, gait, strength) = (jump.Obstacle, jump.Gait, jump.Strength);
        var window = JumpWindow.For(obstacle.name, (Pace)(int)gait);
        var cost = JumpLimits.Cost(obstacle, gait, strength);
        var attempt = new JumpAttempt(
            refused,
            keyPressed,
            jump.Offset,
            window.Earliest,
            window.Latest,
            ClearsNow: strength >= cost && JumpLimits.CanClear(obstacle, gait, strength),
            ClearsWhenStrong: JumpLimits.CanClear(obstacle, gait, 100f),
            Confident: _ride.horse.Data.trust >= 33
        );
        return attempt.Problem switch
        {
            JumpProblem.TooEarly => Texts.Early(-jump.Offset),
            JumpProblem.TooLate => Texts.Late(jump.Offset),
            JumpProblem.TooWeak => Texts.TooWeakForJump(Mathf.FloorToInt(strength), Mathf.CeilToInt(Math.Max(cost, JumpLimits.StrengthNeeded(obstacle, gait)))),
            JumpProblem.WrongPace => Texts.BetterPace(Lang.ge(BestGait(obstacle))),
            JumpProblem.KeyNotPressed => Texts.KeyNotPressed,
            JumpProblem.LowConfidence => Texts.LowConfidence,
            _ => Texts.ReasonUnclear,
        };
    }

    /// <summary>The first pace at which a strong horse clears the obstacle. Canter jumps highest.</summary>
    [HideFromIl2Cpp]
    private static Gait BestGait(SidescrollerObstacle obstacle)
    {
        foreach (var gait in obstacle.preferredGaits)
        {
            if (JumpLimits.CanClear(obstacle, gait, 100f))
                return gait;
        }
        return Gait.CANTER;
    }

    /// <summary>What to show after the ride: the jumps that went wrong, or a tip about the timing.</summary>
    [HideFromIl2Cpp]
    private string Review()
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

    private enum Action
    {
        None,
        Jump,
        Select,
        Praise,
    }

    private enum PaceKey
    {
        None,
        Faster,
        Slower,
        BackUp,
    }

    [HideFromIl2Cpp]
    private Action ChooseAction(SidescrollerObstacle? obstacle, out float progress)
    {
        progress = 1f;
        var horse = _ride.horse;

        // A horse without the strength for the jump has to stop first, so that hint takes the place of this one.
        var mustStop = Plugin.Pace.Value && Plugin.Help.Value == HelpLevel.Full && _changes.Count > 0 && _changes[0] is { Reason: PaceReason.RestBeforeJump, Distance: <= 0f };
        if (!mustStop && IsJumpNear(obstacle, out var jumpProgress))
        {
            progress = jumpProgress;
            return Action.Jump;
        }

        if (Plugin.Help.Value != HelpLevel.Full)
            return Action.None;

        if (Plugin.Paths.Value && AdvantageOfOtherPath() != PathAdvantage.None)
            return Action.Select;

        // Praise calms a curious horse once per second. A horse that can walk past does not need it.
        if (
            Plugin.ScaryThings.Value
            && horse.mood == Mood.CURIOUS
            && !horse.coroutineRelaxActive
            && horse.currentlyScaryThing != null
            && (horse.Data.trust < TrustWorthRaising || Fright.PanicDistance(horse.currentlyScaryThing, horse.Data.trust) > 0f)
        )
            return Action.Praise;

        // The game rewards praise within a second of a pace change, at most every three seconds.
        if (
            Plugin.Praise.Value
            && horse.mood == Mood.NORMAL
            && horse.Data.trust < TrustWorthRaising
            && Time.time < _ride.timestampLastCorrectGaitChange + 1f
            && Time.time > _ride.timestampLastPraise + 3f
        )
            return Action.Praise;

        return Action.None;
    }

    /// <summary>Whether it is time for the jump hint, and how full its bar is.</summary>
    [HideFromIl2Cpp]
    private bool IsJumpNear(SidescrollerObstacle? obstacle, out float progress)
    {
        progress = 0f;
        if (!Plugin.Jumps.Value || obstacle == null || _ride.currentGait < Gait.WALK || DataManager.i.settings.autoJump)
            return false;
        var seconds = _timing!.DistanceToTakeOff(obstacle, _ride.currentGait) / _ride.movementSpeed;
        var cue = -JumpWindow.For(obstacle.name, (Pace)(int)_ride.currentGait).Cue;
        progress = 1f - Mathf.Max(0f, seconds - cue) / (HintLeadSeconds - cue);
        return seconds < HintLeadSeconds;
    }

    /// <summary>
    /// Shows the jumps still ahead on the game's track bar, and on the strip when the next ones and
    /// their paces are due.
    /// </summary>
    [HideFromIl2Cpp]
    private void ShowTrackAhead()
    {
        if (!Plugin.ComingUp.Value || Plugin.Help.Value == HelpLevel.Off || _ride.courseFinished)
        {
            _trackAhead.Hide();
            return;
        }

        var travelled = _ride.normalizedProgress * _length;
        _trackAhead.ShowJumps(_jumpsAhead, _length);
        if (Time.time < _messageUntil)
        {
            _trackAhead.HideStrip();
            return;
        }

        var gait = RidingGait();
        var speed = RidingSpeed();
        var jumps = new List<float>();
        var farthest = travelled;
        for (var obstacle = NextObstacle(); obstacle != null; obstacle = FollowingWithin(TrackAhead.Seconds * speed, obstacle))
        {
            farthest = PlaceOf(obstacle);
            var seconds = _timing!.DistanceToTakeOff(obstacle, gait) / speed + JumpWindow.For(obstacle.name, (Pace)(int)gait).Cue;
            if (seconds > TrackAhead.Seconds)
                break;
            jumps.Add(seconds);
        }
        // The game builds the track a little ahead of the horse. Jumps beyond that come from the map.
        foreach (var place in _jumpsAhead)
        {
            var seconds = (place - travelled - UsualTakeOffDistance) / speed + JumpWindow.For("", (Pace)(int)gait).Cue;
            if (place > farthest + 1f && seconds < TrackAhead.Seconds)
                jumps.Add(seconds);
        }

        var paces = new List<(float, string, bool)>();
        if (Plugin.Help.Value == HelpLevel.Full && Plugin.Pace.Value && (_ride.currentGait >= Gait.WALK || !_rest.IsResting))
        {
            var from = (Pace)(int)gait;
            foreach (var change in _changes)
            {
                paces.Add((change.Distance / speed, Lang.ge((Gait)(int)change.Pace), change.Pace > from));
                from = change.Pace;
            }
        }
        _trackAhead.ShowStrip(jumps, paces);
    }

    /// <summary>The pace and speed to plan with. A horse that has not set off yet is about to trot.</summary>
    [HideFromIl2Cpp]
    private Gait RidingGait() => _ride.currentGait >= Gait.WALK ? _ride.currentGait : Gait.TROT;

    [HideFromIl2Cpp]
    private float RidingSpeed() => _ride.movementSpeed > 0f ? _ride.movementSpeed : ValueLibrary.i.gaitSpeeds[(int)RidingGait()];

    /// <summary>The changes of pace that the plan, the jumps and the gates ask for, nearest first.</summary>
    [HideFromIl2Cpp]
    private List<PaceChange> ScheduleChanges(SidescrollerObstacle? next)
    {
        if (_ride.selectedCourse.isEquitation)
            return ScheduleGates();

        var gait = RidingGait();
        var current = (Pace)(int)gait;
        var speed = RidingSpeed();
        var secondsPerChange = SecondsPerChange();
        var start = _ride.isJumping ? LandingDistance : 0f;
        var slowerStart = _ride.isJumping
            ? LandingDistance + PaceSchedule.ClearanceSeconds * speed
            : Math.Max(0f, _slowerHintsFrom - Time.time) * speed;
        var needs = new List<PaceNeed>();
        for (var obstacle = next; obstacle != null; obstacle = FollowingWithin(ScheduleDistance, obstacle))
        {
            var distance = _timing!.DistanceToTakeOff(obstacle, gait);
            if (distance > ScheduleDistance)
                break;
            if (obstacle == next && ShouldRest(obstacle) && _schedule.CanStop(current, distance, slowerStart, secondsPerChange))
                needs.Add(new PaceNeed(distance, new[] { Pace.Stand }, PaceReason.RestBeforeJump, 0f, JumpLimits.Describe(obstacle, 0f, _ride.currentMaxStrength, Pace.Trot).Suited[0]));
            else if (distance > 0f)
                needs.Add(new PaceNeed(distance, SuitedPaces(obstacle), PaceReason.ForJump, PaceSchedule.JumpPassage));
        }
        foreach (var gate in _ride.currentCourseGaitGates)
        {
            var distance = gate.transform.position.x - _timing!.HorseFront;
            if (distance > 0f && distance < ScheduleDistance)
                needs.Add(new PaceNeed(distance, new[] { (Pace)(int)gate.requiredGait }, PaceReason.ForGate, 0f));
        }
        needs.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        Pace? cruise = _plan.Target == Gait.NONE ? null : (Pace)(int)_plan.Target;
        var urgent = PaceNotice.IsUrgent(_ride.currentStrength, current, _ride.horse.Data.GetEndurance(true));
        var notice = _notice.SecondsUntil(cruise, current, Time.time, urgent) * speed;
        return _schedule.Changes(current, cruise, notice, secondsPerChange, start, slowerStart, needs);
    }

    /// <summary>In a Caprilli test each gate sets the pace to hold until the next one.</summary>
    [HideFromIl2Cpp]
    private List<PaceChange> ScheduleGates()
    {
        var gates = new List<(float Distance, Pace Pace)>();
        foreach (var gate in _ride.currentCourseGaitGates)
            gates.Add((gate.transform.position.x - _ride.horse.transform.position.x - RidingSpeed() * (PaceChangeDelay(_ride) + 0.2f), (Pace)(int)gate.requiredGait));
        gates.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        var changes = new List<PaceChange>();
        var pace = (Pace)(int)RidingGait();
        for (var i = 0; i < gates.Count; i++)
        {
            // Of the gates behind the horse only the last one counts.
            if (gates[i].Pace == pace || i + 1 < gates.Count && gates[i + 1].Distance <= 0f)
                continue;
            changes.Add(new PaceChange(Math.Max(0f, gates[i].Distance), gates[i].Pace, PaceReason.ForGate));
            pace = gates[i].Pace;
        }
        return changes;
    }

    /// <summary>
    /// The paces at which the horse can clear an obstacle with the strength it has. When none does,
    /// canter jumps highest. Empty when the pace makes no difference.
    /// </summary>
    [HideFromIl2Cpp]
    private List<Pace> SuitedPaces(SidescrollerObstacle obstacle)
    {
        var following = FollowingWithin(NoTimeForPaceChange, obstacle);
        var suited = new List<Pace>();
        var suitedForBoth = new List<Pace>();
        for (var gait = Gait.WALK; gait <= Gait.GALLOP; gait++)
        {
            if (!Suits(obstacle, gait))
                continue;
            suited.Add((Pace)(int)gait);
            if (following != null && Suits(following, gait))
                suitedForBoth.Add((Pace)(int)gait);
        }
        // The pace for the first jump of a combination has to do for the second as well, if one can.
        if (suitedForBoth.Count > 0)
            return suitedForBoth;
        if (suited.Count == 0 && _ride.currentStrength > JumpLimits.Cost(obstacle, Gait.CANTER, _ride.currentStrength) + 6f)
            suited.Add(Pace.Canter);
        return suited;
    }

    /// <summary>A horse with little confidence needs several presses for one change of pace.</summary>
    [HideFromIl2Cpp]
    private float SecondsPerChange() => SecondsPerPace + SecondsPerPress * (Math.Max(1, _ride.numTapsRequiredForGaitChange) - 1);

    /// <summary>Metres from the start of the ride.</summary>
    [HideFromIl2Cpp]
    private float PlaceOf(Component thing) => _ride.normalizedProgress * _length + thing.transform.position.x - _ride.horse.transform.position.x;

    /// <summary>Before the start, the jumps of a rolled course, which belong to no section of the track.</summary>
    [HideFromIl2Cpp]
    private List<float> PlacesOfRolledJumps()
    {
        var places = new List<float>();
        foreach (var obstacle in _ride.currentCourseObstacles)
        {
            if (obstacle != null && obstacle.GetComponentInParent<SidescrollerGroundElement>() == null)
                places.Add(PlaceOf(obstacle));
        }
        return places;
    }

    [HideFromIl2Cpp]
    private float EndOfTrack()
    {
        var section = _ride.currentForegroundElement;
        if (section == null)
            return 0f;
        while (section.nextGroundInstance != null)
            section = section.nextGroundInstance;
        return PlaceOf(section) + section.length;
    }

    [HideFromIl2Cpp]
    private PaceHint ChoosePace(SidescrollerObstacle? obstacle)
    {
        var gait = _ride.currentGait;
        if (Plugin.ScaryThings.Value && ChooseScaryPace(gait) is { } scary)
            return scary;

        var isResting = obstacle != null && _rest.IsResting && _ride.timestampCourseStart > 0f;
        if (Plugin.Pace.Value && !(isResting && gait <= Gait.STAND) && ChooseRunUp(obstacle) is { } runUp)
            return runUp;

        // The key against the horse's own pace change cancels it.
        if (
            Plugin.PaceWarnings.Value
            && gait >= Gait.WALK
            && _ride.showedGaitChangeWarning
            && !_ride.isExplosive
            && Time.time < _ride.timestampNextUnplannedGaitChange
            && !IsWelcome(_ride.unplannedGaitChangeFaster ? gait + 1 : gait - 1)
        )
            return _ride.unplannedGaitChangeFaster
                ? new PaceHint(PaceKey.Slower, Reason: Texts.WantsFaster, Holds: true)
                : new PaceHint(PaceKey.Faster, Reason: Texts.WantsSlower, Holds: true);

        if (!Plugin.Pace.Value)
            return default;

        if (gait <= Gait.STAND)
        {
            if (isResting)
                return default;
            // One hint from standing up to the first pace that the schedule wants.
            var first = _changes.Count > 0 && _changes[0].Distance <= 0f && _changes[0].Pace > Pace.Trot ? _changes[0].Pace : Pace.Trot;
            return new PaceHint(PaceKey.Faster, (Gait)(int)Reachable(first));
        }

        if (_changes.Count == 0)
            return default;
        var change = _changes[0];
        var seconds = change.Distance / RidingSpeed();
        var target = (Gait)(int)Reachable(change.Pace);
        if (seconds > PaceLeadSeconds || target == gait || TakesLastStepItself(target))
            return default;
        return new PaceHint(target > gait ? PaceKey.Faster : PaceKey.Slower, target, Describe(change.Reason), IsEarly: seconds > 0f);
    }

    /// <summary>Near a scary thing the game limits the pace, and a hint for more would never go away.</summary>
    [HideFromIl2Cpp]
    private Pace Reachable(Pace pace) => (Pace)Math.Min((int)pace, Math.Max((int)Pace.Walk, (int)_ride.maxGait));

    /// <summary>
    /// Whether the horse is about to change to the wanted pace by itself. A key press would then add a
    /// second step.
    /// </summary>
    [HideFromIl2Cpp]
    private bool TakesLastStepItself(Gait target) =>
        _ride.showedGaitChangeWarning
        && !_ride.isExplosive
        && Time.time < _ride.timestampNextUnplannedGaitChange
        && target == (_ride.unplannedGaitChangeFaster ? _ride.currentGait + 1 : _ride.currentGait - 1);

    /// <summary>Whether the pace the horse is about to choose by itself is as good as the one it has.</summary>
    [HideFromIl2Cpp]
    private bool IsWelcome(Gait gait)
    {
        if (gait < Gait.WALK || _ride.selectedCourse.isEquitation)
            return false;
        if (_changes.Count > 0 && _changes[0].Distance <= 0f)
            return _changes[0].Pace == (Pace)(int)gait;
        if (_plan.Target != Gait.NONE)
            return _plan.Target == gait;
        var next = NextObstacle();
        return next == null || Suits(next, gait);
    }

    /// <summary>
    /// Keeps the hint still: it appears only once it has been wanted for a moment, keeps its words
    /// while the same pace is wanted, and stays until the horse has nearly reached that pace.
    /// </summary>
    [HideFromIl2Cpp]
    private PaceHint Steady(PaceHint hint)
    {
        // The key has been pressed, and the horse is about to take the last step.
        var isLastStep = hint.Target == Gait.NONE ? hint.Key != PaceKey.BackUp : Math.Abs(hint.Target - _ride.currentGait) <= 1;
        if (Time.time < PaceChangeDue && isLastStep)
            hint = default;

        if (hint.Key != _steady.Key || hint.Target != _steady.Target || hint.Holds != _steady.Holds)
        {
            _steady = hint;
            _steadySince = Time.time;
            _steadyPresses = _ride.numTapsRequiredForGaitChange;
        }
        return Time.time >= _steadySince + SteadySeconds ? _steady : default;
    }

    [HideFromIl2Cpp]
    private static string Describe(PaceReason reason) =>
        reason switch
        {
            PaceReason.SaveTime => Texts.SaveTime,
            PaceReason.SaveStrength => Texts.SaveStrength,
            PaceReason.ForGate => Texts.ForGate,
            PaceReason.RestBeforeJump => Texts.RestBeforeJump,
            _ => Texts.ForJump,
        };

    /// <summary>What the horse has to do when it stands too close to a jump, or null when it does not.</summary>
    [HideFromIl2Cpp]
    private PaceHint? ChooseRunUp(SidescrollerObstacle? obstacle)
    {
        if (obstacle != _runUpFor)
        {
            _runUpFor = obstacle;
            _runUp.Reset();
        }
        if (obstacle == null || _ride.selectedCourse.isEquitation)
            return null;

        // Among the paces that suit the jump, the slowest needs the least room.
        var target = Pace.Trot;
        foreach (var pace in SuitedPaces(obstacle))
        {
            if (pace < Pace.Trot)
                continue;
            target = pace;
            break;
        }
        target = Reachable(target);
        var room = _timing!.DistanceToTakeOff(obstacle, (Gait)(int)target);
        var step = _runUp.Update(room, _schedule.Lead(Pace.Stand, target, SecondsPerChange()), (Pace)(int)_ride.currentGait, target, Time.time);
        return step switch
        {
            RunUp.Step.BackUp => new PaceHint(PaceKey.BackUp, Reason: Texts.MakeRoom),
            RunUp.Step.SpeedUp => new PaceHint(PaceKey.Faster, (Gait)(int)target, Texts.ForJump),
            RunUp.Step.Approach => default(PaceHint),
            _ => null,
        };
    }

    /// <summary>
    /// A worried horse can walk past a scary thing, but a panicking one cannot. While there is a
    /// distance at which it would panic, the horse has to stop where it is only curious and get
    /// praise there, because praise no longer helps once it is worried.
    /// </summary>
    [HideFromIl2Cpp]
    private PaceHint? ChooseScaryPace(Gait gait)
    {
        var thing = _ride.horse.currentlyScaryThing;
        if (thing == null || !thing.isActive || thing.area is not (Area.Notice or Area.Worry or Area.Overwhelming))
            return null;

        if (Fright.PanicDistance(thing, _ride.horse.Data.trust) <= 0f)
            return gait < Gait.WALK ? new PaceHint(PaceKey.Faster, Reason: Texts.WalkPast) : default(PaceHint);
        if (thing.area != Area.Notice)
            return new PaceHint(PaceKey.BackUp, Reason: Texts.TooClose);

        var distance = thing.transform.position.x - thing.thresholdWorry - _ride.horse.transform.position.x;
        if (gait > Gait.STAND)
            return distance < 1f ? new PaceHint(PaceKey.Slower, Reason: Texts.StopBeforeWorried) : null;
        // Stand still until praise has calmed the horse.
        return _ride.horse.mood == Mood.CURIOUS ? default(PaceHint) : null;
    }

    /// <summary>The pace changes a moment after the key press, later for a horse with less confidence.</summary>
    internal static float PaceChangeDelay(Sidescroller ride) => (100f - ride.horse.Data.trust) / 200f;

    [HideFromIl2Cpp]
    private bool Suits(SidescrollerObstacle obstacle, Gait gait) =>
        (obstacle.preferredGaits.Length == 0 || obstacle.preferredGaits.Contains(gait)) && JumpLimits.CanClear(obstacle, gait, _ride.currentStrength);

    /// <summary>Whether to stand still until the horse has the strength for the obstacle and those in a row with it.</summary>
    [HideFromIl2Cpp]
    private bool ShouldRest(SidescrollerObstacle next)
    {
        var endurance = _ride.horse.Data.GetEndurance(true);
        var riding = (Pace)(int)RidingGait();
        var secondsPerChange = SecondsPerChange();
        var jumps = new List<RestRule.Jump>();
        for (var obstacle = next; obstacle != null; obstacle = FollowingWithin(ScheduleDistance, obstacle))
        {
            jumps.Add(JumpLimits.Describe(obstacle, PlaceOf(obstacle), _ride.currentMaxStrength, riding));
        }
        // The game builds the track only a little ahead. Jumps of a row beyond that come from the map.
        var seenTo = Math.Max(jumps[^1].Place + 1f, EndOfTrack());
        foreach (var planned in _plannedJumps)
        {
            if (planned.Place > seenTo && planned.Place < jumps[0].Place + ScheduleDistance)
                jumps.Add(planned);
        }
        var row = RestRule.StrengthForRow(
            jumps,
            endurance,
            _ride.currentMaxStrength,
            pace => _schedule.RoomToRest(pace, secondsPerChange),
            ValueLibrary.i.gaitSpeeds
        );
        var wasResting = _rest.IsResting;
        var isResting = _rest.Update(next.Pointer, _ride.currentStrength, _ride.currentMaxStrength, endurance, row, jumps[0].Suited[0], _plan.HasTimeFor);
        if (isResting != wasResting)
            _log?.Event("rest", FormattableString.Invariant($"{(isResting ? "wanted" : "done")} strength={_ride.currentStrength:F1} last={row.ToLast:F1} clear={row.ToClear:F1} jumps={jumps.Count}"));
        return isResting;
    }

    [HideFromIl2Cpp]
    private SidescrollerObstacle? FollowingWithin(float gap, SidescrollerObstacle obstacle)
    {
        SidescrollerObstacle? following = null;
        var nearest = obstacle.transform.position.x + gap;
        var from = obstacle.transform.position.x;
        foreach (var candidate in _onPath)
        {
            if (candidate == null)
                continue;
            var x = candidate.transform.position.x;
            if (x <= from || x >= nearest)
                continue;
            nearest = x;
            following = candidate;
        }
        return following;
    }

    /// <summary>The closest obstacle on the horse's path that it can still jump.</summary>
    [HideFromIl2Cpp]
    private SidescrollerObstacle? NextObstacle()
    {
        SidescrollerObstacle? next = null;
        var nearest = float.PositiveInfinity;
        foreach (var obstacle in _onPath)
        {
            if (obstacle == null)
                continue;
            var position = obstacle.transform.position;
            if (position.x <= _ride.horse.transform.position.x || position.x >= nearest)
                continue;
            // Right after the take-off the horse is still in front of the obstacle it is jumping.
            if (_ride.isJumping && obstacle == _jumpedOver)
                continue;
            if (_ride.currentGait >= Gait.WALK && _timing!.DistanceToRefusal(obstacle) < 0f)
                continue;
            nearest = position.x;
            next = obstacle;
        }
        return next;
    }

    /// <summary>
    /// Finds the jumps on the player's path, on the track as it stands and on the map beyond it. On a
    /// live track piece the chosen way is always the first one, because the game swaps the two.
    /// </summary>
    [HideFromIl2Cpp]
    private void LookAhead()
    {
        if (Time.time < _nextLookAhead || _ride.courseFinished)
            return;
        _nextLookAhead = Time.time + 0.25f;

        _onPath.Clear();
        var standing = new List<float>();
        foreach (var obstacle in _ride.currentCourseObstacles)
        {
            if (obstacle == null)
                continue;
            var section = obstacle.GetComponentInParent<SidescrollerGroundElement>();
            if (section != null && !TrackPath.Contains(section, alternate: false, obstacle))
                continue;
            _onPath.Add(obstacle);
            if (section != null)
                standing.Add(PlaceOf(obstacle));
        }
        _jumpsAhead = _jumpMap.Ahead(_ride.normalizedProgress * _length, standing, EndOfTrack());
    }

    /// <summary>Compares the two paths of the fork the horse has reached, while the player can still switch.</summary>
    [HideFromIl2Cpp]
    private PathAdvantage AdvantageOfOtherPath()
    {
        var fork = ReachedFork;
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

    [HideFromIl2Cpp]
    private void ShowAction(Action action, float progress)
    {
        if (action == Action.Jump)
            _jump.Show(progress: progress);
        else
            _jump.Hide();
        Toggle(_select, action == Action.Select, Reason(_pathAdvantage == PathAdvantage.Faster ? Texts.FasterPath : Texts.EasierPath));
        Toggle(_praise, action == Action.Praise);
        _log?.Shown("action", action == Action.None ? "none" : action == Action.Jump && progress >= 1f ? "Jump now" : action.ToString());
    }

    [HideFromIl2Cpp]
    private void ShowPace(PaceHint pace)
    {
        var detail = pace.Target > Gait.STAND ? ": " + Lang.ge(pace.Target) : "";
        if (_steadyPresses > 1 && !pace.Holds)
            detail += $" ({_steadyPresses}x)";
        if (pace.Reason != null)
            detail += Reason(pace.Reason);
        var title = pace.Holds ? Texts.KeepPace : null;
        Toggle(_faster, pace.Key == PaceKey.Faster, detail, title);
        Toggle(_slower, pace.Key == PaceKey.Slower, detail, title);
        Toggle(_backUp, pace.Key == PaceKey.BackUp, detail);
        _log?.Shown("pace", pace.Key == PaceKey.None ? "none" : $"{pace.Key} {(pace.IsEarly ? "soon" : "now")} {pace.Target} {pace.Reason}");
    }

    [HideFromIl2Cpp]
    private static string Reason(string text) => $"\n<size=78%>{text}</size>";

    [HideFromIl2Cpp]
    private static void Toggle(Hint hint, bool visible, string detail = "", string? title = null)
    {
        if (visible)
            hint.Show(detail, title: title);
        else
            hint.Hide();
    }
}
