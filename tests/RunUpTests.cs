using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class RunUpTests
{
    private const float Needed = 4f;

    /// <summary>Rides a whole run-up with a rider who follows each step, and returns the steps in order.</summary>
    private static List<RunUp.Step> Ride(float room, float wallBehind)
    {
        var runUp = new RunUp();
        var steps = new List<RunUp.Step>();
        var pace = Pace.Stand;
        float[] speeds = [-1f, 0f, 1f, 2.5f, 4.25f, 6.5f];
        for (var time = 0f; room > 0f && time < 30f; time += 0.1f)
        {
            var step = runUp.Update(room, Needed, pace, Pace.Trot, time);
            if (steps.LastOrDefault() != step)
                steps.Add(step);
            pace = step switch
            {
                RunUp.Step.BackUp => Pace.BackUp,
                RunUp.Step.SpeedUp when pace < Pace.Trot => pace + 1,
                _ => pace,
            };
            room = System.Math.Min(wallBehind, room - speeds[(int)pace] * 0.1f);
        }
        return steps;
    }

    [Fact]
    public void ARefusalLeadsToEachStepOnce() =>
        Assert.Equal([RunUp.Step.BackUp, RunUp.Step.SpeedUp, RunUp.Step.Approach], Ride(room: 0.5f, wallBehind: 100f));

    [Fact]
    public void AHorseThatCannotGoBackGoesWithTheRoomItHas() =>
        Assert.Equal([RunUp.Step.BackUp, RunUp.Step.SpeedUp, RunUp.Step.Approach], Ride(room: 0.5f, wallBehind: 1.5f));

    [Fact]
    public void AHorseThatStopsOnItsWayGetsHelpAgain()
    {
        var runUp = new RunUp();
        Assert.Equal(RunUp.Step.BackUp, runUp.Update(1f, Needed, Pace.Stand, Pace.Trot, 0f));
        Assert.Equal(RunUp.Step.SpeedUp, runUp.Update(4f, Needed, Pace.BackUp, Pace.Trot, 3f));
        Assert.Equal(RunUp.Step.Approach, runUp.Update(3f, Needed, Pace.Trot, Pace.Trot, 4f));

        Assert.Equal(RunUp.Step.BackUp, runUp.Update(1.5f, Needed, Pace.Stand, Pace.Trot, 5f));
    }

    [Fact]
    public void AHorseThatStopsFarFromTheJumpGetsTheUsualHints()
    {
        var runUp = new RunUp();
        runUp.Update(1f, Needed, Pace.Stand, Pace.Trot, 0f);
        runUp.Update(9f, Needed, Pace.Trot, Pace.Trot, 5f);

        Assert.Equal(RunUp.Step.None, runUp.Update(8f, Needed, Pace.Stand, Pace.Trot, 6f));
    }

    [Fact]
    public void AHorseThatSlowsDownOnItsWaySpeedsUpAgain()
    {
        var runUp = new RunUp();
        runUp.Update(1f, Needed, Pace.Stand, Pace.Trot, 0f);
        runUp.Update(4f, Needed, Pace.Trot, Pace.Trot, 4f);

        Assert.Equal(RunUp.Step.SpeedUp, runUp.Update(3f, Needed, Pace.Walk, Pace.Trot, 5f));
    }

    /// <summary>
    /// A timid horse stops, slows down and refuses at random. The rider does what the hints say, and
    /// speeds up when a standing horse gets no hint about its run-up, as the usual hints ask.
    /// </summary>
    [Fact]
    public void EveryTimidHorseReachesTheJump()
    {
        float[] speeds = [-1f, 0f, 1f, 2.5f, 4.25f, 6.5f];
        for (var seed = 0; seed < 3000; seed++)
        {
            var random = new System.Random(seed);
            var target = (Pace)random.Next(3, 6);
            var needed = 2f + 8f * (float)random.NextDouble();
            var wallBehind = random.Next(3) == 0 ? 2f : 100f;
            var runUp = new RunUp();
            var room = 10f * (float)random.NextDouble();
            var pace = Pace.Stand;
            var refusals = random.Next(4);
            var turnsBack = 0;
            var last = RunUp.Step.None;
            var time = 0f;
            for (; time < 300f; time += 0.1f)
            {
                var step = runUp.Update(room, needed, pace, target, time);
                if (last == RunUp.Step.SpeedUp && step == RunUp.Step.BackUp && pace > Pace.Stand)
                    turnsBack++;
                last = step;
                if (step == RunUp.Step.BackUp)
                    pace = Pace.BackUp;
                else if (step == RunUp.Step.SpeedUp || pace <= Pace.Stand)
                    pace = pace < target ? pace + 1 : pace;

                // The horse's own will, for the first two minutes.
                if (time < 120f && pace > Pace.Stand && random.Next(40) == 0)
                    pace = random.Next(2) == 0 ? Pace.Stand : pace - 1;
                room = System.Math.Min(wallBehind, room - speeds[(int)pace] * 0.1f);
                if (room > 0f)
                    continue;
                if (refusals-- <= 0)
                    break;
                room = 0.5f;
                pace = Pace.Stand;
                runUp.Reset();
            }
            Assert.True(time < 300f, $"horse {seed} never got to the jump");
            Assert.Equal(0, turnsBack);
        }
    }

    [Fact]
    public void AHorseWithRoomNeedsNoRunUp() => Assert.Equal(RunUp.Step.None, new RunUp().Update(20f, Needed, Pace.Stand, Pace.Trot, 0f));

    [Fact]
    public void AHorseInMotionIsLeftAlone() => Assert.Equal(RunUp.Step.None, new RunUp().Update(1f, Needed, Pace.Canter, Pace.Trot, 0f));

    [Fact]
    public void AfterASecondRefusalTheRunUpStartsAnew()
    {
        var runUp = new RunUp();
        runUp.Update(1f, Needed, Pace.Stand, Pace.Trot, 0f);
        runUp.Update(5f, Needed, Pace.Trot, Pace.Trot, 5f);
        runUp.Reset();

        Assert.Equal(RunUp.Step.BackUp, runUp.Update(1f, Needed, Pace.Stand, Pace.Trot, 9f));
    }
}
