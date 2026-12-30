using Xunit;

namespace RidingPrompts.Tests;

public sealed class JumpMistakesTests
{
    private static readonly JumpAttempt Fine = new(
        Refused: false,
        KeyPressed: true,
        Offset: 0f,
        Earliest: -0.2f,
        Latest: 0.03f,
        ClearsNow: true,
        ClearsWhenStrong: true,
        Confident: true
    );

    [Fact]
    public void ALateKeyExplainsAKnockedFence() =>
        Assert.Equal(JumpProblem.TooLate, (Fine with { Offset = 0.18f }).Problem);

    [Fact]
    public void AJumpTheHorseIsTooWeakForIsNotBlamedOnTheTiming() =>
        Assert.Equal(JumpProblem.TooWeak, (Fine with { Offset = 0.18f, ClearsNow = false }).Problem);

    [Fact]
    public void AJumpThatNoStrengthClearsAtThisPaceNeedsAnotherPace() =>
        Assert.Equal(JumpProblem.WrongPace, (Fine with { ClearsNow = false, ClearsWhenStrong = false }).Problem);

    [Fact]
    public void ARefusalWithoutTheKeyIsAMissedKey() =>
        Assert.Equal(JumpProblem.KeyNotPressed, (Fine with { Refused = true, KeyPressed = false }).Problem);

    [Fact]
    public void AGoodJumpThatFailsAnywayStaysUnclear() => Assert.Equal(JumpProblem.Unclear, Fine.Problem);

    [Fact]
    public void ARefusalAndAKnockAtTheSameJumpCountOnce()
    {
        var mistakes = new JumpMistakes();
        for (var jump = 1; jump <= 7; jump++)
            mistakes.Add(jump, "late");

        Assert.False(mistakes.Add(3, "early"));
        var (shown, more) = mistakes.Summary();
        Assert.Equal(5, shown.Count);
        Assert.Equal(2, more);
    }
}
