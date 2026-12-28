using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace RidingPrompts.Tests;

/// <summary>
/// Rides whole courses with every part that decides about the pace: the plan, its notice, the
/// schedule and the rest before a jump. The fences are random and some rows of them ask for more than
/// the weakest horses can ever have, so not every ride can end well.
/// </summary>
public sealed class WeakHorseTests(ITestOutputHelper output)
{
    private static readonly float[] Speeds = [-1f, 0f, 1f, 2.5f, 4.25f, 6.5f];

    /// <summary>Metres between the jumps of five rides, measured from ride logs.</summary>
    private static readonly int[][] Courses =
    [
        [30, 12, 27, 38, 8, 33, 18, 34, 17, 8, 7],
        [17, 14, 18, 7, 34, 17, 14, 19, 7, 33, 17, 13, 20, 7],
        [24, 16, 9, 38, 8, 28, 10, 41, 23, 16, 7, 38, 8, 29, 10],
        [43, 8, 19, 37, 41, 8, 18],
        [18, 7, 45, 5, 5, 5, 30, 5, 6, 14, 7],
    ];

    private static List<RestRule.Jump> RandomCourse(Random random, out float length)
    {
        var jumps = new List<RestRule.Jump>();
        var place = 0f;
        foreach (var gap in Courses[random.Next(Courses.Length)].Prepend(15))
        {
            place += gap;
            var needed = random.Next(3) == 0 ? 10f : 0f;
            Pace[] suited = random.Next(4) switch
            {
                0 => [Pace.Gallop],
                1 => [Pace.Canter],
                2 => [Pace.Trot, Pace.Canter, Pace.Gallop],
                _ => [Pace.Canter, Pace.Gallop],
            };
            jumps.Add(new RestRule.Jump(place, needed, 1 + random.Next(4), suited));
        }
        length = place + 15f;
        return jumps;
    }

    [Theory]
    [InlineData((int)PaceGoal.Free)]
    [InlineData((int)PaceGoal.Fastest)]
    public void HardlyAnyWeakHorseRunsOutWhenTheRiderFollowsTheHints(int goal)
    {
        const int rides = 3000;
        var (ranOut, weakJumps, jumpsRidden) = (0, 0, 0);
        for (var seed = 0; seed < rides; seed++)
        {
            var random = new Random(seed);
            var jumps = RandomCourse(random, out var length);
            var strength = 15f + 60f * (float)random.NextDouble();
            var endurance = 5f + 60f * (float)random.NextDouble();
            var keep = jumps.Any(jump => jump.Needed > 0f) ? 12f : 0f;

            var ride = Rehearsal.Ride((PaceGoal)goal, Speeds, jumps, length, strength, endurance, keep, 0f);
            Assert.True(ride.Seconds < 900f, $"horse {seed} never arrived");
            ranOut += ride.Finished ? 0 : 1;
            weakJumps += ride.WeakJumps;
            jumpsRidden += jumps.Count;
        }
        output.WriteLine($"{(PaceGoal)goal}: {ranOut} of {rides} rides ran out, {weakJumps} of {jumpsRidden} jumps with too little strength");
        Assert.True(ranOut < rides * 0.01f, $"{ranOut} of {rides}");
        Assert.True(weakJumps < jumpsRidden * 0.01f, $"{weakJumps} of {jumpsRidden}");
    }

    [Fact]
    public void WarnsOfARowThatAsksForMoreThanTheHorseCanHave()
    {
        var row = Enumerable.Range(0, 7).Select(i => new RestRule.Jump(30f + 6f * i, 0f, 4f, [Pace.Canter])).ToArray();

        Assert.False(Rehearsal.Ride(PaceGoal.Free, Speeds, row, 200f, 20f, 10f, 0f, 0f).Finished);
        Assert.True(Rehearsal.Ride(PaceGoal.Free, Speeds, row, 200f, 60f, 10f, 0f, 0f).Finished);
    }
}
