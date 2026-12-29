using System;

namespace RidingPrompts;

/// <summary>The paces of a horse, with the values of the game's Gait.</summary>
internal enum Pace
{
    BackUp = 0,
    Stand = 1,
    Walk = 2,
    Trot = 3,
    Canter = 4,
    Gallop = 5,
}

/// <summary>
/// The game's rules for a ride, read from the Sidescroller class. Everything that plans, predicts or
/// explains a ride takes them from here.
/// </summary>
internal static class RideRules
{
    public const int Paces = 6;

    /// <summary>The strength at which the possible height and length of a jump rise.</summary>
    public const float FairStrength = 10f;
    public const float FullStrength = 50f;

    /// <summary>Below this trust a horse refuses at random and stops by itself.</summary>
    public const int ConfidentTrust = 33;
    public const float RefusalChance = 0.3f;

    /// <summary>The horse changes its pace by itself only this long after a jump, a fall or a refusal.</summary>
    public const float OwnChangePause = 0.5f;

    /// <summary>A mistake costs 4 penalties in a competition, and each second over the limit costs a quarter.</summary>
    public const float SecondsPerMistake = 16f;

    /// <summary>Outside competitions a ride fails with this many mistakes.</summary>
    public const int FailingKnocks = 4;
    public const int FailingRefusals = 3;
    public const int FailingFalls = 2;
    public const int FailingGates = 3;

    /// <summary>The game moves a jumping horse at least this fast.</summary>
    private const float SlowestFlight = 5f;

    private static readonly float[] Speeds = { -1f, 0f, 1f, 2.5f, 4.25f, 6.5f };

    public static float Speed(Pace pace) => Speeds[(int)pace];

    /// <summary>Strength gained or lost per second, also during a jump.</summary>
    public static float Rate(Pace pace, float endurance)
    {
        var (untrained, trained) = pace switch
        {
            Pace.BackUp or Pace.Walk => (1f, 2.5f),
            Pace.Stand => (1f, 3f),
            Pace.Trot => (0f, 1.5f),
            Pace.Canter => (-0.8f, 0.5f),
            _ => (-2f, -0.8f),
        };
        return untrained + (trained - untrained) * Math.Clamp(endurance / 100f, 0f, 1f);
    }

    /// <summary>The seconds from the last key press until the pace changes.</summary>
    public static float ChangeDelay(float trust) => (100f - trust) / 200f;

    /// <summary>
    /// How many key presses a change of pace takes. The game rolls it anew with every change of trust:
    /// one for a trusting horse, one or two in the middle, two or three for a timid one.
    /// </summary>
    public static (int Least, int Most) Presses(float trust) =>
        trust > 80f ? (1, 1)
        : trust > ConfidentTrust ? (1, 2)
        : (2, 3);

    /// <summary>The highest and longest jump at a pace with the strength at hand.</summary>
    public static (int Height, int Airtime) Reach(Pace pace, float strength, int extraCost)
    {
        var level = strength >= FullStrength ? 2 : strength >= FairStrength ? 1 : 0;
        var (height, airtime) = pace switch
        {
            Pace.Walk => (60, 4),
            Pace.Trot => (60 + 30 * level, 4),
            Pace.Canter => (90 + 30 * level, 4 + 2 * level),
            Pace.Gallop => level == 0 ? (60, 4) : (90, 8),
            _ => (0, 0),
        };
        return (extraCost >= 2 ? height - 30 : height, airtime);
    }

    /// <summary>The strength a jump costs.</summary>
    public static int CostOfJump(int height, int airtime, int extra) => Math.Max(1, (height / 30 + airtime / 2) / 2 + extra);

    public static float FlightSpeed(Pace pace) => Math.Max(SlowestFlight, Speed(pace));

    /// <summary>Until the horse obeys again, measured from recorded jumps.</summary>
    public static float FlightSeconds(int airtime) =>
        airtime switch
        {
            <= 4 => 0.77f,
            5 => 0.87f,
            6 or 7 => 0.93f,
            _ => 1.1f,
        };

    /// <summary>
    /// Until the hind legs are past the fence, which is when the jump animation ends. A horse that
    /// slows down before falls over it.
    /// </summary>
    public static float ClearSeconds(int airtime) => FlightSeconds(airtime) + 0.2f;

    /// <summary>A horse that falls over a fence gets up this long after the take-off and at least this far behind it.</summary>
    public const float FallSeconds = 2.5f;
    public const float FallsBehind = 1.5f;

    /// <summary>
    /// Until a key may be pressed after a take-off. The horse ignores keys in the air, and the change
    /// must not take effect before the hind legs are clear, even if the rider is a little early.
    /// </summary>
    public static float ReadySeconds(int airtime, float trust)
    {
        const float early = 0.1f;
        return Math.Max(FlightSeconds(airtime), ClearSeconds(airtime) + early - ChangeDelay(trust));
    }
}
