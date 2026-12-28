using System;

namespace RidingPrompts;

/// <summary>
/// Something scary beside the track, by the rules of the game's ScaryThing. A horse notices it at 5 m,
/// worries at 3 m and panics at its panic distance. All three grow with the scariness and shrink with
/// the horse's trust. Behind it the horse speeds up by itself.
/// </summary>
/// <param name="Place">Metres from the start.</param>
/// <param name="Offset">Metres that the game adds to the distances. Praise makes it smaller.</param>
internal readonly record struct Scare(float Place, int Scariness, float Offset)
{
    private const float NoticeDistance = 5f;
    private const float WorryDistance = 3f;

    /// <summary>A horse this stressed bolts when it is worried, and the ride is over.</summary>
    public const int BoltingStress = 5;

    /// <summary>How long a horse that came too fast balks and ignores all keys.</summary>
    public const float BalkSeconds = 2.2f;

    /// <summary>What one praise takes off the distances, and the time until the next one counts.</summary>
    public const float LeastRelief = 0.2f;
    public const float MostRelief = 0.7f;
    public const float SecondsPerPraise = 1.1f;

    /// <summary>A horse that is frightened stops by itself this long after it has noticed the thing.</summary>
    public const float SoonestHalt = 0.5f;
    public const float LatestHalt = 1.5f;

    /// <summary>The distance at which the horse panics. Below zero it can walk past.</summary>
    public float PanicDistance(float trust) => (Scariness - trust) * 0.1f + Offset;

    public float NoticedFrom(float trust) => Place - Math.Max(0f, NoticeDistance + PanicDistance(trust));

    public float WorriesFrom(float trust) => Place - Math.Max(0f, WorryDistance + PanicDistance(trust));

    public float PanicsFrom(float trust) => Place - Math.Max(0f, PanicDistance(trust));

    /// <summary>Whether the horse stops in front of it and has to be asked to walk on.</summary>
    public bool Halts(float trust) => trust <= Scariness;

    /// <summary>The fastest pace at which the horse goes past.</summary>
    public Pace Fastest(float trust) =>
        (trust - Scariness) switch
        {
            <= 10f => Pace.Walk,
            <= 20f => Pace.Trot,
            <= 30f => Pace.Canter,
            _ => Pace.Gallop,
        };

    /// <summary>The pace after noticing it, or null for a horse that comes too fast and balks.</summary>
    public Pace? Meet(Pace pace, float trust)
    {
        if (pace < Pace.Walk)
            return pace;
        if (Halts(trust))
            return Pace.Walk;
        var fastest = Fastest(trust);
        var tooFast = pace - fastest;
        var forgiven =
            trust >= 100f ? RideRules.Paces
            : trust >= 80f ? 2
            : trust >= RideRules.ConfidentTrust ? 1
            : 0;
        return tooFast <= 0 ? pace
            : tooFast <= forgiven ? fastest
            : null;
    }

    /// <summary>The pace behind it. The less a horse trusts its rider, the more it hurries away.</summary>
    public Pace Leave(Pace pace, float trust, Pace fastest)
    {
        var steps =
            trust >= 99f ? 0
            : (trust - Scariness) switch
            {
                < -40f => 4,
                < -20f => 3,
                < 0f => 2,
                < 20f => 1,
                _ => 0,
            };
        return pace < Pace.Walk ? pace : (Pace)Math.Min((int)pace + steps, (int)fastest);
    }

    /// <summary>The seconds of standing in front of it, until the horse goes on by praise and a key.</summary>
    public float HaltSeconds(float trust) =>
        Halts(trust) ? 1f + Math.Max(0f, PanicDistance(trust)) / ((LeastRelief + MostRelief) / 2f) * SecondsPerPraise : 0f;

    /// <summary>How much longer it takes past it than on an empty track.</summary>
    public float Delay(float trust)
    {
        var walk = Fastest(trust) == Pace.Walk ? Place - NoticedFrom(trust) : 0f;
        return HaltSeconds(trust) + walk * (1f / RideRules.Speed(Pace.Walk) - 1f / RideRules.Speed(Pace.Canter));
    }
}
