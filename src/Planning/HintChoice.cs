namespace RidingPrompts;

/// <summary>What the one large hint can ask for.</summary>
internal enum HintKind
{
    None,
    Faster,
    Slower,
    BackUp,

    /// <summary>The key against a change of pace that the horse is about to make by itself.</summary>
    KeepWithFaster,
    KeepWithSlower,
    Jump,
    OtherPath,

    /// <summary>Praise calms a curious horse.</summary>
    Praise,
}

/// <summary>Everything that wants the rider's attention at one moment.</summary>
/// <param name="IsScared">Something scary is near, and only Scary counts, even if it is None.</param>
/// <param name="Scary">What helps with it.</param>
/// <param name="Change">The next change of pace that the guide wants to show, or null.</param>
/// <param name="ChangeSeconds">Until the next planned change of pace, which may be too far away for a hint, or infinity.</param>
/// <param name="JumpSeconds">Until the jump key is due, or infinity.</param>
/// <param name="Keep">The key that keeps the pace, if the horse is about to change it for the worse.</param>
/// <param name="KeepSeconds">Until the horse does so, or infinity.</param>
internal readonly record struct Demands(
    bool IsScared,
    HintKind Scary,
    Pace Current,
    PaceChange? Change,
    float ChangeSeconds,
    float JumpSeconds,
    HintKind Keep,
    float KeepSeconds,
    bool IsFlying,
    bool IsOtherPathBetter
);

/// <summary>Decides which single hint the rider sees. This is the only place where hints compete.</summary>
internal static class HintChoice
{
    /// <summary>The jump hint appears this long before its key is due.</summary>
    public const float JumpLeadSeconds = 1.5f;

    /// <summary>
    /// The key for a jump changes its color this long before the best moment, because a rider who waits
    /// for the color presses about a quarter of a second after it. The bar is full at the best moment itself.
    /// </summary>
    public const float ReactionSeconds = 0.25f;

    /// <summary>A change that the horse makes this long after a jump can still be stopped in the air.</summary>
    private const float KeyInTheAir = 0.7f;

    /// <summary>The rider needs this long for the jump key after any other hint.</summary>
    private const float TimeForJumpKey = 0.6f;

    public static HintKind Choose(in Demands demands)
    {
        // What is due first comes first, so a jump waits for a change of pace that belongs before it.
        var isJumpNear = demands.JumpSeconds < JumpLeadSeconds && demands.JumpSeconds <= demands.ChangeSeconds;
        if (demands.IsScared && !demands.IsFlying)
            return demands.Scary;
        // The game lets the rider switch only for about a second, and that needs a single key.
        if (demands.IsOtherPathBetter && !isJumpNear && !demands.IsFlying)
            return HintKind.OtherPath;
        // In the air this announces the key for the landing.
        if (demands.Change is { } change && change.Pace != demands.Current && change.Seconds < demands.JumpSeconds)
        {
            return change.Pace == Pace.BackUp ? HintKind.BackUp
                : change.Pace > demands.Current ? HintKind.Faster
                : HintKind.Slower;
        }
        // At the wrong pace the jump would fail, however well it is timed. Right after a jump there would be
        // no time for the key.
        var isBeforeJump = demands.KeepSeconds < demands.JumpSeconds;
        var isRightAfterJump = demands.KeepSeconds < demands.JumpSeconds + KeyInTheAir && demands.JumpSeconds > TimeForJumpKey;
        if (demands.Keep != HintKind.None && (isBeforeJump || isRightAfterJump))
            return demands.Keep;
        return isJumpNear ? HintKind.Jump : HintKind.None;
    }
}

/// <summary>
/// Waits a moment before a new kind of hint, so that nothing flashes up for an instant. A jump whose key
/// is due soon comes at once.
/// </summary>
internal sealed class SteadyChoice
{
    public const float Seconds = 0.15f;

    /// <summary>A change of pace takes this long to show, and until then the next jump seems to be the next thing to do.</summary>
    private const float JumpSeconds = 0.22f;

    /// <summary>A jump key due sooner than this has no time to wait.</summary>
    private const float SoonSeconds = 0.8f;

    private HintKind _wanted;
    private float _since;

    /// <returns>Whether a new kind of hint is wanted since this call.</returns>
    public bool Want(HintKind kind, float time)
    {
        if (kind == _wanted)
            return false;
        (_wanted, _since) = (kind, time);
        return true;
    }

    /// <param name="jumpSeconds">Until the jump key is due, or infinity.</param>
    public HintKind At(float time, float jumpSeconds)
    {
        var wait = _wanted != HintKind.Jump ? Seconds : jumpSeconds > SoonSeconds ? JumpSeconds : 0f;
        return time >= _since + wait ? _wanted : HintKind.None;
    }
}
