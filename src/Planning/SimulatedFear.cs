using System;

namespace RidingPrompts;

/// <summary>
/// The fear of a simulated horse. Stress grows while something scary is near and with every key for
/// more speed there, and it fades elsewhere. The rider does what the fear hints ask for: praise from
/// where the horse is only curious, and going back when it gets too stressed.
/// </summary>
internal sealed class SimulatedFear
{
    /// <summary>At this stress one more key may make the horse bolt, so the rider goes back.</summary>
    public const int TooMuchStress = 4;
    public const int CalmStress = 1;

    private readonly Scare[] _scares;
    private readonly Random _random;
    private readonly float _trust;
    private readonly Pace _fastest;
    private int _next;
    private int _stress;
    private float _stressSince;
    private float _haltAt = float.PositiveInfinity;
    private float _praiseAt;
    private bool _hasNoticed;
    private bool _isWorried;
    private bool _isCalming;

    public SimulatedFear(Course course, float trust, Random random)
    {
        _scares = [.. course.Scares];
        (_trust, _random, _fastest) = (trust, random, course.Fastest);
    }

    /// <summary>The horse has run away, which ends the ride.</summary>
    public bool HasBolted { get; private set; }

    /// <summary>The horse came too fast in this step and ignores all keys for a while.</summary>
    public bool Balks { get; private set; }

    /// <summary>The rider has to wait or praise and must not ask for a pace.</summary>
    public bool HasToWait { get; private set; }

    /// <summary>The keys for more speed could make the horse bolt, so no hint asks for them.</summary>
    public bool IsTense { get; private set; }

    /// <summary>Goes on in the middle of a ride.</summary>
    public void StartAt(float place)
    {
        while (_next < _scares.Length && _scares[_next].Place < place)
            _next++;
    }

    /// <summary>A key for more speed. Where the horse is only curious, it adds no stress.</summary>
    public void Press()
    {
        if (_isWorried)
            _stress = Math.Min(Scare.BoltingStress, _stress + 1);
    }

    /// <summary>What the scary things do to the horse in one step.</summary>
    /// <param name="canStop">The horse is not in the air.</param>
    public RideState Update(RideState state, float time, bool canStop)
    {
        Balks = false;
        HasToWait = false;
        if (_scares.Length == 0)
            return state;
        if (_next < _scares.Length && state.Place >= _scares[_next].Place)
        {
            state = state with { Pace = _scares[_next].Leave(state.Pace, _trust, _fastest) };
            _next++;
            (_hasNoticed, _haltAt) = (false, float.PositiveInfinity);
        }
        // A horse that backs up past the thing is frightened of it again.
        while (_next > 0 && state.Place < _scares[_next - 1].Place)
            (_next, _hasNoticed, _haltAt) = (_next - 1, true, float.PositiveInfinity);
        var isNear = _next < _scares.Length && state.Place >= _scares[_next].NoticedFrom(_trust);
        if (!isNear)
            _hasNoticed = false;
        else if (!_hasNoticed && canStop)
            state = Notice(state, time);

        var isWorried = isNear && state.Place >= _scares[_next].WorriesFrom(_trust);
        var panics = isNear && _scares[_next].PanicDistance(_trust) > 0f && state.Place >= _scares[_next].PanicsFrom(_trust);
        _isWorried = isWorried;
        FeelStress(time, isNear, isWorried, panics);
        IsTense = isWorried && _stress + RideRules.Presses(_trust).Most >= Scare.BoltingStress;
        if (isWorried && _stress >= Scare.BoltingStress && state.Pace != Pace.BackUp && canStop)
        {
            HasBolted = true;
            return state;
        }
        if (isNear && time >= _haltAt && canStop)
        {
            _haltAt = float.PositiveInfinity;
            if (state.Pace > Pace.Stand)
                state = state with { Pace = Pace.Stand };
        }
        return Wait(state, time, isNear, isWorried, panics);
    }

    private RideState Notice(in RideState state, float time)
    {
        _hasNoticed = true;
        if (_scares[_next].Halts(_trust) && state.Pace >= Pace.Walk)
            _haltAt = time + Scare.SoonestHalt + (Scare.LatestHalt - Scare.SoonestHalt) * (float)_random.NextDouble();
        if (_scares[_next].Meet(state.Pace, _trust) is { } pace)
            return state with { Pace = pace };
        Balks = true;
        return state with { Pace = Pace.Stand };
    }

    private void FeelStress(float time, bool isNear, bool isWorried, bool panics)
    {
        var interval =
            panics ? 2f
            : isWorried ? 5f
            : isNear ? 3f
            : 1f;
        if (time < _stressSince + interval)
            return;
        _stressSince = time;
        _stress = Math.Clamp(_stress + (isNear ? 1 : -1), 0, Scare.BoltingStress);
    }

    private RideState Wait(in RideState state, float time, bool isNear, bool isWorried, bool panics)
    {
        if ((_stress >= TooMuchStress || IsTense) && isNear && state.Pace <= Pace.Stand)
            _isCalming = true;
        else if (_stress <= CalmStress)
            _isCalming = false;
        // A horse that panics does not go forward, and one that is worried no longer listens to praise.
        var mustPraise = isNear && _scares[_next].PanicDistance(_trust) > 0f;
        if (_isCalming && isNear || panics || mustPraise && isWorried && state.Pace <= Pace.Stand)
        {
            HasToWait = true;
            return state with { Pace = Pace.BackUp };
        }
        if (_isCalming)
        {
            HasToWait = true;
            return state.Pace == Pace.BackUp ? state with { Pace = Pace.Stand } : state;
        }
        if (mustPraise && state.Pace <= Pace.Stand)
        {
            HasToWait = true;
            if (time >= _praiseAt)
            {
                _praiseAt = time + Scare.SecondsPerPraise;
                var relief = Scare.LeastRelief + (Scare.MostRelief - Scare.LeastRelief) * (float)_random.NextDouble();
                _scares[_next] = _scares[_next] with { Offset = _scares[_next].Offset - relief };
            }
            return state with { Pace = Pace.Stand };
        }
        return state;
    }
}
