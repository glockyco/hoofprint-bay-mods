using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>How far a ride has come.</summary>
internal readonly record struct RideProgress(RideState State, float Seconds, int Knocks, int Refusals, int Falls, int MissedGates);

/// <summary>
/// Rides a course by the game's rules. The rider only does what he is told, a little late, and the
/// horse needs several presses, refuses or changes its pace by itself as its trust decides.
/// </summary>
internal sealed class SimulatedRide
{
    private const float LongestRide = 900f;

    /// <summary>How often a rider who is warned stops the horse from changing its pace.</summary>
    private const double HoldsTheHorse = 0.7;
    private const float SecondsBetweenPresses = 0.2f;

    private readonly Course _course;
    private readonly Rider _rider;
    private readonly Random _random;

    /// <summary>The next pace to change to right now, or null, for a state and the time of the ride.</summary>
    private readonly Func<RideState, float, Pace?> _advice;

    public SimulatedRide(Course course, Rider rider, Random random, Func<RideState, float, Pace?> advice)
    {
        (_course, _rider, _random, _advice) = (course, rider, random, advice);
        State = new RideState(0f, Pace.Stand, rider.MaxStrength);
    }

    /// <summary>Goes on with a ride that has already begun.</summary>
    public void Continue(in RideProgress progress)
    {
        State = progress.State;
        (Seconds, Knocks, Refusals, Falls, MissedGates) = (progress.Seconds, progress.Knocks, progress.Refusals, progress.Falls, progress.MissedGates);
    }

    /// <summary>From seeing a key that is due to pressing it.</summary>
    public float Lateness { get; init; } = 0.25f;

    public float Tick { get; init; } = 0.05f;

    /// <summary>Notes what happens, or null to save the effort.</summary>
    public List<string>? Story { get; init; }

    public RideState State { get; private set; }

    /// <summary>The seconds until the horse can change its pace after a take-off.</summary>
    public float Busy { get; private set; }

    /// <summary>The horse has the last key press and is about to change its pace.</summary>
    public bool IsChanging { get; private set; }

    public float Seconds { get; private set; }

    public int Knocks { get; private set; }

    public int Refusals { get; private set; }

    public int Falls { get; private set; }

    public int MissedGates { get; private set; }

    public bool IsOutOfStrength { get; private set; }

    public bool HasArrived { get; private set; }

    /// <summary>Whether the game counts the ride as a success.</summary>
    public bool Succeeded =>
        HasArrived
        && (
            _course.Goal == PaceGoal.Fastest
            || Knocks < RideRules.FailingKnocks
                && Refusals < RideRules.FailingRefusals
                && Falls < RideRules.FailingFalls
                && MissedGates < RideRules.FailingGates
                && (_course.TimeLimit <= 0f || Seconds <= _course.TimeLimit)
        );

    public SimulatedRide Finish()
    {
        var nextJump = _course.NextJump(State.Place);
        var nextGate = 0;
        while (nextGate < _course.Gates.Count && _course.Gates[nextGate].Place < State.Place)
            nextGate++;
        var clear = 0f;
        var target = Pace.Stand;
        var (pressAt, presses, changeAt) = (float.NaN, 0, float.NaN);
        var whimAt = NextWhim();
        for (; Seconds < LongestRide; Seconds += Tick)
        {
            Busy = Math.Max(0f, Busy - Tick);
            clear -= Tick;
            if (State.Place >= _course.Length)
            {
                HasArrived = true;
                return this;
            }
            if (State.Strength <= 0f && Busy <= 0f)
            {
                IsOutOfStrength = true;
                Note("out of strength");
                return this;
            }

            var wanted = _advice(State, Seconds);
            if (wanted is { } pace && !IsChanging && Busy <= 0f)
            {
                if (float.IsNaN(pressAt))
                    (pressAt, presses) = (Seconds + Lateness * (0.7f + 0.6f * (float)_random.NextDouble()), 0);
                if (Seconds >= pressAt)
                {
                    var (least, most) = RideRules.Presses(_rider.Trust);
                    pressAt += SecondsBetweenPresses;
                    if (++presses >= _random.Next(least, most + 1))
                        (target, IsChanging, changeAt, pressAt) = (pace, true, Seconds + RideRules.ChangeDelay(_rider.Trust), float.NaN);
                }
            }
            else
            {
                pressAt = float.NaN;
            }

            if (IsChanging && Seconds >= changeAt)
            {
                IsChanging = false;
                if (Busy <= 0f)
                {
                    if (target < State.Pace && clear > 0f)
                    {
                        Falls++;
                        Note("FALL");
                    }
                    State = State with { Pace = target };
                    Note(target.ToString());
                }
            }
            if (Seconds >= whimAt && Busy <= 0f)
            {
                FollowOwnIdea();
                whimAt = NextWhim();
            }

            Move();
            while (nextGate < _course.Gates.Count && State.Place >= _course.Gates[nextGate].Place)
            {
                if (_course.Gates[nextGate++].Pace != State.Pace && !_course.HoldsGatePace)
                {
                    MissedGates++;
                    Note("MISSED GATE");
                }
            }
            if (nextJump < _course.Jumps.Count && State.Pace >= Pace.Walk && Busy <= 0f && State.Place >= _course.Jumps[nextJump].TakeOffAt(State.Pace))
            {
                if (TakeOff(_course.Jumps[nextJump]))
                {
                    clear = RideRules.ClearSeconds(_course.Jumps[nextJump].Airtime);
                    nextJump++;
                }
                IsChanging = false;
            }
        }
        return this;
    }

    private void Move()
    {
        var speed = Busy > 0f ? RideRules.FlightSpeed(State.Pace) : RideRules.Speed(State.Pace);
        State = new RideState(
            Math.Max(0f, State.Place + speed * Tick),
            State.Pace,
            Math.Min(_rider.MaxStrength, State.Strength + RideRules.Rate(State.Pace, _rider.Endurance) * Tick)
        );
    }

    /// <returns>Whether the horse jumped.</returns>
    private bool TakeOff(in Jump jump)
    {
        var cost = jump.Cost(State.Pace, State.Strength);
        if (State.Strength < cost || _rider.Trust < RideRules.ConfidentTrust && _random.NextDouble() < RideRules.RefusalChance)
        {
            Refusals++;
            Note("REFUSAL");
            State = State with { Pace = Pace.Stand, Place = State.Place - 0.4f };
            Busy = 1.5f;
            return false;
        }
        if (jump.StrengthNeeded(State.Pace) > State.Strength)
        {
            Knocks++;
            Note($"KNOCK needs {jump.StrengthNeeded(State.Pace)}");
        }
        Busy = RideRules.FlightSeconds(jump.Airtime);
        State = State with { Strength = State.Strength - cost };
        return true;
    }

    private void FollowOwnIdea()
    {
        if (State.Pace < Pace.Walk || _random.NextDouble() < HoldsTheHorse)
            return;
        var pace = (Pace)Math.Clamp((int)State.Pace + (_random.Next(2) == 0 ? 1 : -1), (int)Pace.Walk, (int)_course.Fastest);
        if (pace == State.Pace)
            return;
        State = State with { Pace = pace };
        Note($"own idea: {pace}");
    }

    private float NextWhim()
    {
        if (_rider.Trust >= 98f)
            return float.PositiveInfinity;
        var least = Math.Max(4f, _rider.Trust / 4f - 15f);
        var most = Math.Max(10f, _rider.Trust / 4f - 2f);
        return Seconds + least + (most - least) * (float)_random.NextDouble();
    }

    private void Note(string what) => Story?.Add(FormattableString.Invariant($"{Seconds:F1} s {State.Place:F0} m {State.Pace} strength {State.Strength:F1}: {what}"));
}
