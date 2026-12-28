using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RidingPrompts;

internal enum PaceGoal
{
    /// <summary>Finish as fast as the strength allows, as competitions reward.</summary>
    Fastest,

    /// <summary>Stay within the time limit, because training only passes or fails.</summary>
    WithinLimit,

    /// <summary>No time limit: the player chooses the pace.</summary>
    Free,
}

/// <summary>A fence on the way.</summary>
/// <param name="Place">Metres from the start to the fence.</param>
/// <param name="Height">The height and the airtime of the jump that clears it.</param>
/// <param name="Extra">Additional strength it costs.</param>
/// <param name="Fence">What the game's files say about this kind of fence.</param>
internal readonly record struct Jump(float Place, int Height, int Airtime, int Extra, Fence Fence)
{
    /// <summary>Where on the track a horse that has not jumped refuses.</summary>
    public float RefusedAt => Place + Fence.Refusal;

    /// <summary>The nearest place behind the fence that a horse can back up to.</summary>
    public float BackLimit => Place + Fence.RoomBehind;

    /// <summary>Where a horse that has fallen over the fence gets up.</summary>
    public float AfterFall => Place + Math.Max(RideRules.FallsBehind, Fence.RoomBehind);

    public float TakeOffAt(Pace pace) => Place + (pace >= Pace.Gallop ? Fence.GallopTakeOff : Fence.TakeOff);

    /// <summary>Whether a horse at this pace refuses the fence in any case. Only small ones go from a walk.</summary>
    public bool IsRefusedAt(Pace pace) => pace <= Pace.Walk && (Height > 60 || Airtime > 4);

    /// <summary>What becomes of the jump that a horse makes at a pace with the strength at hand.</summary>
    public Flight Try(Pace pace, float strength)
    {
        var (height, airtime) = Size(pace, strength);
        return Fence.Try(pace, height, airtime, isFull: height == Height && airtime == Airtime);
    }

    /// <summary>The least strength with which a careful rider clears the fence at a pace, or infinity.</summary>
    public float StrengthNeeded(Pace pace)
    {
        if (IsRefusedAt(pace))
            return float.PositiveInfinity;
        return Try(pace, 0f).IsClean ? 0f
            : Try(pace, RideRules.FairStrength).IsClean ? RideRules.FairStrength
            : Try(pace, RideRules.FullStrength).IsClean ? RideRules.FullStrength
            : float.PositiveInfinity;
    }

    /// <summary>The strength the jump costs. A horse that cannot jump high enough pays only for the jump it makes.</summary>
    public int Cost(Pace pace, float strength)
    {
        var (height, airtime) = Size(pace, strength);
        return RideRules.CostOfJump(height, airtime, Extra);
    }

    /// <summary>The horse jumps as high and as long as the fence asks for, or as it can.</summary>
    private (int Height, int Airtime) Size(Pace pace, float strength)
    {
        var (height, airtime) = RideRules.Reach(pace, strength, Extra);
        return (Math.Min(height, Height), Math.Min(airtime, Airtime));
    }
}

/// <summary>A gate the horse has to pass at one pace.</summary>
internal readonly record struct Gate(float Place, Pace Pace);

/// <summary>Everything about a course that matters for the ride, in metres the horse really covers.</summary>
/// <param name="TimeLimit">In seconds, or 0 without a limit.</param>
/// <param name="Fastest">The fastest pace the ride allows. A horse that is led does not gallop.</param>
/// <param name="HoldsGatePace">
/// In a Caprilli test the pace of a gate counts all the way to the next one. Elsewhere only the passage counts.
/// </param>
internal sealed record Course(
    float Length,
    PaceGoal Goal,
    float TimeLimit,
    IReadOnlyList<Jump> Jumps,
    IReadOnlyList<Gate> Gates,
    IReadOnlyList<Scare> Scares,
    Pace Fastest = Pace.Gallop,
    bool HoldsGatePace = false
)
{
    /// <summary>Something behind the horse has stopped it here when it backed up, or 0.</summary>
    public float StopsAt { get; init; }

    /// <summary>The number of the first jump that is not behind a place.</summary>
    public int NextJump(float place)
    {
        var next = 0;
        while (next < Jumps.Count && Jumps[next].Place < place)
            next++;
        return next;
    }

    /// <summary>The course for a horse that has got this far. What it has passed no longer frightens it.</summary>
    public Course WithoutScaresBefore(float place)
    {
        if (Scares.Count == 0 || Scares[0].Place > place)
            return this;
        var ahead = new List<Scare>();
        foreach (var scare in Scares)
        {
            if (scare.Place > place)
                ahead.Add(scare);
        }
        return this with { Scares = ahead };
    }

    /// <summary>What scary things do to the pace on the way from one place to another. Null means that the horse balks.</summary>
    public Pace? PaceAfterScares(float from, float to, Pace pace, float trust)
    {
        foreach (var scare in Scares)
        {
            var noticed = scare.NoticedFrom(trust);
            if (from < noticed && noticed <= to)
            {
                if (scare.Meet(pace, trust) is not { } met)
                    return null;
                pace = met;
            }
            if (from < scare.Place && scare.Place <= to)
                pace = scare.Leave(pace, trust, Fastest);
        }
        return pace;
    }

    /// <summary>One line for each thing, so that a course from the game can be ridden again in a test.</summary>
    public string Write()
    {
        var text = new StringBuilder();
        text.Append(FormattableString.Invariant($"course\t{Length:F1}\t{Goal}\t{TimeLimit:F0}\t{Fastest}\t{HoldsGatePace}\n"));
        foreach (var jump in Jumps)
            text.Append(FormattableString.Invariant($"jump\t{jump.Place:F2}\t{jump.Height}\t{jump.Airtime}\t{jump.Extra}\t{jump.Fence.Name}\n"));
        foreach (var gate in Gates)
            text.Append(FormattableString.Invariant($"gate\t{gate.Place:F1}\t{gate.Pace}\n"));
        foreach (var scare in Scares)
            text.Append(FormattableString.Invariant($"scare\t{scare.Place:F1}\t{scare.Scariness}\t{scare.Offset:F1}\n"));
        return text.ToString();
    }

    public static Course Read(IEnumerable<string> lines)
    {
        var jumps = new List<Jump>();
        var gates = new List<Gate>();
        var scares = new List<Scare>();
        var head = Array.Empty<string>();
        foreach (var line in lines)
        {
            var part = line.Split('\t');
            if (part[0] == "course")
                head = part;
            else if (part[0] == "jump")
                jumps.Add(new Jump(Number(part[1]), (int)Number(part[2]), (int)Number(part[3]), (int)Number(part[4]), Fence.Of(part[5])));
            else if (part[0] == "gate")
                gates.Add(new Gate(Number(part[1]), Enum.Parse<Pace>(part[2])));
            else if (part[0] == "scare")
                scares.Add(new Scare(Number(part[1]), (int)Number(part[2]), Number(part[3])));
        }
        return new Course(Number(head[1]), Enum.Parse<PaceGoal>(head[2]), Number(head[3]), jumps, gates, scares, Enum.Parse<Pace>(head[4]), bool.Parse(head[5]));
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}

/// <summary>How a horse changes its pace by itself.</summary>
internal enum Temper
{
    /// <summary>Faster or slower, by chance.</summary>
    Even,

    /// <summary>Always faster.</summary>
    Energetic,

    /// <summary>Always slower.</summary>
    Calm,

    /// <summary>After too little exercise it breaks into a gallop every few seconds, and no key holds it.</summary>
    Explosive,
}

/// <summary>The horse at the start of a ride.</summary>
internal readonly record struct Rider(float MaxStrength, float Endurance, float Trust, Temper Temper = Temper.Even);

/// <summary>Where the horse is and what it does.</summary>
internal readonly record struct RideState(float Place, Pace Pace, float Strength);
