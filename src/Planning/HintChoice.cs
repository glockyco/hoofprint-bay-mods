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
/// <param name="JumpSeconds">Until the jump key is due, or infinity.</param>
/// <param name="Keep">The key that keeps the pace, if the horse is about to change it for the worse.</param>
internal readonly record struct Demands(
    bool IsScared,
    HintKind Scary,
    Pace Current,
    PaceChange? Change,
    float JumpSeconds,
    HintKind Keep,
    bool IsFlying,
    bool IsOtherPathBetter
);

/// <summary>Decides which single hint the rider sees. This is the only place where hints compete.</summary>
internal static class HintChoice
{
    /// <summary>The jump hint appears this long before its key is due.</summary>
    public const float JumpLeadSeconds = 1.5f;

    public static HintKind Choose(in Demands demands)
    {
        var isJumpNear = demands.JumpSeconds < JumpLeadSeconds;
        // In the air no other key does anything, but the next jump of a combination may be close.
        if (demands.IsFlying)
            return isJumpNear ? HintKind.Jump : HintKind.None;
        if (demands.IsScared)
            return demands.Scary;
        // The plan never puts a change into the time that the jump needs, so what is due first comes first.
        if (demands.Change is { } change && change.Pace != demands.Current && change.Seconds < demands.JumpSeconds)
        {
            return change.Pace == Pace.BackUp ? HintKind.BackUp
                : change.Pace > demands.Current ? HintKind.Faster
                : HintKind.Slower;
        }
        if (isJumpNear)
            return HintKind.Jump;
        if (demands.Keep != HintKind.None)
            return demands.Keep;
        return demands.IsOtherPathBetter ? HintKind.OtherPath : HintKind.None;
    }
}
