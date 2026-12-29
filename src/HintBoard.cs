using UnityEngine;

namespace RidingPrompts;

/// <summary>Shows the one large hint. Each kind of hint keeps its place on the screen.</summary>
internal sealed class HintBoard
{
    private static readonly Vector3 PacePlace = new(-1.8f, 0.8f, -20f);
    private static readonly Vector3 ActionPlace = new(-2.2f, -3.25f, -20f);

    // The game's arrows above the horse are blue when it wants to slow down and red when it wants
    // to speed up. The key that stops it has the color of the arrows. The red is further from orange
    // than the game's, because the key for a jump turns orange.
    private static readonly Color AgainstSlowing = new(0.5f, 0.75f, 1f);
    private static readonly Color AgainstSpeeding = new(1f, 0.48f, 0.45f);

    private readonly Hint _faster;
    private readonly Hint _slower;
    private readonly Hint _backUp;
    private readonly Hint _jump;
    private readonly Hint _select;
    private readonly Hint _praise;
    private Hint? _visible;

    public HintBoard(Sidescroller ride, SidescrollerTutorial tutorial)
    {
        var parent = ride.transform;
        _faster = new Hint(tutorial.hintFaster, parent, ride.inputRidingFaster, "ui.riding.tutorial.speedUp", PacePlace);
        _slower = new Hint(tutorial.hintSlower, parent, ride.inputRidingSlower, "ui.riding.tutorial.slowDown", PacePlace);
        _backUp = new Hint(tutorial.hintBackup, parent, ride.inputRidingSlower, "ui.riding.tutorial.backUp", PacePlace);
        _jump = new Hint(tutorial.hintJump, parent, ride.inputRidingJump, "ui.riding.tutorial.jump", ActionPlace, withBar: true);
        _select = new Hint(tutorial.hintSelect, parent, ride.inputRidingSelect, "ui.riding.tutorial.select", ActionPlace);
        _praise = new Hint(tutorial.hintFaster, parent, ride.inputRidingPraise, "ui.riding.tutorial.praise", ActionPlace);
    }

    /// <param name="detail">The pace to reach, or nothing.</param>
    /// <param name="reason">Why, in a smaller line below.</param>
    /// <param name="progress">For a jump, how full its bar is.</param>
    /// <param name="isDue">Whether the rider should press now.</param>
    public void Show(HintKind kind, string detail, string reason, float progress, bool isDue)
    {
        var hint = kind switch
        {
            HintKind.Faster or HintKind.KeepWithFaster => _faster,
            HintKind.Slower or HintKind.KeepWithSlower => _slower,
            HintKind.BackUp => _backUp,
            HintKind.Jump => _jump,
            HintKind.OtherPath => _select,
            HintKind.Praise => _praise,
            _ => null,
        };
        if (_visible != hint)
            _visible?.Hide();
        _visible = hint;
        var text = reason.Length > 0 ? $"{detail}\n<size=78%>{reason}</size>" : detail;
        Color? keyColor = kind switch
        {
            HintKind.KeepWithFaster => AgainstSlowing,
            HintKind.KeepWithSlower => AgainstSpeeding,
            _ => null,
        };
        var title = keyColor != null ? Texts.KeepPace : kind == HintKind.Jump && isDue ? Texts.Now : null;
        hint?.Show(text, title, keyColor, progress, isDue);
    }
}
