namespace RidingPrompts;

/// <summary>
/// When to press the jump key, in seconds from the game's own take-off point. Measured in test rides:
/// outside this window most jumps knock the obstacle.
/// </summary>
/// <param name="Cue">The moment the hint names, with room for a rider who reacts a little late.</param>
internal readonly record struct JumpWindow(float Earliest, float Cue, float Latest)
{
    private static readonly JumpWindow AtGallop = new(-0.13f, -0.05f, 0.05f);
    private static readonly JumpWindow AtOtherPaces = new(-0.2f, -0.1f, 0.03f);

    public static JumpWindow For(Gait gait) => gait >= Gait.GALLOP ? AtGallop : AtOtherPaces;
}

/// <summary>Counts the jumps outside the window and sums the ride up in one tip.</summary>
internal sealed class JumpTimings
{
    private int _jumps;
    private int _early;
    private int _late;

    /// <param name="seconds">Seconds after the take-off point. Negative when the jump came early.</param>
    public void Add(float seconds, Gait gait)
    {
        var window = JumpWindow.For(gait);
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
