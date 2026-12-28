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
    /// <summary>How long before the take-off the jump hint appears and starts to fill its bar.</summary>
    private const float JumpLeadSeconds = 1.5f;

    /// <summary>
    /// A pace has to be reached before the take-off or the gate: time to react, time for each pace in
    /// between, and time in the new pace.
    /// </summary>
    private const float ReactionSeconds = 1f;
    private const float SecondsPerPace = 0.5f;
    private const float SettleSeconds = 0.8f;

    /// <summary>Room the horse needs in front of an obstacle to pick up speed again.</summary>
    private const float RunUpDistance = 3f;

    /// <summary>Without more room for this long, something behind the horse blocks its way.</summary>
    private const float BlockedSeconds = 2f;

    /// <summary>Obstacles closer together than this leave no room to rest, or to change the pace, in between.</summary>
    private const float NoTimeToRest = 12f;
    private const float NoTimeForPaceChange = 8f;

    /// <summary>
    /// After a landing the hind legs are still over the obstacle for a moment, and a horse that slows
    /// down there falls.
    /// </summary>
    private const float ClearanceSeconds = 0.6f;

    /// <summary>A faster pace is worth a hint only when the horse can keep it this long before the next jump.</summary>
    private const float WorthwhileStretchSeconds = 4f;

    /// <summary>Above this confidence praise after a pace change gains too little for another key press.</summary>
    private const int TrustWorthRaising = 50;

    /// <summary>How far ahead the strip looks.</summary>
    private const float ComingUpDistance = 35f;

    /// <summary>Strength the horse uses between resting and the jump, and the longest worthwhile rest in seconds.</summary>
    private const float StrengthForApproach = 3f;
    private const float LongestRest = 10f;

    /// <summary>The fork whose path the player can switch, set when the horse reaches or leaves it.</summary>
    internal static Fork? ReachedFork;

    /// <summary>When the pace change the player last asked for takes effect.</summary>
    internal static float PaceChangeDue;

    private Sidescroller _ride = null!;
    private SidescrollerTutorial _tutorial = null!;
    private ObstacleTiming? _timing;
    private RidePlan _plan = null!;
    private Forecast _forecast = null!;
    private TextBox _comingUp = null!;
    private readonly JumpTimings _timings = new();
    private bool _wasJumping;
    private SidescrollerObstacle? _jumpedOver;
    private float _slowerHintsFrom;
    private float _messageUntil;
    private RideLog? _log;
    private SidescrollerObstacle? _backingUpFrom;
    private float _mostRoom;
    private float _madeRoomAt;
    private bool _isResting;
    private SidescrollerObstacle? _restedFor;
    private Fork? _comparedFork;
    private bool _comparedAlternate;
    private PathAdvantage _pathAdvantage;

    /// <summary>Why RequiredGait asks for its pace.</summary>
    private string _reason = "";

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
        _tutorial = FindAnyObjectByType<SidescrollerTutorial>(FindObjectsInactive.Include);
        // The tutorial shows the same hints itself.
        if (_tutorial == null || _tutorial.gameObject.activeInHierarchy)
        {
            enabled = false;
            return;
        }

        _timing = new ObstacleTiming(_ride.horse);
        var game = DataManager.i;
        var horse = _ride.horse.Data;
        _plan = new RidePlan(
            new CourseLayout(_ride.selectedCourse, game.currentlySelectedCourseType, game.currentlySelectedCourseIndex, horse),
            horse
        );
        if (Plugin.RideLog.Value)
            _log = new RideLog(_ride, _plan);
        _forecast = new Forecast(_tutorial.hintFaster, _ride);
        _comingUp = new TextBox(_tutorial.hintFaster, transform, "RidingPrompts ComingUp");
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
        if (Keyboard.current?[Plugin.HelpKey.Value].wasPressedThisFrame == true)
            ChangeHelp();

        var next = NextObstacle();
        // The game also marks a refusing horse as jumping.
        var jumped = _ride.isJumping && !_wasJumping && !_ride.isFalling && _ride.currentGait >= Gait.WALK ? next : null;
        if (_wasJumping && !_ride.isJumping)
            _slowerHintsFrom = Time.time + ClearanceSeconds;
        _wasJumping = _ride.isJumping;
        if (jumped != null)
        {
            _jumpedOver = jumped;
            next = NextObstacle();
            var seconds = -_timing.DistanceToTakeOff(jumped, _ride.currentGait) / _ride.movementSpeed;
            _timings.Add(seconds, _ride.currentGait);
            _log?.AddJump(jumped, seconds);
        }

        _log?.Update();
        var canAct = Plugin.Help.Value != HelpLevel.Off && !_ride.isPaused && !_ride.courseFinished && _ride.allowPlayerInput && !_ride.isJumping && !_ride.isFalling;
        var obstacle = canAct ? next : null;
        var progress = 0f;
        // In a combination the next jump comes right after the landing, so its hint starts in the air.
        var inTheAir = _ride.isJumping && !_ride.isFalling && !_ride.isPaused && !_ride.courseFinished && Plugin.Help.Value != HelpLevel.Off;
        ShowAction(
            canAct ? ChooseAction(obstacle, out progress)
                : inTheAir && IsJumpNear(next, out progress) ? Action.Jump
                : Action.None,
            progress
        );
        var pace = canAct && Plugin.Help.Value == HelpLevel.Full && Time.time >= PaceChangeDue ? ChoosePace(obstacle) : default;
        ShowPace(pace);

        // The tip after the ride and the message about the help level use the same corner.
        var showComingUp = Plugin.ComingUp.Value && Plugin.Help.Value == HelpLevel.Full && !_ride.courseFinished && Time.time >= _messageUntil;
        _comingUp.Show(showComingUp ? DescribeComingUp() : "", atRightEdge: false);

        if (Time.time < _messageUntil)
        {
            _forecast.ShowOnly(Texts.HelpChanged(Plugin.Help.Value));
        }
        else if (_ride.courseFinished || Plugin.Help.Value != HelpLevel.Full || !Plugin.Forecast.Value)
        {
            _forecast.ShowOnly(_ride.courseFinished && Plugin.Help.Value != HelpLevel.Off ? _timings.Tip() : "");
        }
        else
        {
            // The pointer must not warn while a jump needs the pace, so it follows the hint.
            _forecast.Update(_plan, _plan.MustSlowDown && (pace.Key == PaceKey.Slower || !Plugin.Pace.Value));
        }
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

        if (IsJumpNear(obstacle, out var jumpProgress))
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
        var cue = -JumpWindow.For(_ride.currentGait).Cue;
        progress = 1f - Mathf.Max(0f, seconds - cue) / (JumpLeadSeconds - cue);
        return seconds < JumpLeadSeconds;
    }

    [HideFromIl2Cpp]
    private string DescribeComingUp()
    {
        var jumps = new List<JumpAhead>();
        var gait = _ride.currentGait >= Gait.WALK ? _ride.currentGait : Gait.TROT;
        var wanted = gait;
        for (var obstacle = NextObstacle(); obstacle != null; obstacle = FollowingWithin(ComingUpDistance, obstacle))
        {
            var distance = _timing!.DistanceToTakeOff(obstacle, gait);
            if (distance > ComingUpDistance)
                break;
            var suited = _ride.selectedCourse.isEquitation ? Gait.NONE : NearestSuitedGait(obstacle, FollowingWithin(NoTimeForPaceChange, obstacle), wanted);
            jumps.Add(new JumpAhead(distance, suited == Gait.NONE ? null : (Pace)(int)suited));
            if (suited != Gait.NONE)
                wanted = suited;
        }

        var parts = new List<string>();
        foreach (var step in ComingUp.Steps(jumps, (Pace)(int)gait))
        {
            var jump = Lang.gs("ui.riding.tutorial.jump");
            parts.Add(step.Pace is { } pace ? Lang.ge((Gait)(int)pace) : step.Jumps > 1 ? $"{jump} x{step.Jumps}" : jump);
        }
        return parts.Count == 0 ? "" : Texts.Next(string.Join(", ", parts));
    }

    [HideFromIl2Cpp]
    private (PaceKey Key, Gait Target, string Reason) ChoosePace(SidescrollerObstacle? obstacle)
    {
        var gait = _ride.currentGait;

        // The key against the horse's own pace change cancels it.
        if (
            Plugin.PaceWarnings.Value
            && _ride.showedGaitChangeWarning
            && !_ride.isExplosive
            && Time.time < _ride.timestampNextUnplannedGaitChange
        )
            return (_ride.unplannedGaitChangeFaster ? PaceKey.Slower : PaceKey.Faster, Gait.NONE, Texts.KeepPace);

        if (Plugin.ScaryThings.Value && ChooseScaryPace(gait) is { } scary)
            return scary;

        if (!Plugin.Pace.Value)
            return default;

        if (obstacle != null)
        {
            var distance = _timing!.DistanceToTakeOff(obstacle, Gait.CANTER);
            // Too close to pick up speed, usually after a refusal.
            if (gait <= Gait.STAND && distance < RunUpDistance && CanBackUpFrom(obstacle, distance))
                return (PaceKey.BackUp, Gait.NONE, Texts.MakeRoom);
        }

        if (gait == Gait.BACK_UP || gait == Gait.STAND)
            return obstacle != null && RequiredGait(obstacle) == Gait.STAND && _ride.timestampCourseStart > 0f ? default : (PaceKey.Faster, Gait.NONE, "");

        var required = RequiredGait(obstacle);
        return required < gait && Time.time < _slowerHintsFrom ? default : ToPace(gait, required, _reason);
    }

    /// <summary>
    /// Another obstacle behind the horse can block its way back. When backing up has not made room for
    /// a while, the horse has to go with the run-up it has.
    /// </summary>
    [HideFromIl2Cpp]
    private bool CanBackUpFrom(SidescrollerObstacle obstacle, float distance)
    {
        if (_backingUpFrom != obstacle || distance > _mostRoom + 0.1f)
        {
            _backingUpFrom = obstacle;
            _mostRoom = distance;
            _madeRoomAt = Time.time;
        }
        return Time.time < _madeRoomAt + BlockedSeconds;
    }

    /// <summary>
    /// A worried horse can walk past a scary thing, but a panicking one cannot. While there is a
    /// distance at which it would panic, the horse has to stop where it is only curious and get
    /// praise there, because praise no longer helps once it is worried.
    /// </summary>
    [HideFromIl2Cpp]
    private (PaceKey, Gait, string)? ChooseScaryPace(Gait gait)
    {
        var thing = _ride.horse.currentlyScaryThing;
        if (thing == null || !thing.isActive || thing.area is not (Area.Notice or Area.Worry or Area.Overwhelming))
            return null;

        if (Fright.PanicDistance(thing, _ride.horse.Data.trust) <= 0f)
            return gait < Gait.WALK ? (PaceKey.Faster, Gait.NONE, Texts.WalkPast) : (PaceKey.None, Gait.NONE, "");
        if (thing.area != Area.Notice)
            return (PaceKey.BackUp, Gait.NONE, Texts.TooClose);

        var distance = thing.transform.position.x - thing.thresholdWorry - _ride.horse.transform.position.x;
        if (gait > Gait.STAND)
            return distance < 1f ? (PaceKey.Slower, Gait.NONE, Texts.StopBeforeWorried) : null;
        // Stand still until praise has calmed the horse.
        return _ride.horse.mood == Mood.CURIOUS ? (PaceKey.None, Gait.NONE, "") : null;
    }

    [HideFromIl2Cpp]
    private Gait RequiredGait(SidescrollerObstacle? obstacle)
    {
        if (_ride.selectedCourse.isEquitation)
        {
            _reason = Texts.ForGate;
            return EquitationGait();
        }

        var nearest = float.PositiveInfinity;
        var required = Gait.NONE;
        foreach (var gate in _ride.currentCourseGaitGates)
        {
            var distanceToGate = gate.transform.position.x - _timing!.HorseFront;
            if (distanceToGate <= 0f || distanceToGate >= Math.Min(nearest, PaceLead(gate.requiredGait)))
                continue;
            nearest = distanceToGate;
            required = gate.requiredGait;
        }

        if (required != Gait.NONE)
        {
            _reason = Texts.ForGate;
            return required;
        }

        required = _plan.Target;
        _reason = required < _ride.currentGait ? Texts.SaveStrength : Texts.SaveTime;
        if (obstacle == null)
            return required;

        var distance = _timing!.DistanceToTakeOff(obstacle, _ride.currentGait);
        // A pace change this late would only spoil the take-off.
        if (_ride.currentGait >= Gait.WALK && distance < _ride.movementSpeed * (PaceChangeDelay(_ride) + 0.3f))
            return Gait.NONE;
        var gait = GaitForObstacle(obstacle, required == Gait.NONE ? _ride.currentGait : required);
        // A horse that stands to rest never comes closer to the take-off.
        var keepsResting = gait == Gait.STAND && _ride.currentGait <= Gait.STAND;
        var lead = PaceLead(gait);
        if (distance >= lead && !keepsResting)
        {
            var sprint = (distance - lead) / Math.Max(1f, _ride.movementSpeed);
            var isShortSprint = required > _ride.currentGait && gait < required && sprint < WorthwhileStretchSeconds;
            return !isShortSprint ? required
                : gait > _ride.currentGait ? gait
                : Gait.NONE;
        }
        // Close to the obstacle only a pace that the jump needs is worth a change, or one quick step up.
        if (gait == required && gait == _ride.currentGait + 1 && distance >= QuickStepLead(gait))
            return gait;
        if (gait != Gait.STAND && GaitForObstacle(obstacle, _ride.currentGait) == _ride.currentGait)
            return Gait.NONE;
        _reason = gait == Gait.STAND ? Texts.RestBeforeJump : Texts.ForJump;
        return gait;
    }

    /// <summary>The distance before an obstacle or a gate at which the hint about its pace appears.</summary>
    [HideFromIl2Cpp]
    private float PaceLead(Gait required)
    {
        var distance = ReactionSeconds * Math.Max(0f, _ride.movementSpeed) + DistanceToReach(_ride.currentGait, required);
        // A horse that rests needs room for a new run-up.
        return required == Gait.STAND ? distance + DistanceToReach(Gait.STAND, Gait.CANTER) : distance;
    }

    /// <summary>The least distance for one faster pace right after a landing, when the rider is alert.</summary>
    [HideFromIl2Cpp]
    private float QuickStepLead(Gait faster) => 0.4f * _ride.movementSpeed + ValueLibrary.i.gaitSpeeds[(int)faster];

    [HideFromIl2Cpp]
    private static float DistanceToReach(Gait from, Gait to)
    {
        var speeds = ValueLibrary.i.gaitSpeeds;
        var distance = SettleSeconds * speeds[(int)to];
        for (var gait = from; gait != to; )
        {
            gait += Math.Sign(to - gait);
            distance += SecondsPerPace * speeds[(int)gait];
        }
        return distance;
    }

    /// <summary>The pace changes a moment after the key press, later for a horse with less confidence.</summary>
    internal static float PaceChangeDelay(Sidescroller ride) => (100f - ride.horse.Data.trust) / 200f;

    /// <summary>In a Caprilli test each gate sets the pace to hold until the next one.</summary>
    [HideFromIl2Cpp]
    private Gait EquitationGait()
    {
        var horse = _ride.horse.transform.position.x;
        var reach = horse + _ride.movementSpeed * (PaceChangeDelay(_ride) + 0.2f);
        var latest = float.NegativeInfinity;
        var required = Gait.NONE;
        foreach (var gate in _ride.currentCourseGaitGates)
        {
            var x = gate.transform.position.x;
            if (x > reach || x <= latest)
                continue;
            latest = x;
            required = gate.requiredGait;
        }
        return required;
    }

    /// <summary>
    /// The pace closest to the wanted one that suits the obstacle and that the horse has the strength
    /// for. When it can clear the obstacle at no pace, canter jumps highest.
    /// </summary>
    [HideFromIl2Cpp]
    private Gait GaitForObstacle(SidescrollerObstacle obstacle, Gait wanted)
    {
        var strength = _ride.currentStrength;
        var cost = JumpLimits.Cost(obstacle, Gait.CANTER, strength);
        // The horse refuses a jump that costs more strength than it has left.
        if (strength < cost + 2f || ShouldRest(obstacle))
            return Gait.STAND;

        // The pace for the first jump of a combination has to do for the second as well, if one can.
        var nearest = NearestSuitedGait(obstacle, FollowingWithin(NoTimeForPaceChange, obstacle), wanted);
        if (nearest == Gait.NONE)
            nearest = NearestSuitedGait(obstacle, null, wanted);
        return nearest != Gait.NONE ? nearest : strength > cost + 6f ? Gait.CANTER : wanted;
    }

    [HideFromIl2Cpp]
    private Gait NearestSuitedGait(SidescrollerObstacle obstacle, SidescrollerObstacle? following, Gait wanted)
    {
        var nearest = Gait.NONE;
        foreach (var gait in obstacle.preferredGaits)
        {
            if (!Suits(obstacle, gait) || following != null && !Suits(following, gait))
                continue;
            if (nearest == Gait.NONE || Math.Abs(gait - wanted) < Math.Abs(nearest - wanted))
                nearest = gait;
        }
        return nearest;
    }

    [HideFromIl2Cpp]
    private bool Suits(SidescrollerObstacle obstacle, Gait gait) =>
        (obstacle.preferredGaits.Length == 0 || obstacle.preferredGaits.Contains(gait)) && JumpLimits.CanClear(obstacle, gait, _ride.currentStrength);

    /// <summary>
    /// Whether to stand still until the horse has the strength to clear the obstacle. A knocked fence
    /// costs as much as 16 seconds over the time limit of a competition.
    /// </summary>
    [HideFromIl2Cpp]
    private bool ShouldRest(SidescrollerObstacle obstacle)
    {
        if (_restedFor == obstacle)
            return false;
        var needed = StrengthNeededFrom(obstacle);
        var strength = _ride.currentStrength;
        var enough = Math.Min(needed + StrengthForApproach, _ride.currentMaxStrength);
        var seconds = (enough - strength) / PaceModel.Rate(Pace.Stand, _ride.horse.Data.GetEndurance(true));
        if (_isResting ? strength < enough : strength < needed && seconds < LongestRest && _plan.HasTimeFor(seconds))
            return _isResting = true;
        if (_isResting)
            _restedFor = obstacle;
        return _isResting = false;
    }

    /// <summary>The strength to clear an obstacle and the ones that follow it closely, as far as the horse can have it.</summary>
    [HideFromIl2Cpp]
    private float StrengthNeededFrom(SidescrollerObstacle first)
    {
        var needed = 0f;
        var spent = 0f;
        for (var obstacle = first; obstacle != null; obstacle = FollowingWithin(NoTimeToRest, obstacle))
        {
            var own = JumpLimits.StrengthNeeded(obstacle);
            if (own + spent <= _ride.currentMaxStrength)
                needed = Math.Max(needed, own + spent);
            spent += JumpLimits.Cost(obstacle, Gait.CANTER, own);
        }
        return needed;
    }

    [HideFromIl2Cpp]
    private SidescrollerObstacle? FollowingWithin(float gap, SidescrollerObstacle obstacle)
    {
        SidescrollerObstacle? following = null;
        var nearest = obstacle.transform.position.x + gap;
        foreach (var candidate in _ride.currentCourseObstacles)
        {
            if (candidate == null)
                continue;
            var x = candidate.transform.position.x;
            if (x <= obstacle.transform.position.x || x >= nearest || !IsOnPath(candidate))
                continue;
            nearest = x;
            following = candidate;
        }
        return following;
    }

    [HideFromIl2Cpp]
    private (PaceKey, Gait, string) ToPace(Gait current, Gait required, string reason)
    {
        if (required == Gait.NONE || required == current)
            return default;
        if (required < current)
            return (PaceKey.Slower, required, reason);
        return _ride.maxGait > current ? (PaceKey.Faster, required, reason) : default;
    }

    /// <summary>The closest obstacle on the horse's path that it can still jump.</summary>
    [HideFromIl2Cpp]
    private SidescrollerObstacle? NextObstacle()
    {
        SidescrollerObstacle? next = null;
        var nearest = float.PositiveInfinity;
        foreach (var obstacle in _ride.currentCourseObstacles)
        {
            if (obstacle == null)
                continue;
            var position = obstacle.transform.position;
            if (position.x <= _ride.horse.transform.position.x || position.x >= nearest)
                continue;
            // Right after the take-off the horse is still in front of the obstacle it is jumping.
            if (_ride.isJumping && obstacle == _jumpedOver)
                continue;
            if (!IsOnPath(obstacle))
                continue;
            if (_ride.currentGait >= Gait.WALK && _timing!.DistanceToRefusal(obstacle) < 0f)
                continue;
            nearest = position.x;
            next = obstacle;
        }
        return next;
    }

    /// <summary>On a live track piece the chosen way is always the first one, because the game swaps the two.</summary>
    [HideFromIl2Cpp]
    private static bool IsOnPath(SidescrollerObstacle obstacle)
    {
        var element = obstacle.GetComponentInParent<SidescrollerGroundElement>();
        return element == null || TrackPath.Contains(element, alternate: false, obstacle);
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
    }

    [HideFromIl2Cpp]
    private void ShowPace((PaceKey Key, Gait Target, string Reason) pace)
    {
        var detail = pace.Target > Gait.STAND ? ": " + Lang.ge(pace.Target) : "";
        if (!string.IsNullOrEmpty(pace.Reason))
            detail += Reason(pace.Reason);
        Toggle(_faster, pace.Key == PaceKey.Faster, detail);
        Toggle(_slower, pace.Key == PaceKey.Slower, detail);
        Toggle(_backUp, pace.Key == PaceKey.BackUp, detail);
    }

    [HideFromIl2Cpp]
    private static string Reason(string text) => $"\n<size=78%>{text}</size>";

    [HideFromIl2Cpp]
    private static void Toggle(Hint hint, bool visible, string detail = "")
    {
        if (visible)
            hint.Show(detail);
        else
            hint.Hide();
    }
}
