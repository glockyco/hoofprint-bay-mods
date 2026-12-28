using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RidingPrompts.Tests;

/// <summary>The hint against a change of pace that the horse announces two seconds before it makes it.</summary>
public sealed class OwnChangeTests
{
    private static readonly Course Course = Courses.All.First(course => course.Name == "competition.crosscountryH").Course;
    private static readonly Rider Rider = new(60f, 50f, 60f);
    private static readonly Planner Planner = Preparation.For(Course, Rider, 0f).Planner;

    /// <summary>In recorded rides the hint came and went during the two seconds, and the horse then galloped into the fence.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheAnswerStaysTheSameUntilTheChangeIsDue(bool isFaster)
    {
        var (answers, changed, asked) = (0, 0, 0);
        for (var place = 5f; place < Course.Length - 20f; place += 1f)
        {
            var seen = new HashSet<HintKind>();
            for (var seconds = OwnChange.WarningSeconds; seconds > 0.55f; seconds -= 0.1f)
            {
                var now = place + RideRules.Speed(Pace.Canter) * (OwnChange.WarningSeconds - seconds);
                var next = Course.NextJump(place);
                if (next < Course.Jumps.Count && now >= Course.Jumps[next].TakeOffAt(Pace.Canter))
                    break;
                seen.Add(new OwnChange(isFaster, seconds).Answer(Course, Rider, Planner, new RideState(now, Pace.Canter, 45f), 0f));
            }
            answers++;
            changed += seen.Count > 1 ? 1 : 0;
            asked += seen.Any(kind => kind != HintKind.None) ? 1 : 0;
        }
        Assert.True(changed <= answers / 20, $"{changed} of {answers} answers changed");
        Assert.InRange(asked, 10, answers - 10);
    }

    /// <summary>The game counts the key as stress before it looks at what the key is for.</summary>
    [Fact]
    public void NearSomethingScaryNoKeyForMoreSpeedIsAskedFor()
    {
        Assert.NotEmpty(Course.Scares);
        foreach (var scare in Course.Scares)
        {
            for (var place = scare.NoticedFrom(Rider.Trust) + 0.1f; place < scare.Place; place += 0.5f)
                Assert.NotEqual(HintKind.KeepWithFaster, new OwnChange(IsFaster: false, Seconds: 1.5f).Answer(Course, Rider, Planner, new RideState(place, Pace.Walk, 45f), 0f));
        }
    }

    [Fact]
    public void NoKeyStopsAChangeThatIsDue() =>
        Assert.All(
            Enumerable.Range(5, 500),
            place => Assert.Equal(HintKind.None, new OwnChange(IsFaster: true, Seconds: 0f).Answer(Course, Rider, Planner, new RideState(place, Pace.Canter, 45f), 0f))
        );
}
