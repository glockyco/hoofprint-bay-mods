using Xunit;

namespace RidingPrompts.Tests;

public sealed class HintChoiceTests
{
    private static readonly Demands Nothing = new(
        IsScared: false,
        Scary: HintKind.None,
        Current: Pace.Canter,
        Change: null,
        ChangeSeconds: float.PositiveInfinity,
        JumpSeconds: float.PositiveInfinity,
        Keep: HintKind.None,
        KeepSeconds: float.PositiveInfinity,
        IsFlying: false,
        IsOtherPathBetter: false
    );

    private static PaceChange Change(Pace pace, float seconds) => new(seconds, pace, PaceReason.ForJump, default);

    [Fact]
    public void AStopThatIsDueComesBeforeTheJumpItIsFor() =>
        Assert.Equal(HintKind.Slower, HintChoice.Choose(Nothing with { Change = Change(Pace.Stand, 0f), JumpSeconds = 1.2f }));

    [Fact]
    public void AChangeAfterTheJumpWaits() =>
        Assert.Equal(HintKind.Jump, HintChoice.Choose(Nothing with { Change = Change(Pace.Walk, 0.9f), JumpSeconds = 0.4f }));

    [Fact]
    public void InTheAirOnlyKeysForTheLandingCount()
    {
        var flying = Nothing with { IsFlying = true };

        Assert.Equal(HintKind.None, HintChoice.Choose(flying with { IsOtherPathBetter = true }));
        Assert.Equal(HintKind.Jump, HintChoice.Choose(flying with { JumpSeconds = 0.8f }));
        Assert.Equal(HintKind.Slower, HintChoice.Choose(flying with { Change = Change(Pace.Trot, 0.2f), ChangeSeconds = 0.2f, JumpSeconds = 0.8f }));
    }

    [Fact]
    public void AJumpWaitsForAChangeOfPaceThatBelongsBeforeIt() =>
        Assert.Equal(HintKind.None, HintChoice.Choose(Nothing with { ChangeSeconds = 0.7f, JumpSeconds = 1.3f }));

    /// <summary>In two recorded falls the jump hint hid the warning, and the horse galloped at a fence that only a canter clears.</summary>
    [Fact]
    public void AHorseThatIsAboutToSpeedUpBeforeAJumpIsHeldFirst()
    {
        var restless = Nothing with { Keep = HintKind.KeepWithSlower, KeepSeconds = 0.7f };

        Assert.Equal(HintKind.KeepWithSlower, HintChoice.Choose(restless with { JumpSeconds = 1.1f }));
        Assert.Equal(HintKind.Jump, HintChoice.Choose(restless with { JumpSeconds = 0.5f }));
        // The game takes this key in the air as well.
        Assert.Equal(HintKind.KeepWithSlower, HintChoice.Choose(restless with { IsFlying = true }));
    }

    [Fact]
    public void AScaredHorseThatHasToWaitGetsNoOtherHint() =>
        Assert.Equal(HintKind.None, HintChoice.Choose(Nothing with { IsScared = true, Change = Change(Pace.Trot, 0f) }));

    [Fact]
    public void AtAForkOnlyAJumpComesBeforeThePath()
    {
        var fork = Nothing with { IsOtherPathBetter = true };

        Assert.Equal(HintKind.OtherPath, HintChoice.Choose(fork with { Change = Change(Pace.Gallop, 0f), ChangeSeconds = 0f }));
        Assert.Equal(HintKind.Jump, HintChoice.Choose(fork with { JumpSeconds = 0.5f }));
    }

    /// <summary>In ten recorded rides the jump hint flashed up 24 times for up to 0.21 s while the horse was still changing its pace.</summary>
    [Fact]
    public void AJumpHintDoesNotFlashUpWhileTheHorseChangesItsPace()
    {
        var steady = new SteadyChoice();
        steady.Want(HintKind.Jump, 10f);

        Assert.Equal(HintKind.None, steady.At(10.2f, 1.2f));
        Assert.Equal(HintKind.Jump, steady.At(10.25f, 1.15f));
    }

    [Fact]
    public void AJumpHintThatIsDueSoonComesAtOnce()
    {
        var steady = new SteadyChoice();
        steady.Want(HintKind.Jump, 10f);

        Assert.Equal(HintKind.Jump, steady.At(10f, 0.5f));
    }
}
