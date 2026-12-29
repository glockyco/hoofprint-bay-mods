using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class StallTests : PlannerTests
{
    /// <summary>
    /// In a recorded ride the horse refused a fence right behind something scary and then went back and
    /// forth there for minutes. A timid horse may need half a minute, because it has to calm down first.
    /// </summary>
    [Theory]
    [MemberData(nameof(CourseNames))]
    public void ARefusalBehindSomethingScaryLeadsToNoEndlessLoop(string name)
    {
        var course = Find(name);
        var stuck = new List<string>();
        foreach (var jump in course.Jumps)
        {
            if (!course.Scares.Any(scare => scare.Place < jump.RefusedAt && scare.Place > jump.RefusedAt - 6f))
                continue;
            var end = Math.Min(course.Length, jump.Place + 15f);
            var left = course with { Length = end, Jumps = course.Jumps.Where(other => other.Place < end).ToList(), Scares = course.Scares.Where(scare => scare.Place < end).ToList() };
            foreach (var trust in new[] { 45f, 56f, 65f, 80f })
            {
                var rider = new Rider(60f, 50f, trust);
                var planner = new Planner(left, rider, 1f);
                foreach (var behind in new[] { -0.4f, 0f, 0.3f })
                {
                    for (var seed = 1; seed <= 3; seed++)
                    {
                        var ride = new GuidedRide(left, rider, planner, seed, from: new RideState(jump.RefusedAt + behind, Pace.Stand, 60f));
                        if (ride.LongestStall > 45f || !ride.Ride.HasArrived)
                            stuck.Add($"trust {trust} at {jump.Place} m, seed {seed}: {ride.LongestStall:F0} s without getting on, bolted {ride.Ride.HasBolted}");
                    }
                }
            }
        }
        Assert.True(stuck.Count == 0, $"{stuck.Count} rides stuck\n" + string.Join("\n", stuck.Take(6)));
    }
}
