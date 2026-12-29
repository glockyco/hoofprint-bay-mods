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
    private const float SecondsToNotice = 1.5f;

    private readonly Course _course;
    private readonly Rider _rider;
    private readonly Random _random;

    /// <summary>The next pace to change to right now, or null, for the time of the ride.</summary>
    private readonly Func<SimulatedRide, float, Pace?> _advice;

    /// <summary>The seconds until the horse has landed, and until its hind legs are past the fence.</summary>
    private float _flight;
    private float _clear;

    /// <summary>When the last jump, fall or refusal is long enough ago for the horse's own change.</summary>
    private float _calmFrom;

    /// <summary>When the horse changes its pace by itself, in which direction, and whether it has shown it.</summary>
    private float _whimAt;
    private bool _isWhimFaster;
    private bool _isAnnounced;
    private readonly SimulatedFear _fear;
    private Pace _target;

    public SimulatedRide(Course course, Rider rider, Random random, Func<SimulatedRide, float, Pace?> advice)
    {
        (_course, _rider, _random, _advice) = (course, rider, random, advice);
        _fear = new SimulatedFear(course, rider.Trust, random);
        State = new RideState(0f, Pace.Stand, rider.MaxStrength);
    }

    /// <summary>Goes on with a ride that has already begun.</summary>
    public void Continue(in RideProgress progress)
    {
        State = progress.State;
        _fear.StartAt(State.Place);
        (Seconds, Knocks, Refusals, Falls, MissedGates) = (progress.Seconds, progress.Knocks, progress.Refusals, progress.Falls, progress.MissedGates);
    }

    /// <summary>From the advice to the first press.</summary>
    public float Lateness { get; init; } = 0.2f;

    /// <summary>The share of hints that the rider does not notice at first.</summary>
    public double Overlooks { get; init; }

    /// <summary>The advice also answers what the horse announces. Otherwise the rider holds it by chance.</summary>
    public bool HeedsWarnings { get; init; }

    /// <summary>What the horse is about to do by itself, or null.</summary>
    public OwnChange? Announced => _isAnnounced ? new OwnChange(_isWhimFaster, _whimAt - Seconds, _calmFrom - Seconds) : null;

    public float Tick { get; init; } = 0.05f;

    /// <summary>Notes what happens, or null to save the effort.</summary>
    public List<string>? Story { get; init; }

    public RideState State { get; private set; }

    /// <summary>The same with the pace that the horse is about to have.</summary>
    public RideState Soon
    {
        get
        {
            var pace = IsChanging ? _target : State.Pace;
            return State with { Pace = Announced?.After(pace, _course.Fastest) ?? pace };
        }
    }

    /// <summary>The seconds until a key may be pressed after a take-off.</summary>
    public float Busy { get; private set; }

    /// <summary>The horse has the last key press and is about to change its pace.</summary>
    public bool IsChanging { get; private set; }

    public float Seconds { get; private set; }

    public int Knocks { get; private set; }

    public int Refusals { get; private set; }

    public int Falls { get; private set; }

    /// <summary>Falls because the horse slowed down before its hind legs were clear, which no hint may cause.</summary>
    public int FallsFromHaste { get; private set; }

    public int MissedGates { get; private set; }

    /// <summary>The keys that the rider has pressed.</summary>
    public int Presses { get; private set; }

    /// <summary>A place that the horse cannot back up past, although no plan knows it.</summary>
    public float HiddenStop { get; init; }

    public bool IsOutOfStrength { get; private set; }

    public bool HasArrived { get; private set; }

    /// <summary>The horse has run away from something scary.</summary>
    public bool HasBolted => _fear.HasBolted;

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
        var (pressAt, presses, changeAt) = (float.NaN, 0, float.NaN);
        var (pressedAt, wentFaster) = (float.NegativeInfinity, false);
        PlanWhim();
        for (; Seconds < LongestRide; Seconds += Tick)
        {
            Busy = Math.Max(0f, Busy - Tick);
            _flight = Math.Max(0f, _flight - Tick);
            _clear = Math.Max(0f, _clear - Tick);
            if (State.Place >= _course.Length)
            {
                HasArrived = true;
                return this;
            }
            if (State.Strength <= 0f && _flight <= 0f)
            {
                IsOutOfStrength = true;
                Note("out of strength");
                return this;
            }

            State = _fear.Update(State, Seconds, _flight <= 0f);
            if (HasBolted)
            {
                Note("BOLTED");
                return this;
            }
            if (_fear.Balks)
            {
                Note("BALKS");
                (Busy, IsChanging, _flight) = (Scare.BalkSeconds, false, Scare.BalkSeconds);
            }

            Announce();
            var wanted = _advice(this, Seconds);
            if (_fear.HasToWait)
                (wanted, IsChanging) = (null, false);
            if (_fear.IsTense && wanted > Soon.Pace)
                wanted = null;
            if (wanted is { } pace)
            {
                if (float.IsNaN(pressAt))
                {
                    // The next step of the same change is only another tap.
                    var goesOn = Seconds < pressedAt + 2f * SecondsBetweenPresses && pace > Soon.Pace == wentFaster;
                    var late = goesOn ? Math.Min(Lateness, SecondsBetweenPresses) : Lateness;
                    (pressAt, presses) = (Seconds + late * (0.7f + 0.6f * (float)_random.NextDouble()) + (!goesOn && _random.NextDouble() < Overlooks ? SecondsToNotice : 0f), 0);
                }
                if (Seconds >= pressAt && !IsChanging)
                {
                    var (least, most) = RideRules.Presses(_rider.Trust);
                    pressAt += SecondsBetweenPresses;
                    Presses++;
                    Note($"key {(pace > Soon.Pace ? "faster" : "slower")}");
                    (pressedAt, wentFaster) = (Seconds, pace > Soon.Pace);
                    if (wentFaster)
                        _fear.Press();
                    if (Announced is { Seconds: > 0f } whim && whim.IsFaster != wentFaster)
                    {
                        // This key only keeps the pace.
                        PlanWhim();
                        pressAt = float.NaN;
                    }
                    // In the air the horse ignores the key.
                    else if (_flight <= 0f && ++presses >= _random.Next(least, most + 1))
                        (_target, IsChanging, changeAt, pressAt) = (StepFrom(State.Pace, wentFaster), true, Seconds + RideRules.ChangeDelay(_rider.Trust), float.NaN);
                }
            }
            else
            {
                pressAt = float.NaN;
                // The hint has gone out, so the rider has to notice the next one anew.
                if (!IsChanging)
                    pressedAt = float.NegativeInfinity;
            }

            if (IsChanging && Seconds >= changeAt)
            {
                IsChanging = false;
                if (_clear > 0f && _target < State.Pace)
                {
                    Falls++;
                    FallsFromHaste++;
                    Note("FALL");
                    State = State with { Pace = Pace.Stand };
                    Busy = 2f;
                }
                else if (_flight <= 0f)
                {
                    State = State with { Pace = _target };
                    Note(_target.ToString());
                }
            }
            if (Seconds >= _whimAt && Seconds >= _calmFrom && Busy <= 0f)
            {
                FollowOwnIdea();
                PlanWhim();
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
            if (nextJump < _course.Jumps.Count && State.Pace >= Pace.Walk && _flight <= 0f && State.Place >= _course.Jumps[nextJump].TakeOffAt(State.Pace))
            {
                if (TakeOff(_course.Jumps[nextJump]))
                {
                    nextJump++;
                }
                IsChanging = false;
            }
        }
        return this;
    }

    private void Move()
    {
        if (State.Pace == Pace.BackUp && StopBehind(State.Place) is var stop && State.Place <= stop)
            State = State with { Pace = Pace.Stand, Place = Math.Min(stop + 0.1f, State.Place + 0.2f) };
        var speed = _flight > 0f && State.Pace >= Pace.Walk ? RideRules.FlightSpeed(State.Pace) : RideRules.Speed(State.Pace);
        State = new RideState(
            Math.Max(0f, State.Place + speed * Tick),
            State.Pace,
            Math.Min(_rider.MaxStrength, State.Strength + RideRules.Rate(State.Pace, _rider.Endurance) * Tick)
        );
    }

    /// <summary>What a horse that backs up runs into.</summary>
    private float StopBehind(float place)
    {
        var stop = place >= HiddenStop - 1f ? HiddenStop : 0f;
        var next = _course.NextJump(place);
        return next > 0 ? Math.Max(stop, _course.Jumps[next - 1].BackLimit - 0.1f) : stop;
    }

    /// <returns>Whether the horse jumped.</returns>
    private bool TakeOff(in Jump jump)
    {
        var cost = jump.Cost(State.Pace, State.Strength);
        if (State.Strength < cost || jump.IsRefusedAt(State.Pace) || _rider.Trust < RideRules.ConfidentTrust && _random.NextDouble() < RideRules.RefusalChance)
        {
            Refusals++;
            Note("REFUSAL");
            // Without a jump it walks on to the point of refusal and stays there.
            State = State with { Pace = Pace.Stand, Place = jump.IsRefusedAt(State.Pace) ? Math.Max(State.Place, jump.RefusedAt) : Math.Max(0f, State.Place - 0.4f) };
            Busy = 1.5f;
            _calmFrom = Seconds + Busy + RideRules.OwnChangePause;
            return false;
        }
        var flight = jump.Try(State.Pace, State.Strength);
        var isMissed = _random.NextDouble() < flight.ChanceOfMissing;
        if (isMissed && flight.Falls)
        {
            Falls++;
            Note($"FALLS over it, needs {jump.StrengthNeeded(State.Pace)}");
            State = new RideState(jump.AfterFall, Pace.Stand, Math.Max(0.1f, State.Strength - cost));
            (Busy, _flight, _clear) = (RideRules.FallSeconds, RideRules.FallSeconds, 0f);
            _calmFrom = Seconds + Busy + RideRules.OwnChangePause;
            return true;
        }
        if (isMissed)
        {
            Knocks++;
            Note($"KNOCK needs {jump.StrengthNeeded(State.Pace)}");
        }
        _flight = RideRules.FlightSeconds(jump.Airtime);
        _calmFrom = Seconds + _flight + RideRules.OwnChangePause;
        _clear = RideRules.ClearSeconds(jump.Airtime);
        Busy = RideRules.ReadySeconds(jump.Airtime, _rider.Trust);
        State = State with { Strength = State.Strength - cost };
        return true;
    }

    /// <summary>What the horse does by itself from time to time, if the rider does not stop it.</summary>
    private void FollowOwnIdea()
    {
        if (_rider.Temper == Temper.Explosive)
        {
            State = State with { Pace = _course.Fastest };
            Note("breaks into a gallop");
            return;
        }
        if (_rider.Trust < RideRules.ConfidentTrust)
        {
            if (State.Pace == Pace.Stand)
                return;
            State = State with { Pace = Pace.Stand };
            (Busy, _flight, IsChanging) = (Scare.BalkSeconds, Scare.BalkSeconds, false);
            Note("stops by itself");
            return;
        }
        if (!HeedsWarnings && _random.NextDouble() < HoldsTheHorse)
            return;
        var pace = (Pace)Math.Clamp((int)State.Pace + (_isWhimFaster ? 1 : -1), (int)Pace.BackUp, (int)_course.Fastest);
        if (pace == State.Pace)
            return;
        State = State with { Pace = pace };
        Note($"own idea: {pace}");
    }

    private Pace StepFrom(Pace pace, bool isFaster) =>
        (Pace)Math.Clamp((int)pace + (isFaster ? 1 : -1), (int)Pace.BackUp, (int)_course.Fastest);

    private void PlanWhim()
    {
        _whimAt = NextWhim();
        _isAnnounced = false;
        _isWhimFaster = _rider.Temper switch
        {
            Temper.Energetic => true,
            Temper.Calm => false,
            _ => _random.Next(2) == 0,
        };
    }

    /// <summary>A confident horse shows what it is about to do. It does not begin with that in the air.</summary>
    private void Announce()
    {
        if (_isAnnounced || _rider.Trust < RideRules.ConfidentTrust || _rider.Temper == Temper.Explosive || Seconds < _whimAt - OwnChange.WarningSeconds)
            return;
        if (_flight > 0f)
            _whimAt += Tick;
        else
            _isAnnounced = true;
    }

    private float NextWhim()
    {
        if (_rider.Trust >= 98f)
            return float.PositiveInfinity;
        if (_rider.Temper == Temper.Explosive)
            return Seconds + _random.Next(2, Math.Max(3, (int)(_rider.Trust / 10f)));
        var least = Math.Max(4f, _rider.Trust / 4f - 15f);
        var most = Math.Max(10f, _rider.Trust / 4f - 2f);
        return Seconds + least + (most - least) * (float)_random.NextDouble();
    }

    private void Note(string what) => Story?.Add(FormattableString.Invariant($"{Seconds:F1} s {State.Place:F0} m {State.Pace} strength {State.Strength:F1}: {what}"));
}
