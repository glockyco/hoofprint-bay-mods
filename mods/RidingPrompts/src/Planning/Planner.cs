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

    /// <summary>With less than this the next surprise ends the ride.</summary>
    private const float LowStrength = 5f;
    private const float CostOfLowStrength = 1f;

    /// <summary>Strength above the least a jump needs, below which it becomes a gamble.</summary>
    private const float StrengthMargin = 2.5f;

    /// <summary>A change with less time to spare than this feels rushed, even if it comes in time.</summary>
    private const float CalmSeconds = 1.2f;
    private const float CostOfHaste = 3f;

    /// <summary>
    /// From the moment a key is due to the press, and between two presses. The second step of a change is
    /// only another tap, but that takes as long as the first one, which is announced.
    /// </summary>
    private const float ReactionSeconds = 0.2f;
    private const float SecondsPerPress = 0.25f;

    private const float RefusalSeconds = 2.5f;

    /// <summary>A refusal costs as many penalties as a knock, but also trust, and the third one ends a ride.</summary>
    private const float MistakesPerRefusal = 2f;
    private const float CostOfWrongPace = 3f;

    /// <summary>A key for more speed near something scary brings the horse closer to bolting.</summary>
    private const float CostOfStress = 2f;

    private const int Sweeps = 4;

    /// <summary>Where a fence leaves less run-up than this to the next one, the table has this many times more points.</summary>
    private const float TightRoom = 3f;
    private const int Finer = 4;

    private readonly Course _course;
    private readonly Rider _rider;

    /// <summary>Metres and strength between two points of the table. Some points lie closer together.</summary>
    private readonly float _step;
    private readonly float _strengthStep;
    private readonly float _timeWeight;

    /// <summary>What a second without getting ahead is worth. Without a limit it still costs patience.</summary>
    private readonly float _restWeight;

    /// <summary>Outside competitions a few mistakes fail the ride, so there they weigh more than time.</summary>
    private readonly float _costOfMistake;

    /// <summary>Running out of strength ends the ride, which is worse than any ride that arrives.</summary>
    private readonly float _costOfFailure;
    private readonly int _places;

    /// <summary>The metres from the start to each point, and the last point before each short piece of the course.</summary>
    private readonly float[] _at;
    private readonly int[] _cellAt;
    private readonly int _strengths;
    private readonly float[] _value;

    /// <summary>The jump whose take-off lies in a cell, for the slower paces and for the gallop, or -1.</summary>
    private readonly int[] _takeOff;
    private readonly int[] _gallopTakeOff;

    /// <summary>The jump at which a horse that has passed the take-off refuses in a cell, or -1.</summary>
    private readonly int[] _refusal;

    /// <summary>How far back the horse may go from a cell: to the last fence, or to the last scary thing, which would frighten it again in this plan.</summary>
    private readonly float[] _backLimit;

    /// <summary>The first jump whose take-off is not behind a cell.</summary>
    private readonly int[] _nextJump;

    /// <summary>The fastest pace in a cell.</summary>
    private readonly Pace[] _fastest;

    /// <summary>The scary thing that the horse notices or leaves behind in a cell, or null.</summary>
    private readonly Scare?[] _notices;
    private readonly Scare?[] _leaves;

    /// <summary>The next one that the horse has not noticed yet, or null.</summary>
    private readonly Scare?[] _nextScare;

    /// <summary>The one that the horse has noticed and not passed, or null.</summary>
    private readonly Scare?[] _near;

    /// <summary>The pace a Caprilli test wants in a cell, and the gate to pass in it, or null.</summary>
    private readonly Pace?[] _gatePace;
    private readonly Pace?[] _gate;

    /// <summary>The first gate that is not behind a cell.</summary>
    private readonly int[] _nextGate;
    private readonly float[] _rates = new float[RideRules.Paces];
    private readonly float _changeSeconds;

    /// <summary>How much sooner or later than usual a change of pace can take effect.</summary>
    private readonly float _changeSpread;

    public Course Course => _course;

    public Rider Rider => _rider;

    public float TimeWeight => _timeWeight;

    public bool IsRough { get; }

    /// <param name="timeWeight">What a second is worth, from 0 for a ride at leisure to more than 1 for a tight limit.</param>
    /// <param name="isRough">Enough for a forecast in a list, and several times faster.</param>
    public Planner(Course course, Rider rider, float timeWeight, bool isRough = false)
    {
        (_step, _strengthStep) = isRough ? (1f, 2f) : (0.5f, 1f);
        IsRough = isRough;
        _course = course;
        _rider = rider;
        _timeWeight = timeWeight;
        _restWeight = Math.Max(1f, timeWeight);
        _costOfMistake = course.Goal == PaceGoal.Fastest ? RideRules.SecondsPerMistake : 2f * RideRules.SecondsPerMistake;
        _costOfFailure = 400f + 2f * course.Length + 2f * _costOfMistake * (course.Jumps.Count + course.Gates.Count);
        _changeSeconds = SecondsPerChange(rider.Trust);
        var (least, most) = RideRules.Presses(rider.Trust);
        _changeSpread = 0.2f + (most - least) * SecondsPerPress / 2f;
        _at = Points();
        _places = _at.Length;
        _cellAt = FirstPoints();
        _strengths = (int)Math.Ceiling(rider.MaxStrength / _strengthStep) + 1;
        _value = new float[_places * RideRules.Paces * _strengths];
        for (var pace = Pace.BackUp; pace <= Pace.Gallop; pace++)
            _rates[(int)pace] = RideRules.Rate(pace, rider.Endurance);

        _takeOff = new int[_places];
        _gallopTakeOff = new int[_places];
        _refusal = new int[_places];
        _nextJump = new int[_places];
        _backLimit = new float[_places];
        _fastest = new Pace[_places];
        _notices = new Scare?[_places];
        _leaves = new Scare?[_places];
        _nextScare = new Scare?[_places];
        _near = new Scare?[_places];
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
        const float asGood = 0.05f;
        var faster = Regret(state, faster: true);
        var slower = Regret(state, faster: false);
        if (Math.Min(faster, slower) > asGood)
            return null;
        return faster <= slower ? state.Pace + 1 : state.Pace - 1;
    }

    /// <summary>
    /// What a change of pace right now costs more than the best plan, or infinity where it is impossible.
    /// </summary>
    public float Regret(in RideState state, bool faster)
    {
        var regret = Compare(state, faster);
        // A rested horse gains nothing by standing on, so one of the two has to be the best.
        return state.Pace == Pace.Stand && state.Strength >= _rider.MaxStrength ? Math.Max(0f, regret - Compare(state, !faster)) : regret;
    }

    /// <summary>
    /// Changing here against the best of going on to the next point of the table and changing the other
    /// way. The table knows the strength only in steps, so this compares at both neighbours and mixes.
    /// </summary>
    private float Compare(in RideState state, bool faster)
    {
        var place = Math.Clamp(state.Place, 0f, _course.Length);
        var cell = Cell(place);
        if (cell >= _places - 1)
            return float.PositiveInfinity;
        // The table knows a horse that stands or backs up only at its points. The one ahead gives it no
        // room that it does not have.
        if (state.Pace <= Pace.Stand)
        {
            if (cell + 1 < _places - 1 && place > _at[cell] && _takeOff[cell] < 0)
                cell++;
            place = _at[cell];
        }
        var s = Math.Clamp(state.Strength, 0f, _rider.MaxStrength) / _strengthStep;
        var level = Math.Clamp((int)s, 1, _strengths - 2);
        return Mix(CompareAt(cell, place, state.Pace, level, faster), CompareAt(cell, place, state.Pace, level + 1, faster), Math.Clamp(s - level, 0f, 1f));
    }

    private float CompareAt(int cell, float place, Pace pace, int level, bool faster)
    {
        var strength = Math.Min(level * _strengthStep, _rider.MaxStrength);
        var change = ChangeCost(cell, place, pace, strength, faster);
        var other = Math.Min(Keep(cell, place, pace, strength), ChangeCost(cell, place, pace, strength, !faster));
        return float.IsPositiveInfinity(change) ? change : Math.Max(0f, change - other);
    }

    /// <summary>Between two points, what is impossible at one of them counts as impossible.</summary>
    private static float Mix(float from, float to, float share) =>
        share <= 0f ? from
        : share >= 1f ? to
        : float.IsPositiveInfinity(from) || float.IsPositiveInfinity(to) ? float.PositiveInfinity
        : from + (to - from) * share;

    /// <summary>The seconds from the moment a key is due to the new pace.</summary>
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
            // A horse that has refused stands just behind this point, and from there it refuses again.
            for (var cell = Cell(jump.RefusedAt); cell < _places && _at[cell] < jump.Place; cell++)
            {
                if (_at[cell] >= jump.RefusedAt)
                    _refusal[cell] = i;
            }
        }
        var next = _course.Jumps.Count;
        for (var i = _places - 1; i >= 0; i--)
        {
            while (next > 0 && _course.Jumps[next - 1].Place >= _at[i])
                next--;
            _nextJump[i] = next;
            _backLimit[i] = next > 0 ? _course.Jumps[next - 1].BackLimit : 0f;
            if (_at[i] >= _course.StopsAt)
                _backLimit[i] = Math.Max(_backLimit[i], _course.StopsAt);
        }
        Array.Fill(_fastest, _course.Fastest);
        foreach (var scare in _course.Scares)
        {
            var (from, to) = (Cell(scare.NoticedFrom(_rider.Trust)), Cell(scare.Place));
            if (from >= to)
                continue;
            for (var i = from; i <= to; i++)
                (_near[i], _fastest[i]) = (scare, (Pace)Math.Min((int)_fastest[i], (int)scare.Fastest(_rider.Trust)));
            for (var i = from; i >= 0 && _nextScare[i] == null; i--)
                _nextScare[i] = scare;
            _notices[from] = scare;
            _leaves[to] = scare;
        }
        var nextGate = _course.Gates.Count;
        for (var i = _places - 1; i >= 0; i--)
        {
            while (nextGate > 0 && _course.Gates[nextGate - 1].Place >= _at[i])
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

    /// <summary>
    /// The points of the table. A horse that stands between two close fences has to use every step of the
    /// ground, so the points lie closer together there.
    /// </summary>
    private float[] Points()
    {
        var tight = new List<(float From, float To)>();
        for (var i = 0; i < _course.Jumps.Count; i++)
        {
            var from = i > 0 ? _course.Jumps[i - 1].BackLimit : 0f;
            var to = _course.Jumps[i].TakeOffAt(Pace.Canter);
            if (_course.StopsAt > from && _course.StopsAt < to)
                from = _course.StopsAt;
            if (to - from < TightRoom)
                tight.Add((from - _step, to + _step));
        }
        var points = new List<float>();
        for (var i = 0; i <= (int)Math.Ceiling(_course.Length / _step); i++)
        {
            var place = i * _step;
            points.Add(place);
            if (place < _course.Length && tight.Exists(piece => place >= piece.From && place < piece.To))
            {
                for (var part = 1; part < Finer; part++)
                    points.Add(place + part * _step / Finer);
            }
        }
        return points.ToArray();
    }

    private int[] FirstPoints()
    {
        var cells = new int[(int)Math.Ceiling(_course.Length / _step) + 1];
        for (var cell = _places - 1; cell >= 0; cell--)
            cells[(int)(_at[cell] / _step)] = cell;
        return cells;
    }

    /// <summary>The last point that is not beyond a place.</summary>
    private int Cell(float place)
    {
        var cell = _cellAt[Math.Clamp((int)(place / _step), 0, _cellAt.Length - 1)];
        while (cell + 1 < _places && _at[cell + 1] <= place)
            cell++;
        return cell;
    }

    private void Mark(int[] cells, float place, int jump)
    {
        if (place >= 0f && place < _course.Length)
            cells[Cell(place)] = jump;
    }

    private void Solve()
    {
        Array.Fill(_value, 2f * _costOfFailure);
        for (var pace = 0; pace < RideRules.Paces; pace++)
        {
            for (var strength = 0; strength < _strengths; strength++)
                _value[Index(_places - 1, (Pace)pace, strength)] = strength == 0 ? _costOfFailure : 0f;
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
            _value[index] = _costOfFailure;
            return 0f;
        }
        var place = _at[cell];
        var strength = Math.Min(strengthIndex * _strengthStep, _rider.MaxStrength);
        var best = Keep(cell, place, pace, strength);
        best = Math.Min(best, ChangeCost(cell, place, pace, strength, faster: true));
        best = Math.Min(best, ChangeCost(cell, place, pace, strength, faster: false));
        var change = _value[index] - best;
        _value[index] = best;
        return Math.Abs(change);
    }

    /// <summary>The cost of staying at a pace until the next point, or until the strength is one step higher.</summary>
    private float Keep(int cell, float place, Pace pace, float strength)
    {
        var rate = _rates[(int)pace];
        if (pace == Pace.Stand)
        {
            if (strength >= _rider.MaxStrength)
                return float.PositiveInfinity;
            // The next point of the table exactly, because a mix of both would refer to itself.
            return _restWeight * _strengthStep / rate + _value[Index(cell, pace, (int)Math.Ceiling(strength / _strengthStep) + 1)];
        }
        if (pace == Pace.BackUp)
        {
            var back = PointBehind(cell);
            var seconds = (place - back) / -RideRules.Speed(pace);
            if (back < _backLimit[cell])
                return float.PositiveInfinity;
            // On the way back past something scary the horse is frightened of it again.
            var fright = _leaves[cell - 1] is { } behind && behind.Fastest(_rider.Trust) == Pace.Walk ? _costOfMistake + CostOfHalt(behind) : 0f;
            return fright + _restWeight * seconds + Value(back, pace, strength + rate * seconds);
        }

        var jump = pace >= Pace.Gallop ? _gallopTakeOff[cell] : _takeOff[cell];
        if (jump >= 0)
            return CostOfJump(_course.Jumps[jump], pace, strength);
        if (_refusal[cell] >= 0)
            return CostOfRefusal(place, strength);

        var cost = 0f;
        if (_notices[cell] is { } scare && scare.NoticedFrom(_rider.Trust) >= place)
        {
            if (scare.Meet(pace, _rider.Trust) is not { } met)
                return CostOfBalking(place, strength);
            (pace, rate) = (met, _rates[(int)met]);
            cost = CostOfHalt(scare);
        }
        else if (pace > _fastest[cell])
        {
            return CostOfBalking(place, strength);
        }
        var next = _at[cell + 1];
        var time = (next - place) / RideRules.Speed(pace);
        if (_gate[cell] is { } wanted && wanted != pace && _course.Gates[_nextGate[cell]].Place >= place)
            cost += _costOfMistake;
        cost += CostOfTime(cell, pace, strength, time);
        var after = _leaves[cell]?.Leave(pace, _rider.Trust, _course.Fastest) ?? pace;
        return cost + Value(next, after, strength + rate * time);
    }

    private float CostOfJump(in Jump jump, Pace pace, float strength)
    {
        var cost = jump.Cost(pace, strength);
        if (strength < cost || jump.IsRefusedAt(pace))
            return CostOfRefusal(jump.TakeOffAt(pace), strength);
        var flight = jump.Try(pace, strength);
        var needed = jump.StrengthNeeded(pace);
        var risk = needed <= 0f ? 0f : Math.Clamp((needed + StrengthMargin - strength) / StrengthMargin, 0f, 1f);
        risk = Math.Max(risk, flight.ChanceOfMissing);
        var seconds = RideRules.FlightSeconds(jump.Airtime);
        var landing = Math.Max(jump.TakeOffAt(pace) + RideRules.FlightSpeed(pace) * seconds, jump.Place + _step);
        var after = strength - cost + _rates[(int)pace] * seconds;
        var wait = RideRules.ReadySeconds(jump.Airtime, _rider.Trust) - seconds;
        landing += RideRules.Speed(pace) * wait;
        after += _rates[(int)pace] * wait;
        var cleared = _timeWeight * (seconds + wait) + Value(BeforeNextTakeOff(jump, landing, pace), pace, after);
        if (risk <= 0f)
            return cleared;
        if (!flight.Falls)
            return risk * _costOfMistake + cleared;
        // Outside competitions the second fall ends the ride, but only the fourth knock.
        var fallen =
            (_course.Goal == PaceGoal.Fastest ? 1f : 2f) * _costOfMistake
            + _restWeight * RideRules.FallSeconds
            + Value(jump.AfterFall, Pace.Stand, strength - cost);
        return cleared + (fallen - cleared) * risk;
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

    /// <summary>A horse that balks at something scary is close to bolting, which ends the ride.</summary>
    private float CostOfBalking(float place, float strength) =>
        _costOfMistake
        + _restWeight * Scare.BalkSeconds
        + Value(place + _step, Pace.Stand, Math.Min(_rider.MaxStrength, strength + _rates[(int)Pace.Stand] * Scare.BalkSeconds));

    /// <summary>A frightened horse stops, needs praise and has to be asked to walk on.</summary>
    private float CostOfHalt(in Scare scare) => scare.Halts(_rider.Trust) ? CostPerChange + _restWeight * scare.HaltSeconds(_rider.Trust) : 0f;

    private float CostOfRefusal(float place, float strength) =>
        MistakesPerRefusal * _costOfMistake
        + _restWeight * RefusalSeconds
        + Value(place - 0.4f, Pace.Stand, Math.Min(_rider.MaxStrength, strength + _rates[(int)Pace.Stand] * RefusalSeconds));

    private float ChangeCost(int cell, float place, Pace pace, float strength, bool faster)
    {
        if (faster ? pace == Pace.Gallop : pace == Pace.BackUp)
            return float.PositiveInfinity;
        var target = faster ? pace + 1 : pace - 1;
        // A horse that backs up gets no further than the fence behind it while it changes its pace. Less
        // room than one step of the table is none, or rounding would promise room again and again.
        var farthestBack =
            pace != Pace.BackUp ? 0f
            : PointBehind(cell) < _backLimit[cell] ? place
            : _backLimit[cell];
        var end = Math.Max(farthestBack, place + RideRules.Speed(pace) * _changeSeconds);
        var after = strength + _rates[(int)pace] * _changeSeconds;

        var cost = CostPerChange + CostOfTime(cell, pace, strength, _changeSeconds);
        var tooLate = 0f;
        if (pace >= Pace.Walk && _nextJump[cell] < _course.Jumps.Count)
        {
            // The horse ignores a change that falls into the jump.
            var jump = _course.Jumps[_nextJump[cell]];
            var spare = (Math.Min(jump.TakeOffAt(pace), jump.TakeOffAt(target)) - end) / RideRules.Speed(pace);
            tooLate = target >= Pace.Walk ? ChanceOfDelay(spare) : 0f;
            // From a walk the horse refuses anyway, so there even a small chance is worth a try.
            var isHopeless = !jump.IsRefusedAt(pace) || target < Pace.Trot || tooLate >= 1f;
            if (end >= jump.TakeOffAt(pace) && isHopeless)
                return float.PositiveInfinity;
            end = Math.Min(end, jump.TakeOffAt(pace) - 0.01f);
            if (target >= Pace.Walk)
            {
                cost += CostOfHaste * Haste(spare);
            }
        }
        if (target > Pace.Walk && target > _fastest[Cell(end)])
            return float.PositiveInfinity;
        if (faster && _near[cell] is { } near && place >= near.NoticedFrom(_rider.Trust) && place < near.Place)
            cost += CostOfStress;
        if (pace >= Pace.Walk && _nextScare[cell] is { } scare && scare.NoticedFrom(_rider.Trust) >= place)
        {
            var spare = (scare.NoticedFrom(_rider.Trust) - end) / RideRules.Speed(pace);
            if (scare.Meet(pace, _rider.Trust) == null)
                cost += (_costOfMistake + _restWeight * Scare.BalkSeconds) * ChanceOfDelay(spare);
            if (spare < 0f)
                cost += CostOfHalt(scare);
        }
        var nextGate = _nextGate[cell];
        if (nextGate < _course.Gates.Count && _course.Gates[nextGate].Place < place)
            nextGate++;
        if (!_course.HoldsGatePace && pace >= Pace.Walk && nextGate < _course.Gates.Count)
        {
            var gate = _course.Gates[nextGate];
            var spare = (gate.Place - end) / RideRules.Speed(pace);
            if (gate.Pace == target)
                cost += _costOfMistake * ChanceOfDelay(spare) + CostOfHaste * Haste(spare);
            else if (end >= gate.Place)
                cost += _costOfMistake * (gate.Pace == pace ? ChanceOfDelay(-spare) : 1f);
        }
        var inTime = Value(end, target, after);
        if (tooLate <= 0f)
            return cost + inTime;
        // A change that comes too late leaves the horse at its old pace for the jump.
        var missed = CostOfJump(_course.Jumps[_nextJump[cell]], pace, after);
        return cost + inTime + (Math.Max(inTime, missed) - inTime) * tooLate;
    }

    /// <summary>The chance that a change takes this much longer than usual, and as much for one that is this much quicker.</summary>
    private float ChanceOfDelay(float seconds)
    {
        var share = Math.Clamp((seconds + _changeSpread) / (3f * _changeSpread), 0f, 1f);
        return (1f - share) * (1f - share);
    }

    private static float Haste(float spare)
    {
        var haste = Math.Clamp(1f - spare / CalmSeconds, 0f, 1f);
        return haste * haste;
    }

    /// <summary>The next point for a horse that backs up, or infinitely far where there is none.</summary>
    private float PointBehind(int cell) => cell > 0 ? _at[cell - 1] : float.NegativeInfinity;

    /// <summary>What time at a pace costs. Without a limit only a horse that dawdles costs anything.</summary>
    private float CostOfTime(int cell, Pace pace, float strength, float seconds)
    {
        var weight =
            pace <= Pace.Stand ? _restWeight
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
            return _costOfFailure;
        if (place >= _course.Length)
            return 0f;
        var cell = Math.Min(Cell(place), _places - 2);
        var x = Math.Clamp((place - _at[cell]) / (_at[cell + 1] - _at[cell]), 0f, 1f);
        // A gate is a sharp edge, because a mix of before and behind would make a missed gate look cheap.
        var share = _gate[cell] == null ? x : place < _course.Gates[_nextGate[cell]].Place ? 0f : 1f;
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
