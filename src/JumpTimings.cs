namespace RidingPrompts;

/// <summary>Counts the jumps outside the window and sums the ride up in one tip.</summary>
internal sealed class JumpTimings
{
    private int _jumps;
    private int _early;
    private int _late;

    /// <param name="seconds">Seconds after the take-off point. Negative when the jump came early.</param>
    public void Add(float seconds, JumpWindow window)
    {
        _jumps++;
        if (seconds < window.Earliest)
            _early++;
        else if (seconds > window.Latest)
            _late++;
    }

    public string Tip()
    {
        if (_jumps == 0)
            return "";
        if (_early == 0 && _late == 0)
            return Texts.AllJumpsOnTime(_jumps);
        return _late >= _early ? Texts.JumpsTooLate(_late, _jumps) : Texts.JumpsTooEarly(_early, _jumps);
    }
}
