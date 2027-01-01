using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class FenceTests
{
    /// <summary>In a recorded ride the key came 0.1 s after the hint, too late for the water at a gallop.</summary>
    [Theory]
    [InlineData("Forest Water 200", 90, 4, "Gallop")]
    [InlineData("Forest Stones 90", 120, 4, "Canter")]
    [InlineData("Fence Vertical 100", 150, 6, "Canter")]
    public void APromptRiderIsInTime(string name, int height, int airtime, string pace)
    {
        var window = new Jump(0f, height, airtime, 0, Fence.Of(name)).Try(System.Enum.Parse<Pace>(pace), 60f).Key;

        Assert.InRange(window.Cue, window.Earliest + 0.01f, window.Latest - 0.12f);
    }

    /// <summary>Jumps of a player that knocked the fence or cleared it, by the seconds from the take-off point.</summary>
    [Theory]
    [InlineData("DIY TiresWithPole 25", 30, 4, "Trot", -0.18f, false)]
    [InlineData("DIY TiresWithPole 25", 30, 4, "Trot", -0.08f, true)]
    [InlineData("DIY Spades 70", 120, 4, "Trot", -0.25f, false)]
    [InlineData("DIY Spades 70", 120, 4, "Trot", -0.04f, true)]
    [InlineData("DIY TiresWithPole Oxer 70", 90, 6, "Trot", 0.03f, false)]
    [InlineData("DIY TiresWithPole Oxer 70", 90, 6, "Trot", 0.15f, true)]
    [InlineData("DIY BarrelWithPole 70", 90, 4, "Canter", -0.16f, false)]
    [InlineData("DIY BarrelWithPole 70", 90, 4, "Canter", -0.08f, true)]
    [InlineData("Fence Vertical 60", 90, 4, "Canter", -0.22f, false)]
    [InlineData("Fence Vertical 60", 90, 4, "Canter", 0.09f, true)]
    [InlineData("CrossCountry BankUp 70", 60, 4, "Gallop", -0.10f, false)]
    [InlineData("CrossCountry BankUp 70", 60, 4, "Gallop", 0.10f, true)]
    [InlineData("CrossCountry BankDown 70", 60, 4, "Canter", 0.12f, false)]
    [InlineData("CrossCountry BankUp 90", 90, 4, "Gallop", 0f, false, 2)]
    [InlineData("CrossCountry BankUp 90", 90, 4, "Gallop", 0.16f, true, 2)]
    [InlineData("CrossCountry BankUp 90", 90, 4, "Canter", -0.16f, true, 2)]
    public void TheWindowAgreesWithRealJumps(string name, int height, int airtime, string pace, float offset, bool isClean, int extra = 0)
    {
        var window = new Jump(0f, height, airtime, extra, Fence.Of(name)).Try(System.Enum.Parse<Pace>(pace), 25f).Key;

        Assert.Equal(isClean, offset >= window.Earliest && offset <= window.Latest);
    }

    /// <summary>The courses of a list are read side by side. In a player's game that broke the table, and every course lost its text.</summary>
    [Fact]
    public void CoursesReadSideBySideKnowTheirFences()
    {
        var names = Enumerable.Range(0, 5000).Select(copy => $"RidingObstacle Fence Vertical 100(Clone) ({copy})").ToArray();

        Parallel.For(0, 24, _ => Assert.All(names, name => Assert.Equal("Fence Vertical 100", Fence.Of(name).Name)));
    }

    [Fact]
    public void AnUnknownFenceGetsTheUsualValues()
    {
        var unknown = new Jump(0f, 90, 4, 0, Fence.Of("RidingObstacle Moon Crater 900(Clone)"));

        Assert.InRange(unknown.TakeOffAt(Pace.Canter), -3f, -2f);
        Assert.True(unknown.Try(Pace.Canter, 60f).IsClean);
        Assert.False(unknown.Try(Pace.Trot, 5f).IsClean);
    }

    /// <summary>Seen in recorded rides of horses with little strength.</summary>
    [Theory]
    [InlineData("CrossCountry Vertical 100", 150, 6, "Canter", 16f, "clean")]
    [InlineData("CrossCountry Vertical 100", 150, 6, "Canter", 9f, "fall")]
    [InlineData("CrossCountry Vertical 100", 150, 6, "Trot", 14f, "fall")]
    [InlineData("CrossCountry Tripplebar 90", 150, 6, "Canter", 24f, "clean")]
    [InlineData("CrossCountry Oxer 90", 150, 8, "Trot", 21f, "fall")]
    [InlineData("Forest Watergulley 200", 90, 6, "Gallop", 17f, "clean")]
    [InlineData("Forest Watergulley 200", 90, 6, "Gallop", 9f, "fall")]
    [InlineData("Forest Logpile 75", 120, 6, "Canter", 15f, "clean")]
    [InlineData("Forest Stones 90", 120, 4, "Trot", 9f, "knock")]
    [InlineData("Fence Vertical 100", 150, 6, "Canter", 52f, "clean")]
    [InlineData("Fence Vertical 100", 150, 6, "Gallop", 60f, "knock")]
    public void TheShapeOfTheFenceDecides(string name, int height, int airtime, string pace, float strength, string outcome)
    {
        var flight = new Jump(0f, height, airtime, 0, Fence.Of($"RidingObstacle {name}(Clone)")).Try(System.Enum.Parse<Pace>(pace), strength);

        Assert.Equal(outcome, flight.IsClean ? "clean" : flight.Falls ? "fall" : "knock");
    }
}
