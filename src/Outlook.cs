namespace RidingPrompts;

/// <summary>What can fail a ride or cost penalties, worst first.</summary>
internal enum RideProblem
{
    None,
    TooWeak,
    JumpsTooHigh,
    TooSlow,
    Overworked,
    LowConfidence,
}

/// <summary>What to expect from the rest of a ride. The chance covers only what is down to luck.</summary>
/// <param name="FinishChance">The chance that no random event ends or fails the ride, if the player rides well.</param>
/// <param name="FastestTime">The finishing time if the horse spends all the strength it can spare.</param>
/// <param name="JumpsTooHigh">Jumps in the whole ride that the horse cannot clear even with full strength.</param>
/// <param name="Problem">The main reason why the ride may fail or cost penalties.</param>
/// <param name="IsOutOfReach">The problem fails the ride, however well the player rides.</param>
internal readonly record struct Outlook(
    float FinishChance,
    float FastestTime,
    float TimeLimit,
    int JumpsTooHigh,
    RideProblem Problem,
    bool IsOutOfReach
);
