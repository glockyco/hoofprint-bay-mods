using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

public sealed class PaceScheduleTests
{
    private static readonly PaceSchedule Schedule = new([-1f, 0f, 1f, 2.5f, 4.25f, 6.5f]);

    private static PaceNeed Jump(float distance, params Pace[] suited) => new(distance, suited, PaceReason.ForJump, 5f);

    private static List<PaceChange> Changes(Pace current, Pace? cruise, float cruiseFrom, params PaceNeed[] needs) =>
        Schedule.Changes(current, cruise, cruiseFrom, 0.5f, 0f, 0f, needs);

    private static Pace[] Paces(List<PaceChange> changes) => changes.Select(change => change.Pace).ToArray();

    [Fact]
    public void AJumpThatNeedsAnotherPaceGetsItsKeyInTime()
    {
        var change = Assert.Single(Changes(Pace.Gallop, null, 0f, Jump(30f, Pace.Canter)));

        Assert.Equal(Pace.Canter, change.Pace);
        Assert.Equal(30f - Schedule.Lead(Pace.Gallop, Pace.Canter, 0.5f), change.Distance, 3);
    }

    [Fact]
    public void AJumpThatSuitsThePaceNeedsNoKey() => Assert.Empty(Changes(Pace.Canter, null, 0f, Jump(10f, Pace.Trot, Pace.Canter)));

    [Fact]
    public void AfterTheJumpTheHorseReturnsToThePlansPace()
    {
        var changes = Changes(Pace.Gallop, Pace.Gallop, 0f, Jump(25f, Pace.Canter), Jump(90f, Pace.Gallop));

        Assert.Equal([Pace.Canter, Pace.Gallop], Paces(changes));
        Assert.Equal(30f, changes[1].Distance);
    }

    [Fact]
    public void AShortStretchBetweenTwoJumpsIsNotWorthTwoKeys() =>
        Assert.Equal([Pace.Canter], Paces(Changes(Pace.Gallop, Pace.Gallop, 0f, Jump(25f, Pace.Canter), Jump(45f, Pace.Canter)).Take(1).ToList()));

    [Fact]
    public void ThePaceStaysTheSameBetweenCloseJumps()
    {
        var changes = Changes(Pace.Gallop, Pace.Gallop, 0f, Jump(25f, Pace.Canter), Jump(45f, Pace.Canter));

        // Canter for both jumps, and the gallop only after the second one.
        Assert.Equal([Pace.Canter, Pace.Gallop], Paces(changes));
        Assert.Equal(50f, changes[1].Distance);
    }

    [Fact]
    public void ThePlansChangeWaitsForItsNotice()
    {
        var change = Assert.Single(Changes(Pace.Gallop, Pace.Trot, 19.5f));

        Assert.Equal((19.5f, Pace.Trot, PaceReason.SaveStrength), (change.Distance, change.Pace, change.Reason));
    }

    [Fact]
    public void TheHorseSlowsDownOnlyOnceItsHindLegsAreClear()
    {
        var changes = Schedule.Changes(Pace.Gallop, Pace.Canter, 0f, 0.5f, 0f, 3f, []);

        Assert.Equal(3f, Assert.Single(changes).Distance);
    }

    [Fact]
    public void AChangeTooCloseToTheTakeOffIsLeftOut() => Assert.Empty(Changes(Pace.Gallop, null, 0f, Jump(2f, Pace.Canter)));

    [Fact]
    public void AfterARestNothingFurtherIsPlanned()
    {
        var rest = new PaceNeed(40f, [Pace.Stand], PaceReason.RestBeforeJump, 0f);

        Assert.Equal([Pace.Stand], Paces(Changes(Pace.Canter, Pace.Gallop, 100f, rest, Jump(60f, Pace.Gallop))));
    }

    [Fact]
    public void ChangesComeInRidingOrderForAnyCourse()
    {
        var random = new Random(1);
        for (var ride = 0; ride < 5000; ride++)
        {
            var needs = new List<PaceNeed>();
            var place = 0f;
            for (var i = 0; i < 6; i++)
            {
                place += 1f + 30f * (float)random.NextDouble();
                needs.Add(Jump(place, Enumerable.Range(2, 4).Select(pace => (Pace)pace).Where(_ => random.Next(2) == 0).ToArray()));
            }
            var cruise = random.Next(4) == 0 ? null : (Pace?)random.Next(2, 6);
            var current = (Pace)random.Next(2, 6);
            var changes = Changes(current, cruise, 20f * (float)random.NextDouble(), needs.ToArray());

            var last = (Distance: 0f, Pace: current);
            foreach (var change in changes)
            {
                Assert.True(change.Distance >= last.Distance);
                Assert.NotEqual(last.Pace, change.Pace);
                last = (change.Distance, change.Pace);
            }
        }
    }

    [Fact]
    public void ANewPaceIsAnnouncedOnceAndAnOldOneIsNot()
    {
        var notice = new PaceNotice();
        Assert.Equal(0f, notice.SecondsUntil(Pace.Gallop, Pace.Gallop, 10f, urgent: false));
        Assert.Equal(PaceModel.NoticeSeconds, notice.SecondsUntil(Pace.Canter, Pace.Gallop, 20f, urgent: false));
        Assert.Equal(PaceModel.NoticeSeconds - 1f, notice.SecondsUntil(Pace.Canter, Pace.Gallop, 21f, urgent: false));
        Assert.Equal(0f, notice.SecondsUntil(Pace.Canter, Pace.Gallop, 21f, urgent: true));
        // A jump may need another pace for a moment. The plan's own pace is not news after that.
        Assert.Equal(0f, notice.SecondsUntil(Pace.Canter, Pace.Trot, 30f, urgent: false));
    }

    [Fact]
    public void StopsFartherAwayWhenTheJumpNeedsAGallop()
    {
        PaceNeed Rest(Pace runUp) => new(60f, [Pace.Stand], PaceReason.RestBeforeJump, 0f, runUp);

        var forCanter = Changes(Pace.Canter, Pace.Canter, 0f, Rest(Pace.Canter))[^1];
        var forGallop = Changes(Pace.Canter, Pace.Canter, 0f, Rest(Pace.Gallop))[^1];

        Assert.True(forGallop.Distance < forCanter.Distance - 5f, $"{forGallop} {forCanter}");
    }

    [Fact]
    public void ARestedHorseTrotsUntilTheRunUpToAGallopJump()
    {
        var changes = Changes(Pace.Walk, Pace.Trot, 0f, Jump(50f, Pace.Gallop));

        Assert.Equal([Pace.Trot, Pace.Gallop], Paces(changes)[..2]);
        Assert.True(changes[1].Distance > 25f, $"{changes[1]}");
    }
}
