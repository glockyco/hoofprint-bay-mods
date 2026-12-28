using System;

namespace RidingPrompts;

/// <summary>
/// Notices where the horse stops although it was backing up and nobody asked it to stop, because it has
/// touched something behind it. The plan then looks for another way instead of asking for the same again.
/// </summary>
internal sealed class WayBack
{
    private Pace _expected = Pace.Stand;

    /// <summary>The horse gets no further back than this, or 0 as long as nothing has stopped it.</summary>
    public float StopsAt { get; private set; }

    /// <param name="soon">The pace that the horse is about to have.</param>
    public void Update(in RideState state, Pace soon)
    {
        if (_expected == Pace.BackUp && state.Pace == Pace.Stand)
            StopsAt = state.Place;
        _expected = state.Pace == Pace.BackUp ? soon : state.Pace;
    }

    /// <summary>Whether the plan still has to learn that there is no way back from here.</summary>
    public bool IsNewTo(Course course, float place) => StopsAt > course.StopsAt && Math.Abs(place - StopsAt) < 1f;
}

/// <summary>
/// The last resort against rules of the game that the plan does not know. Somebody who follows the
/// hints for a while and gets nowhere sees none for a moment.
/// </summary>
internal sealed class UnheededHints
{
    /// <summary>A timid horse needs three presses for a change and may stop again right after it.</summary>
    private const int ManyPresses = 8;
    private const float LongSeconds = 6f;
    private const float QuietSeconds = 8f;
    private const float Progress = 1f;

    private float _place;
    private int _paces;
    private float _since;
    private int _presses;
    private float _quietUntil = float.NegativeInfinity;

    /// <param name="hasFollowed">The rider has pressed the key of the hint just now.</param>
    /// <returns>Whether to show no hint for a pace.</returns>
    public bool AreFutile(float place, Pace pace, float time, bool hasFollowed)
    {
        if (Math.Abs(place - _place) > Progress)
            (_place, _paces, _presses, _quietUntil) = (place, 0, 0, float.NegativeInfinity);
        // A pace that the horse has not had at this place is a success as well.
        if ((_paces & (1 << (int)pace)) == 0)
            (_paces, _presses) = (_paces | (1 << (int)pace), 0);
        if (hasFollowed && _presses++ == 0)
            _since = time;
        if (_presses >= ManyPresses && time >= _since + LongSeconds)
            (_presses, _quietUntil) = (0, time + QuietSeconds);
        return time < _quietUntil;
    }
}
