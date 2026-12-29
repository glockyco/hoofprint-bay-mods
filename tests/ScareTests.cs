using System;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class ScareTests
{
    private static readonly Scare Usual = new(60f, 60, 0f);

    private static Course Track(params Scare[] scares) => new(120f, PaceGoal.Fastest, 60f, [], [], scares);

    [Theory]
    [InlineData(55, "Gallop", "Walk")]
    [InlineData(62, "Trot", "Walk")]
    [InlineData(62, "Canter", "balks")]
    [InlineData(75, "Canter", "Trot")]
    [InlineData(75, "Gallop", "balks")]
    [InlineData(82, "Gallop", "Canter")]
    [InlineData(95, "Gallop", "Gallop")]
    public void TrustDecidesHowFastAHorseMayCome(int trust, string pace, string after) =>
        Assert.Equal(after, Usual.Meet(Enum.Parse<Pace>(pace), trust)?.ToString() ?? "balks");

    [Theory]
    [InlineData(45)]
    [InlineData(62)]
    [InlineData(75)]
    [InlineData(95)]
    public void AHorseThatFollowsTheHintsNeitherBalksNorBolts(float trust)
    {
        var course = Track(Usual);
        var rider = new Rider(60f, 50f, trust);
        var plan = Preparation.For(course, rider, 0f);

        var rides = Enumerable.Range(0, 40).Select(seed => new GuidedRide(course, rider, plan.Planner, seed, reaction: 0.35f)).ToList();

        Assert.All(rides, ride => Assert.True(ride.Ride.HasArrived));
        var balked = rides.Where(ride => ride.Story.Any(line => line.Contains("BALKS"))).ToList();
        Assert.True(balked.Count <= 4, $"{balked.Count} of 40 balked\n" + string.Join("\n", balked.Take(3).SelectMany(ride => ride.Story.Append("--"))));
    }

    [Fact]
    public void AHorseNearAScaryThingBoltsAfterTooManyKeys()
    {
        var fear = new SimulatedFear(Track(Usual), 62f, new Random(1));
        var state = new RideState(57.5f, Pace.Walk, 50f);
        fear.Update(state, 0f, canStop: true);
        for (var i = 0; i < 5; i++)
            fear.Press();

        fear.Update(state with { Place = 58f }, 0.1f, canStop: true);

        Assert.True(fear.HasBolted);
    }

    [Fact]
    public void PraiseGetsATimidHorsePastSomethingVeryScary()
    {
        var course = Track(Usual with { Scariness = 90 });
        var rider = new Rider(60f, 50f, 60f);
        var plan = Preparation.For(course, rider, 0f);

        var arrived = Enumerable.Range(0, 40).Count(seed => new GuidedRide(course, rider, plan.Planner, seed, reaction: 0.35f).Ride.HasArrived);

        Assert.True(arrived >= 32, $"{arrived} of 40");
    }
}
