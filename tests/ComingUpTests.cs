using System.Linq;
using RidingPrompts;
using Xunit;

public sealed class ComingUpTests
{
    private static string Read(Pace current, params (float Distance, Pace? Pace)[] jumps) =>
        string.Join(", ", ComingUp.Steps(jumps.Select(j => new JumpAhead(j.Distance, j.Pace)).ToArray(), current).Select(s => s.Pace?.ToString() ?? $"{s.Jumps}"));

    [Fact]
    public void Close_jumps_are_announced_as_one_group() =>
        Assert.Equal("3, 1", Read(Pace.Canter, (10, null), (15, null), (20, null), (40, null)));

    [Fact]
    public void Pace_comes_before_the_jump_that_needs_it() =>
        Assert.Equal("Canter, 1", Read(Pace.Trot, (12, Pace.Canter)));

    [Fact]
    public void Pace_is_not_repeated_for_the_next_jump() =>
        Assert.Equal("Canter, 1, 1", Read(Pace.Trot, (12, Pace.Canter), (40, Pace.Canter)));

    [Fact]
    public void Pace_change_splits_a_group() =>
        Assert.Equal("1, Canter, 1", Read(Pace.Trot, (12, null), (18, Pace.Canter)));

    [Fact]
    public void Nothing_ahead_shows_nothing() => Assert.Equal("", Read(Pace.Trot));
}
