using System;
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
                    Assert.True(rides.Sum(ride => ride.Ride.FallsFromHaste) == 0, $"falls: {where}");
                    // A horse may drop to a walk right before a fence, but it must not refuse the same one again and again.
                    Assert.True(rides.All(ride => ride.Ride.Refusals <= 5), $"up to {rides.Max(ride => ride.Ride.Refusals)} refusals: {where}");
                    var minutes = rides.Sum(ride => ride.Ride.Seconds) / 60f;
                    Assert.True(rides.Sum(ride => ride.Flashes) / minutes < 3.5f, $"{rides.Sum(ride => ride.Flashes) / minutes:F1} flashing hints per minute: {where}");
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
                var rides = Enumerable.Range(0, 30).Select(seed => new GuidedRide(course, rider, plan.Planner, seed, plan: course.Goal == PaceGoal.WithinLimit ? plan : null)).ToList();
                var share = rides.Average(ride => ride.Ride.Succeeded ? 1f : 0f);
                Assert.True(Math.Abs(share - plan.Outlook.FinishChance) < 0.3f, $"{rider}: forecast {plan.Outlook}, but {share:P0} succeeded");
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
        var plan = Preparation.For(course, rider, 0f);
        var rides = Enumerable.Range(0, 20).Select(seed => new GuidedRide(course, rider, plan.Planner, seed, plan: course.Goal == PaceGoal.WithinLimit ? plan : null)).ToList();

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

public sealed class CourseAdviceTests : PlannerTests
{
    [Fact]
    public void AWeakAndTimidHorseLearnsWhatItIsMissing()
    {
        var course = Find("competition.crosscountryH");
        var weak = new Rider(25f, 15f, 60f);
        var outlook = Preparation.For(course, weak, 0f).Outlook;
        var strong = new Rider(100f, 100f, 95f);

        Assert.Equal(50, outlook.StrengthForJumps);
        Assert.InRange(outlook.Mistakes, 3f, 13f);
        // Strength comes first, because confidence alone does not carry a horse over these jumps.
        Assert.True(Preparation.NeedsConfidence(course, new Rider(60f, 50f, 60f)));
        Assert.InRange(Preparation.For(course, strong, 0f).Outlook.Mistakes, 0f, 1f);
        Assert.False(Preparation.NeedsConfidence(course, strong));
        Assert.False(Preparation.NeedsConfidence(Find("train.showjumping1"), weak));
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

public sealed class FreshStartTests : PlannerTests
{
    /// <summary>After a refusal or a fall the horse stands close to the fence and needs a new run-up.</summary>
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void AHorseThatStandsBeforeAFenceGetsOverIt(string name)
    {
        var course = Find(name);
        foreach (var (strength, endurance) in Horses)
        {
            var rider = new Rider(strength, endurance, 65f);
            foreach (var jump in course.Jumps)
            {
                var start = new RideState(Math.Max(0f, jump.TakeOffAt(Pace.Walk) - 0.4f), Pace.Stand, strength / 2f);
                // Further on, the horse's own ideas lead to refusals that have nothing to do with this start.
                var end = Math.Min(course.Length, jump.Place + 30f);
                var left = course with { Length = end, Jumps = course.Jumps.Where(other => other.Place < end).ToList() };
                var ride = new GuidedRide(left, rider, new Planner(left, rider, 1f), seed: 1, from: start).Ride;
                Assert.True((ride.HasArrived || ride.IsOutOfStrength || ride.HasBolted) && ride.Refusals <= 2, $"{rider} before the fence at {jump.Place} m: {ride.Refusals} refusals, {ride.State}");
            }
        }
    }

    /// <summary>In a recorded ride the horse stood up to 0.3 m behind the point of refusal, and five times the hint was to walk on into the same fence.</summary>
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void AHorseThatHasRefusedIsNotSentIntoTheSameFence(string name)
    {
        var course = Find(name);
        var rider = new Rider(60f, 50f, 65f);
        var planner = new Planner(course, rider, 1f);
        foreach (var jump in course.Jumps.Where(jump => jump.IsRefusedAt(Pace.Walk)))
        {
            for (var place = jump.RefusedAt; place < jump.RefusedAt + 0.4f; place += 0.1f)
                Assert.False(planner.Advise(new RideState(place, Pace.Stand, 50f)) >= Pace.Walk, $"{place - jump.RefusedAt:F1} m behind the refusal of the fence at {jump.Place} m");
        }
    }
}

public sealed class DeadEndTests : PlannerTests
{
    /// <summary>In a recorded ride a wide fence stopped the horse sooner than the plan expected, and the same hint came for four minutes.</summary>
    [Theory]
    [InlineData("competition.crosscountryH")]
    [InlineData("train.gridwork")]
    [InlineData("competition.showjumpingH")]
    public void AnUnknownStopBehindTheHorseIsLearned(string name)
    {
        var course = Find(name);
        foreach (var (strength, endurance) in Horses)
        {
            var rider = new Rider(strength, endurance, 65f);
            foreach (var jump in course.Jumps)
            {
                var start = new RideState(jump.AfterFall + 0.5f, Pace.Stand, strength / 2f);
                var end = Math.Min(course.Length, jump.Place + 30f);
                // Without a run-up, no hint could help.
                if (start.Place > end - 5f || course.Jumps.Any(other => other.Place > jump.Place && other.TakeOffAt(Pace.Canter) < start.Place + 1.2f))
                    continue;
                var left = course with { Length = end, Jumps = course.Jumps.Where(other => other.Place < end).ToList() };
                var ride = new GuidedRide(left, rider, new Planner(left, rider, 1f), seed: 1, from: start, hiddenStop: start.Place - 0.1f);
                var backUps = ride.Story.Count(line => line.Contains("hint BackUp"));
                Assert.True(ride.Ride.Seconds < 60f && backUps <= 2, $"{rider} behind the fence at {jump.Place} m: {ride.Ride.Seconds:F0} s, {backUps} times back, {ride.Ride.State}");
            }
        }
    }

    [Fact]
    public void HintsThatChangeNothingGoQuiet()
    {
        var hints = new UnheededHints();
        var quiet = 0;
        for (var second = 0f; second < 30f; second += 0.5f)
            quiet += hints.AreFutile(place: 10f, Pace.Stand, second, hasFollowed: true) ? 1 : 0;

        Assert.InRange(quiet, 20, 50);
        Assert.False(hints.AreFutile(place: 12f, Pace.Walk, 30f, hasFollowed: false));
    }
}

public sealed class StubbornHorseTests : PlannerTests
{
    /// <summary>Horses that stop, hurry or dawdle by themselves still get hints that bring them on.</summary>
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void NoTemperLeavesTheRiderStuck(string name)
    {
        var course = Find(name);
        var horses = new[]
        {
            new Rider(60f, 50f, 20f),
            new Rider(60f, 50f, 60f, Temper.Energetic),
            new Rider(60f, 50f, 60f, Temper.Calm),
            new Rider(60f, 50f, 60f, Temper.Explosive),
        };
        foreach (var rider in horses)
        {
            var rides = Ride(course, rider, Preparation.For(course, rider, 0f), reaction: 0.35f, overlooks: 0);
            // A horse that hardly trusts its rider may refuse on the longest course until the time of the simulation is up.
            var stuck = rides.Count(ride => !ride.Ride.HasArrived && !ride.Ride.IsOutOfStrength && !ride.Ride.HasBolted);
            Assert.True(stuck <= (rider.Trust < RideRules.ConfidentTrust ? 1 : 0), $"{stuck} stuck: {rider}, {rides.Max(ride => ride.Ride.Refusals)} refusals");
        }
    }
}
