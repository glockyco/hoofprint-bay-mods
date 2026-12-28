using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

/// <summary>Rides every course of the game with the hints, on horses and with riders of all kinds.</summary>
public abstract class PlannerTests
{
    protected const int RidesEach = 6;

    private protected static readonly (float Strength, float Endurance)[] Horses = [(25f, 15f), (60f, 50f), (95f, 90f)];
    private protected static readonly float[] Trusts = [40f, 65f, 90f];

    /// <summary>Seconds from seeing a hint to pressing the key, and the share of hints that go unnoticed at first.</summary>
    private protected static readonly (float Reaction, double Overlooks)[] Riders = [(0.25f, 0), (0.35f, 0), (0.5f, 0), (0.35f, 0.15)];

    public static IEnumerable<object[]> CourseNames => Courses.All.Select(course => new object[] { course.Name }).Distinct();

    private protected static Course Find(string name) => Courses.All.First(course => course.Name == name).Course;

    private protected static List<GuidedRide> Ride(Course course, Rider rider, Preparation plan, float reaction, double overlooks, int count = RidesEach) =>
        Enumerable.Range(0, count).Select(seed => new GuidedRide(course, rider, plan.Planner, seed, reaction, overlooks)).ToList();
}

public sealed class CalmHintTests : PlannerTests
{
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void HintsAreCalmAndNeverLeaveTheRiderStuck(string name)
    {
        var course = Find(name);
        foreach (var (strength, endurance) in Horses)
        {
            foreach (var trust in Trusts)
            {
                var rider = new Rider(strength, endurance, trust);
                var plan = Preparation.For(course, rider, 0f);
                foreach (var (reaction, overlooks) in Riders)
                {
                    var rides = Ride(course, rider, plan, reaction, overlooks);
                    var where = $"{rider}, reaction {reaction} s, overlooks {overlooks}";
                    Assert.True(rides.All(ride => ride.Ride.HasArrived || ride.Ride.IsOutOfStrength || ride.Ride.HasBolted), $"stuck: {where}");
                    Assert.True(rides.Sum(ride => ride.Ride.Falls) == 0, $"falls: {where}");
                    var minutes = rides.Sum(ride => ride.Ride.Seconds) / 60f;
                    Assert.True(rides.Sum(ride => ride.Flashes) / minutes < 3f, $"{rides.Sum(ride => ride.Flashes) / minutes:F1} flashing hints per minute: {where}");
                }
            }
        }
    }
}

public sealed class ForecastTests : PlannerTests
{
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void TheForecastComesTrueForTheUsualRider(string name)
    {
        var course = Find(name);
        foreach (var (strength, endurance) in Horses)
        {
            foreach (var trust in Trusts)
            {
                var rider = new Rider(strength, endurance, trust);
                var plan = Preparation.For(course, rider, 0f);
                var rides = Ride(course, rider, plan, reaction: 0.35f, overlooks: 0, count: 30);
                var share = rides.Average(ride => ride.Ride.Succeeded ? 1f : 0f);
                Assert.True(System.Math.Abs(share - plan.Outlook.FinishChance) < 0.3f, $"{rider}: forecast {plan.Outlook}, but {share:P0} succeeded");
            }
        }
    }
}

public sealed class StrongHorseTests : PlannerTests
{
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void AStrongHorseFinishesTheCourse(string name)
    {
        var course = Find(name);
        var rider = new Rider(100f, 100f, 90f);
        var rides = Ride(course, rider, Preparation.For(course, rider, 0f), reaction: 0.35f, overlooks: 0, count: 20);

        Assert.True(rides.Count(ride => ride.Ride.Succeeded) >= 18, $"{rides.Count(ride => ride.Ride.Succeeded)} of 20, {rides.Average(ride => ride.Ride.Seconds):F0} s of {course.TimeLimit}, {rides.Average(ride => ride.Ride.Knocks):F1} knocks");
    }
}

public sealed class StrengthToFinishTests : PlannerTests
{
    [Theory]
    [InlineData("train.showjumping1")]
    [InlineData("train.crosscountry1")]
    [InlineData("trail.forestCrossCountry")]
    public void AHorseWithTheSuggestedStrengthFinishes(string name)
    {
        var course = Find(name);
        var weak = new Rider(25f, 15f, 60f);

        var strength = Preparation.StrengthToFinish(course, weak);

        Assert.NotNull(strength);
        var trained = weak with { MaxStrength = strength.Value };
        var rides = Ride(course, trained, Preparation.For(course, trained, 0f), reaction: 0.35f, overlooks: 0, count: 30);
        Assert.True(rides.Count(ride => ride.Ride.Succeeded) >= 20, $"strength {strength}: {rides.Count(ride => ride.Ride.Succeeded)} of 30");
    }
}

public sealed class GateLessonTests : PlannerTests
{
    /// <summary>The time a change of pace takes depends on trust, so an error may show at one value only.</summary>
    [Theory]
    [InlineData("train.trotCanterJump")]
    [InlineData("train.lungeingWalkTrot")]
    [InlineData("train.lungeingWTC")]
    [InlineData("train.lungeingTransitions")]
    public void EveryTrustPassesTheGates(string name)
    {
        var course = Find(name);
        for (var trust = 35f; trust <= 100f; trust += 1f)
        {
            var rider = new Rider(60f, 50f, trust);
            var rides = Ride(course, rider, Preparation.For(course, rider, 0f), reaction: 0.35f, overlooks: 0);
            Assert.True(rides.Count(ride => ride.Ride.Succeeded) >= rides.Count - 1, $"trust {trust}: missed {rides.Average(ride => ride.Ride.MissedGates):F1} gates");
        }
    }
}
