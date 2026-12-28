using System;

namespace RidingPrompts;

/// <summary>
/// The game's rules for scary things. A horse notices one at 5 m, worries at 3 m and panics at its
/// panic distance, which grows with the scariness and shrinks with the horse's confidence. A worried
/// horse can still walk past. A panicking one cannot, so praise has to shrink the distance first.
/// </summary>
internal static class Fright
{
    private const float NoticeDistance = 5f;
    private const float WalkingSpeed = 1f;

    /// <summary>The game shrinks the distance by 0.2 to 0.7 m for each praise.</summary>
    private const float ShrinkPerPraise = 0.45f;
    private const float SecondsPerPraise = 1.5f;

    /// <summary>The distance from the thing at which the horse panics. Below zero it can pass.</summary>
    public static float PanicDistance(ScaryThing thing, int trust) => (thing.scariness - trust) * 0.1f + thing.thresholdOffset;

    /// <summary>The fastest pace at which the game lets a horse past. A braver horse may go faster.</summary>
    public static Pace FastestPace(ScaryThing thing, int trust) =>
        (trust - thing.scariness) switch
        {
            <= 0 => Pace.Walk,
            <= 10 => Pace.Trot,
            <= 20 => Pace.Canter,
            _ => Pace.Gallop,
        };

    /// <summary>The metres before the thing on which it matters to the horse.</summary>
    public static float Reach(ScaryThing thing, int trust) => NoticeDistance + Math.Max(0f, PanicDistance(thing, trust));

    /// <summary>How long it takes to get the horse past the thing, compared with an empty track.</summary>
    public static float Delay(ScaryThing thing, int trust)
    {
        var panic = PanicDistance(thing, trust);
        var slow = Math.Max(0f, NoticeDistance + panic);
        return slow / WalkingSpeed + Math.Max(0f, panic) / ShrinkPerPraise * SecondsPerPraise;
    }
}
