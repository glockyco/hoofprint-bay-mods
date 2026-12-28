using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// Knows the best next step for every place, pace and strength on a course. It works backwards from the
/// finish, so resting before a row of jumps, backing up for a run-up and saving strength all follow from
/// the same reckoning. A horse that does something unexpected is only in another state, and the answer
/// for that is already there.
///
/// All costs are in seconds. A mistake counts as the 16 seconds it is worth in a competition, and every
/// change of pace costs a little, so the plan asks only for changes that gain something.
/// </summary>
internal sealed class Planner
{
    /// <summary>What a change of pace has to gain to be worth the attention.</summary>
    private const float CostPerChange = 1.5f;

    /// <summary>Running out of strength ends the ride.</summary>
    private const float CostOfFailure = 400f;

    /// <summary>With less than this the next surprise ends the ride.</summary>
    private const float LowStrength = 5f;
    private const float CostOfLowStrength = 1f;

    /// <summary>Strength above the least a jump needs, below which it becomes a gamble.</summary>
    private const float StrengthMargin = 2.5f;

    /// <summary>
    /// A rider can be late and a horse can need another press. With this much time to spare before a
    /// take-off the change is safe, and with none it fails as often as not.
    /// </summary>
    private const float SafeSeconds = 1.2f;
    private const float CostOfHaste = 10f;

    /// <summary>From seeing that a key is due to pressing it, and between two presses.</summary>
    private const float ReactionSeconds = 0.2f;
    private const float SecondsPerPress = 0.25f;

    /// <summary>The horse has to stay this far from a fence behind it.</summary>
    private const float RoomBehind = 1.5f;
    private const float RefusalSeconds = 2.5f;
    private const float CostOfWrongPace = 3f;

    private const int Sweeps = 4;

    private readonly Course _course;
    private readonly Rider _rider;

    /// <summary>Metres and strength between two points of the table.</summary>
    private readonly float _step;
    private readonly float _strengthStep;
    private readonly float _timeWeight;

    /// <summary>Outside competitions a few mistakes fail the ride, so there they weigh more than time.</summary>
    private readonly float _costOfMistake;
    private readonly int _places;
    private readonly int _strengths;
    private readonly float[] _value;

    /// <summary>The jump whose take-off lies in a cell, for the slower paces and for the gallop, or -1.</summary>
    private readonly int[] _takeOff;
    private readonly int[] _gallopTakeOff;

    /// <summary>The jump at which a horse that has passed the take-off refuses in a cell, or -1.</summary>
    private readonly int[] _refusal;

    /// <summary>The first jump whose take-off is not behind a cell.</summary>
    private readonly int[] _nextJump;

    /// <summary>The fastest pace in a cell.</summary>
    private readonly Pace[] _fastest;

    /// <summary>The pace a Caprilli test wants in a cell, and the gate to pass in it, or null.</summary>
    private readonly Pace?[] _gatePace;
    private readonly Pace?[] _gate;

    /// <summary>The first gate that is not behind a cell.</summary>
    private readonly int[] _nextGate;
    private readonly float[] _rates = new float[RideRules.Paces];

    /// <param name="timeWeight">What a second is worth, from 0 to 1.</param>
    /// <param name="isRough">Enough for a forecast in a list, and several times faster.</param>
    public Planner(Course course, Rider rider, float timeWeight, bool isRough = false)
    {
        (_step, _strengthStep) = isRough ? (1f, 2f) : (0.5f, 1f);
        _course = course;
        _rider = rider;
        _timeWeight = timeWeight;
        _costOfMistake = course.Goal == PaceGoal.Fastest ? RideRules.SecondsPerMistake : 2f * RideRules.SecondsPerMistake;
        _places = (int)Math.Ceiling(course.Length / _step) + 1;
        _strengths = (int)Math.Ceiling(rider.MaxStrength / _strengthStep) + 1;
        _value = new float[_places * RideRules.Paces * _strengths];
        for (var pace = Pace.BackUp; pace <= Pace.Gallop; pace++)
            _rates[(int)pace] = RideRules.Rate(pace, rider.Endurance);

        _takeOff = new int[_places];
        _gallopTakeOff = new int[_places];
        _refusal = new int[_places];
        _nextJump = new int[_places];
        _fastest = new Pace[_places];
        _gatePace = new Pace?[_places];
        _gate = new Pace?[_places];
        _nextGate = new int[_places];
        LayOut();
        Solve();
    }

    /// <summary>The seconds, with all their extra costs, that the rest of the ride takes from here.</summary>
    public float Cost(in RideState state) => Value(state.Place, state.Pace, state.Strength);

    /// <summary>The next pace if the rider should change right now, or null to go on.</summary>
    public Pace? Advise(in RideState state)
    {
        const float asGood = 0.1f;
        var faster = Regret(state, faster: true);
        var slower = Regret(state, faster: false);
        if (Math.Min(faster, slower) > asGood)
            return null;
        return faster <= slower ? state.Pace + 1 : state.Pace - 1;
    }

    /// <summary>
    /// What a change of pace right now costs more than the best plan, or infinity where it is impossible.
    /// The table is exact only at its own points, so this compares there and mixes the differences.
    /// </summary>
    public float Regret(in RideState state, bool faster)
    {
        var x = Math.Clamp(state.Place, 0f, _course.Length) / _step;
        var cell = Math.Min((int)x, _places - 2);
        var s = Math.Clamp(state.Strength, 0f, _rider.MaxStrength) / _strengthStep;
        var level = Math.Clamp((int)s, 1, _strengths - 2);
        var (alongPlace, alongStrength) = (x - cell, Math.Clamp(s - level, 0f, 1f));
        var here = Mix(RegretAt(cell, state.Pace, level, faster), RegretAt(cell, state.Pace, level + 1, faster), alongStrength);
        if (alongPlace <= 0f)
            return here;
        return Mix(here, Mix(RegretAt(cell + 1, state.Pace, level, faster), RegretAt(cell + 1, state.Pace, level + 1, faster), alongStrength), alongPlace);
    }

    private float RegretAt(int cell, Pace pace, int level, bool faster) =>
        cell >= _places - 1
            ? float.PositiveInfinity
            : ChangeCost(cell, cell * _step, pace, Math.Min(level * _strengthStep, _rider.MaxStrength), faster) - _value[Index(cell, pace, level)];

    /// <summary>Between two points, what is impossible at one of them counts as impossible.</summary>
    private static float Mix(float from, float to, float share) =>
        share <= 0f ? from
        : share >= 1f ? to
        : float.IsPositiveInfinity(from) || float.IsPositiveInfinity(to) ? float.PositiveInfinity
        : from + (to - from) * share;

    /// <summary>The seconds from seeing a hint to the new pace.</summary>
    public static float SecondsPerChange(float trust)
    {
        var (least, most) = RideRules.Presses(trust);
        return ReactionSeconds + ((least + most) / 2f - 1f) * SecondsPerPress + RideRules.ChangeDelay(trust);
    }

    private void LayOut()
    {
        Array.Fill(_takeOff, -1);
        Array.Fill(_gallopTakeOff, -1);
        Array.Fill(_refusal, -1);
        for (var i = 0; i < _course.Jumps.Count; i++)
        {
            var jump = _course.Jumps[i];
            Mark(_takeOff, jump.TakeOffAt(Pace.Canter), i);
            Mark(_gallopTakeOff, jump.TakeOffAt(Pace.Gallop), i);
            Mark(_refusal, jump.Place + jump.Refusal, i);
        }
        var next = _course.Jumps.Count;
        for (var i = _places - 1; i >= 0; i--)
        {
            while (next > 0 && _course.Jumps[next - 1].Place >= i * _step)
                next--;
            _nextJump[i] = next;
        }
        Array.Fill(_fastest, _course.Fastest);
        foreach (var stretch in _course.ScaryStretches)
        {
            for (var i = Cell(stretch.From); i <= Cell(stretch.To); i++)
                _fastest[i] = (Pace)Math.Min((int)_fastest[i], (int)stretch.Fastest);
        }
        var nextGate = _course.Gates.Count;
        for (var i = _places - 1; i >= 0; i--)
        {
            while (nextGate > 0 && _course.Gates[nextGate - 1].Place >= i * _step)
                nextGate--;
            _nextGate[i] = nextGate;
            if (_course.HoldsGatePace && nextGate > 0)
                _gatePace[i] = _course.Gates[nextGate - 1].Pace;
        }
        if (!_course.HoldsGatePace)
        {
            foreach (var gate in _course.Gates)
                _gate[Cell(gate.Place)] = gate.Pace;
        }
    }

    private int Cell(float place) => Math.Clamp((int)(place / _step), 0, _places - 1);

    private void Mark(int[] cells, float place, int jump)
    {
        if (place >= 0f && place < _course.Length)
            cells[Cell(place)] = jump;
    }

    private void Solve()
    {
        Array.Fill(_value, 2f * CostOfFailure);
        for (var pace = 0; pace < RideRules.Paces; pace++)
        {
            for (var strength = 0; strength < _strengths; strength++)
                _value[Index(_places - 1, (Pace)pace, strength)] = strength == 0 ? CostOfFailure : 0f;
        }

        // Backing up leads to places that a sweep from the finish has not reached yet, so the sweeps
        // repeat until nothing changes.
        for (var sweep = 0; sweep < Sweeps; sweep++)
        {
            var change = 0f;
            for (var place = _places - 2; place >= 0; place--)
            {
                // A horse sets off without covering ground, so a stand needs the walk at the same place.
                for (var pace = Pace.Gallop; pace >= Pace.Stand; pace--)
                {
                    for (var strength = _strengths - 1; strength >= 0; strength--)
                        change = Math.Max(change, Improve(place, pace, strength));
                }
            }
            for (var place = 0; place < _places - 1; place++)
            {
                for (var strength = _strengths - 1; strength >= 0; strength--)
                    change = Math.Max(change, Improve(place, Pace.BackUp, strength));
            }
            if (change < 0.5f)
                break;
        }
    }

    private float Improve(int cell, Pace pace, int strengthIndex)
    {
        var index = Index(cell, pace, strengthIndex);
        if (strengthIndex == 0)
        {
            _value[index] = CostOfFailure;
            return 0f;
        }
        var place = cell * _step;
        var strength = Math.Min(strengthIndex * _strengthStep, _rider.MaxStrength);
        var best = Keep(cell, place, pace, strength);
        best = Math.Min(best, ChangeCost(cell, place, pace, strength, faster: true));
        best = Math.Min(best, ChangeCost(cell, place, pace, strength, faster: false));
        var change = _value[index] - best;
        _value[index] = best;
        return Math.Abs(change);
    }

    /// <summary>The cost of staying at a pace until the next cell, or until the strength is one step higher.</summary>
    private float Keep(int cell, float place, Pace pace, float strength)
    {
        var rate = _rates[(int)pace];
        if (pace == Pace.Stand)
        {
            if (strength >= _rider.MaxStrength)
                return float.PositiveInfinity;
            // The next point of the table exactly, because a mix of both would refer to itself.
            return _strengthStep / rate + _value[Index(cell, pace, (int)Math.Ceiling(strength / _strengthStep) + 1)];
        }
        if (pace == Pace.BackUp)
        {
            var from = _nextJump[cell] > 0 ? _course.Jumps[_nextJump[cell] - 1].Place + RoomBehind : 0f;
            var seconds = _step / -RideRules.Speed(pace);
            return place - _step < from ? float.PositiveInfinity : seconds + Value(place - _step, pace, strength + rate * seconds);
        }

        var jump = pace >= Pace.Gallop ? _gallopTakeOff[cell] : _takeOff[cell];
        if (jump >= 0)
            return CostOfJump(_course.Jumps[jump], pace, strength);
        if (_refusal[cell] >= 0 || pace > _fastest[cell])
            return CostOfRefusal(place, strength);

        var time = _step / RideRules.Speed(pace);
        var miss = _gate[cell] is { } wanted && wanted != pace ? _costOfMistake : 0f;
        return miss + CostOfTime(cell, pace, strength, time) + Value(place + _step, pace, strength + rate * time);
    }

    private float CostOfJump(in Jump jump, Pace pace, float strength)
    {
        var cost = jump.Cost(pace, strength);
        if (strength < cost)
            return CostOfRefusal(jump.TakeOffAt(pace), strength);
        var needed = jump.StrengthNeeded(pace);
        var risk =
            float.IsPositiveInfinity(needed) ? 1f
            : needed <= 0f ? 0f
            : Math.Clamp((needed + StrengthMargin - strength) / StrengthMargin, 0f, 1f);
        var seconds = RideRules.FlightSeconds(jump.Airtime);
        var landing = jump.TakeOffAt(pace) + RideRules.FlightSpeed(pace) * seconds;
        var after = strength - cost + _rates[(int)pace] * seconds;
        // The horse must not slow down until its hind legs are clear, and it hardly matters that this
        // also keeps it from speeding up.
        var clear = RideRules.ClearSeconds(jump.Airtime) - seconds;
        landing += RideRules.Speed(pace) * clear;
        after += _rates[(int)pace] * clear;
        return risk * _costOfMistake + _timeWeight * (seconds + clear) + Value(BeforeNextTakeOff(jump, landing, pace), pace, after);
    }

    /// <summary>In a tight combination the next take-off comes before the horse is ready for another pace.</summary>
    private float BeforeNextTakeOff(in Jump jump, float landing, Pace pace)
    {
        foreach (var next in _course.Jumps)
        {
            if (next.Place > jump.Place)
                return Math.Min(landing, next.TakeOffAt(pace));
        }
        return landing;
    }

    private float CostOfRefusal(float place, float strength) =>
        _costOfMistake
        + RefusalSeconds
        + Value(place - 0.4f, Pace.Stand, Math.Min(_rider.MaxStrength, strength + _rates[(int)Pace.Stand] * RefusalSeconds));

    private float ChangeCost(int cell, float place, Pace pace, float strength, bool faster)
    {
        if (faster ? pace == Pace.Gallop : pace == Pace.BackUp)
            return float.PositiveInfinity;
        var target = faster ? pace + 1 : pace - 1;
        var seconds = SecondsPerChange(_rider.Trust);
        var end = Math.Max(0f, place + RideRules.Speed(pace) * seconds);

        var cost = CostPerChange + CostOfTime(cell, pace, strength, seconds);
        if (pace >= Pace.Walk && _nextJump[cell] < _course.Jumps.Count)
        {
            // The horse ignores a change that falls into the jump.
            var jump = _course.Jumps[_nextJump[cell]];
            if (end >= jump.TakeOffAt(pace))
                return float.PositiveInfinity;
            if (target >= Pace.Walk)
            {
                var spare = (jump.TakeOffAt(target) - end) / RideRules.Speed(target);
                var haste = Math.Clamp(1f - spare / SafeSeconds, 0f, 1f);
                cost += CostOfHaste * haste * haste;
            }
        }
        if (target > Pace.Walk && target > _fastest[Cell(end)])
            return float.PositiveInfinity;
        if (!_course.HoldsGatePace && pace >= Pace.Walk && _nextGate[cell] < _course.Gates.Count)
        {
            var gate = _course.Gates[_nextGate[cell]];
            var spare = (gate.Place - end) / Math.Max(1f, RideRules.Speed(target));
            if (gate.Pace == target && spare < SafeSeconds)
                cost += spare < 0f ? _costOfMistake : CostOfHaste * (1f - spare / SafeSeconds) * (1f - spare / SafeSeconds);
            else if (gate.Pace != pace && spare < 0f)
                cost += _costOfMistake;
        }
        return cost + Value(end, target, strength + _rates[(int)pace] * seconds);
    }

    /// <summary>What time at a pace costs. Without a limit only a horse that dawdles costs anything.</summary>
    private float CostOfTime(int cell, Pace pace, float strength, float seconds)
    {
        var weight =
            pace <= Pace.Stand ? 1f
            : pace == Pace.Walk ? Math.Max(_timeWeight, 0.25f)
            : _timeWeight;
        if (strength < LowStrength)
            weight += CostOfLowStrength * (LowStrength - strength) / LowStrength;
        if (_gatePace[cell] is { } wanted && wanted != pace)
            weight += CostOfWrongPace;
        return weight * seconds;
    }

    /// <summary>The value between the points of the table.</summary>
    private float Value(float place, Pace pace, float strength)
    {
        if (strength <= 0f)
            return CostOfFailure;
        if (place >= _course.Length)
            return 0f;
        var x = Math.Max(0f, place) / _step;
        var cell = Math.Min((int)x, _places - 2);
        var share = x - cell;
        // Beyond the take-off the horse has missed the jump. Up to it, the cell counts as before it.
        if ((pace >= Pace.Gallop ? _gallopTakeOff[cell] : _takeOff[cell]) >= 0)
            share = 0f;

        var s = Math.Min(strength, _rider.MaxStrength) / _strengthStep;
        var level = Math.Min((int)s, _strengths - 2);
        var part = Math.Min(1f, s - level);
        var near = Index(cell, pace, level);
        var value = _value[near] + (_value[near + 1] - _value[near]) * part;
        if (share <= 0f)
            return value;
        var far = near + RideRules.Paces * _strengths;
        return value + (_value[far] + (_value[far + 1] - _value[far]) * part - value) * share;
    }

    private int Index(int cell, Pace pace, int strength) => (cell * RideRules.Paces + (int)pace) * _strengths + strength;
}
