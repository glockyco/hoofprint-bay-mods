using System;
using System.Collections.Generic;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// Reads the running ride: where the horse is on the planned course, what stands in front of it and
/// when it jumps.
/// </summary>
internal sealed class RideWatch
{
    /// <summary>A planned jump and the one on the track are the same when they are this close.</summary>
    private const float SamePlace = 4f;

    private readonly Sidescroller _ride;
    private readonly ObstacleTiming _timing;
    private readonly List<SidescrollerObstacle> _onPath = new();
    private readonly List<float> _standing = new();
    private float _nextLook;
    private bool _wasJumping;
    private SidescrollerObstacle? _jumpedOver;
    private float _obeysFrom;
    private Pace _fastest = Pace.Gallop;
    private float _correction;
    private float _landsAt = float.NegativeInfinity;
    private float _calmFrom = float.NegativeInfinity;

    public RideWatch(Sidescroller ride)
    {
        _ride = ride;
        _timing = new ObstacleTiming(ride.horse);
    }

    /// <summary>The place on the planned course, the pace and the strength.</summary>
    public RideState State { get; private set; }

    /// <summary>
    /// The same with the pace that the horse is about to have, because the player has already pressed the
    /// key or because the horse makes its own change after the landing.
    /// </summary>
    public RideState Soon
    {
        get
        {
            var pace = Time.time < RidePrompts.PaceChangeDue ? RidePrompts.PaceAskedFor : State.Pace;
            return State with { Pace = Announced?.After(pace, _fastest) ?? pace };
        }
    }

    /// <summary>What the horse has announced to do by itself, or null. The game takes it back when the horse has done it or was stopped.</summary>
    public OwnChange? Announced =>
        _ride.showedGaitChangeWarning && !_ride.isExplosive
            ? new OwnChange(_ride.unplannedGaitChangeFaster, _ride.timestampNextUnplannedGaitChange - Time.time, _calmFrom - Time.time)
            : null;

    /// <summary>Where the horse was stopped when it backed up.</summary>
    public WayBack WayBack { get; } = new();

    /// <summary>The metres by which the track differs from the plan. Large values mean a wrong plan.</summary>
    public float Correction => _correction;

    /// <summary>The jump in front of the horse that it can still take, or null.</summary>
    public SidescrollerObstacle? Next { get; private set; }

    /// <summary>The obstacle the horse has taken off for in this frame, or null.</summary>
    public SidescrollerObstacle? Jumped { get; private set; }

    /// <summary>The seconds between the game's own take-off point and that take-off. Negative when it came early.</summary>
    public float JumpedAfter { get; private set; }

    /// <summary>The pace and the strength one frame ago, because a mistake changes both at once.</summary>
    public RideState Before { get; private set; }

    /// <summary>The seconds until the horse can change its pace without falling.</summary>
    public float Busy => Math.Max(_ride.isJumping || _ride.isFalling ? 0.1f : 0f, _obeysFrom - Time.time);

    /// <summary>The horse refuses, balks or stops by itself, and ignores all keys. The game marks it as jumping, although it stands.</summary>
    public bool IsBalking => _ride.isJumping && _ride.currentGait <= Gait.STAND;

    public float SecondsSinceStart => _ride.timestampCourseStart > 0f ? Time.time - _ride.timestampCourseStart : 0f;

    public RideProgress Progress => new(State, SecondsSinceStart, _ride.knocks.Count, _ride.refusals.Count, _ride.falls.Count, _ride.missedGates.Count);

    /// <summary>The jumps on the part of the track that stands, on the progress bar.</summary>
    public IReadOnlyList<float> StandingOnBar => _standing;

    public void Update(Course course, float lengthOnBar)
    {
        _fastest = course.Fastest;
        LookAhead(lengthOnBar);
        Before = State;
        // A late jump may begin behind the point where the horse would refuse. The fence is then no longer the
        // next one, although it was in the frame before.
        var approached = Next;
        Next = FindNext();
        // The game also marks a refusing horse as jumping.
        Jumped = _ride.isJumping && !_wasJumping && !_ride.isFalling && _ride.currentGait >= Gait.WALK ? (approached != null ? approached : Next) : null;
        _wasJumping = _ride.isJumping;
        if (Jumped != null)
        {
            JumpedAfter = -_timing.DistanceToTakeOff(Jumped, _ride.currentGait) / _ride.movementSpeed;
            _obeysFrom = Time.time + RideRules.ReadySeconds(Jumped.idealAirtime, _ride.horse.Data.trust);
            _landsAt = Time.time + RideRules.FlightSeconds(Jumped.idealAirtime);
            _jumpedOver = Jumped;
            Next = FindNext();
        }

        // The game sets its own timestamp at the take-off and again after the landing.
        _calmFrom = Math.Max(_landsAt, _ride.timestampLastObstacleInteraction) + RideRules.OwnChangePause;

        var covered = _ride.movingGroundStartPos.x - _ride.movingGround.position.x;
        if (Next != null)
            Correct(course, covered);
        State = new RideState(Math.Max(0f, covered + _correction), (Pace)(int)_ride.currentGait, _ride.currentStrength);
        WayBack.Update(State, Soon.Pace);
    }

    /// <summary>The seconds until the key for an obstacle is due, at the present pace.</summary>
    public float SecondsToKey(SidescrollerObstacle obstacle)
    {
        var gait = _ride.currentGait >= Gait.WALK ? _ride.currentGait : Gait.TROT;
        var speed = _ride.currentGait >= Gait.WALK && _ride.movementSpeed > 0f ? _ride.movementSpeed : RideRules.Speed(Pace.Trot);
        // A change that is due comes before the take-off, and then the horse has another pace for the jump.
        if (Announced is { Seconds: <= 0f } own && Soon.Pace is >= Pace.Walk and var soon && own.MadeIn < _timing.DistanceToTakeOff(obstacle, gait) / speed)
            (gait, speed) = ((Gait)(int)soon, RideRules.Speed(soon));
        return _timing.DistanceToTakeOff(obstacle, gait) / speed + FenceReader.Read(obstacle, 0f).Try((Pace)(int)gait, _ride.currentStrength).Key.Cue;
    }

    /// <summary>The obstacles in front of the horse, nearest first, as far as the track stands.</summary>
    public List<SidescrollerObstacle> Ahead()
    {
        var ahead = new List<SidescrollerObstacle>();
        if (Next == null)
            return ahead;
        var from = Next.transform.position.x;
        foreach (var obstacle in _onPath)
        {
            if (obstacle != null && obstacle.transform.position.x >= from)
                ahead.Add(obstacle);
        }
        ahead.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        return ahead;
    }

    /// <summary>Metres from the start on the progress bar.</summary>
    public float OnBar(Component thing, float lengthOnBar) =>
        _ride.normalizedProgress * lengthOnBar + thing.transform.position.x - _ride.horse.transform.position.x;

    /// <summary>How far the game has built the track, on the progress bar.</summary>
    public float EndOfTrack(float lengthOnBar)
    {
        var section = _ride.currentForegroundElement;
        if (section == null)
            return 0f;
        while (section.nextGroundInstance != null)
            section = section.nextGroundInstance;
        return OnBar(section, lengthOnBar) + section.length;
    }

    /// <summary>Lines the plan up with the next obstacle on the track, whatever the horse has done before.</summary>
    private void Correct(Course course, float covered)
    {
        var place = covered + Next!.transform.position.x - _ride.horse.transform.position.x;
        var nearest = SamePlace;
        foreach (var jump in course.Jumps)
        {
            var difference = jump.Place - place;
            if (Math.Abs(difference) >= Math.Abs(nearest))
                continue;
            nearest = difference;
            _correction = difference;
        }
    }

    /// <summary>
    /// Finds the jumps on the player's path. On a live track piece the chosen way is always the first
    /// one, because the game swaps the two.
    /// </summary>
    private void LookAhead(float lengthOnBar)
    {
        if (Time.time < _nextLook)
            return;
        _nextLook = Time.time + 0.25f;
        _onPath.Clear();
        _standing.Clear();
        foreach (var obstacle in _ride.currentCourseObstacles)
        {
            if (obstacle == null)
                continue;
            var section = obstacle.GetComponentInParent<SidescrollerGroundElement>();
            if (section != null && !TrackPath.Contains(section, alternate: false, obstacle))
                continue;
            _onPath.Add(obstacle);
            if (section != null)
                _standing.Add(OnBar(obstacle, lengthOnBar));
        }
    }

    private SidescrollerObstacle? FindNext()
    {
        SidescrollerObstacle? next = null;
        var nearest = float.PositiveInfinity;
        var horse = _ride.horse.transform.position.x;
        foreach (var obstacle in _onPath)
        {
            if (obstacle == null)
                continue;
            var x = obstacle.transform.position.x;
            if (x <= horse || x >= nearest)
                continue;
            // Right after the take-off the horse is still in front of the obstacle it is jumping.
            if (_ride.isJumping && obstacle == _jumpedOver)
                continue;
            if (_ride.currentGait >= Gait.WALK && _timing.DistanceToRefusal(obstacle) < 0f)
                continue;
            nearest = x;
            next = obstacle;
        }
        return next;
    }
}
