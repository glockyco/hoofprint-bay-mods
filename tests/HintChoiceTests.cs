using Xunit;

namespace RidingPrompts.Tests;

public sealed class HintChoiceTests
{
    private static readonly Demands Nothing = new(
        IsScared: false,
        Scary: HintKind.None,
        Current: Pace.Canter,
        Change: null,
        JumpSeconds: float.PositiveInfinity,
        Keep: HintKind.None,
        IsFlying: false,
        IsOtherPathBetter: false
    );

    private static PaceChange Change(Pace pace, float seconds) => new(seconds, pace, PaceReason.ForJump);

    [Fact]
    public void AStopThatIsDueComesBeforeTheJumpItIsFor() =>
        Assert.Equal(HintKind.Slower, HintChoice.Choose(Nothing with { Change = Change(Pace.Stand, 0f), JumpSeconds = 1.2f }));

    [Fact]
    public void AChangeAfterTheJumpWaits() =>
        Assert.Equal(HintKind.Jump, HintChoice.Choose(Nothing with { Change = Change(Pace.Walk, 0.9f), JumpSeconds = 0.4f }));

    [Fact]
    public void InTheAirOnlyTheNextJumpCounts()
    {
        var flying = Nothing with { IsFlying = true, Change = Change(Pace.Trot, 0f), Keep = HintKind.KeepWithSlower };

        Assert.Equal(HintKind.None, HintChoice.Choose(flying));
        Assert.Equal(HintKind.Jump, HintChoice.Choose(flying with { JumpSeconds = 0.8f }));
    }

    [Fact]
    public void AScaredHorseThatHasToWaitGetsNoOtherHint() =>
        Assert.Equal(HintKind.None, HintChoice.Choose(Nothing with { IsScared = true, Change = Change(Pace.Trot, 0f) }));

    [Fact]
    public void ThePathWaitsForEverythingElse()
    {
        var fork = Nothing with { IsOtherPathBetter = true };

        Assert.Equal(HintKind.OtherPath, HintChoice.Choose(fork));
        Assert.Equal(HintKind.KeepWithSlower, HintChoice.Choose(fork with { Keep = HintKind.KeepWithSlower }));
    }
}
