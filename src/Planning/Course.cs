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
/// <param name="Suited">The paces it is made for, as bits. None means that any will do.</param>
/// <param name="TakeOff">From the fence to where the horse has to be at the take-off, negative.</param>
/// <param name="GallopTakeOff">The same at a gallop.</param>
/// <param name="Refusal">From the fence to where a horse that has not jumped refuses.</param>
internal readonly record struct Jump(
    float Place,
    int Height,
    int Airtime,
    int Extra,
    int Suited,
    float TakeOff,
    float GallopTakeOff,
    float Refusal
)
{
    public float TakeOffAt(Pace pace) => Place + (pace >= Pace.Gallop ? GallopTakeOff : TakeOff);

    public bool Suits(Pace pace) => Suited == 0 || (Suited & (1 << (int)pace)) != 0;

    /// <summary>The least strength that clears the fence at a pace, or infinity.</summary>
    public float StrengthNeeded(Pace pace)
    {
        if (!Suits(pace))
            return float.PositiveInfinity;
        return Clears(pace, 0f) ? 0f
            : Clears(pace, RideRules.FairStrength) ? RideRules.FairStrength
            : Clears(pace, RideRules.FullStrength) ? RideRules.FullStrength
            : float.PositiveInfinity;
    }

    /// <summary>The strength the jump costs. A horse that cannot jump high enough pays only for the jump it makes.</summary>
    public int Cost(Pace pace, float strength)
    {
        var (height, airtime) = RideRules.Reach(pace, strength, Extra);
        return RideRules.CostOfJump(Math.Min(height, Height), Math.Min(airtime, Airtime), Extra);
    }

    private bool Clears(Pace pace, float strength)
    {
        var (height, airtime) = RideRules.Reach(pace, strength, Extra);
        return Height <= height && Airtime <= airtime;
    }
}

/// <summary>A gate the horse has to pass at one pace.</summary>
internal readonly record struct Gate(float Place, Pace Pace);

/// <summary>A stretch where something scary limits the pace. A horse that is faster stops at once.</summary>
/// <param name="Seconds">Time to calm the horse there.</param>
internal readonly record struct ScaryStretch(float From, float To, Pace Fastest, float Seconds);

/// <summary>Everything about a course that matters for the ride, in metres the horse really covers.</summary>
/// <param name="TimeLimit">In seconds, or 0 without a limit.</param>
/// <param name="Fastest">The fastest pace the ride allows. A horse on a lunge does not gallop.</param>
/// <param name="HoldsGatePace">
/// In a Caprilli test the pace of a gate counts all the way to the next one. Elsewhere only the passage counts.
/// </param>
internal sealed record Course(
    float Length,
    PaceGoal Goal,
    float TimeLimit,
    IReadOnlyList<Jump> Jumps,
    IReadOnlyList<Gate> Gates,
    IReadOnlyList<ScaryStretch> ScaryStretches,
    Pace Fastest = Pace.Gallop,
    bool HoldsGatePace = false
)
{
    /// <summary>The number of the first jump that is not behind a place.</summary>
    public int NextJump(float place)
    {
        var next = 0;
        while (next < Jumps.Count && Jumps[next].Place < place)
            next++;
        return next;
    }

    /// <summary>One line for each thing, so that a course from the game can be ridden again in a test.</summary>
    public string Write()
    {
        var text = new StringBuilder();
        text.Append(FormattableString.Invariant($"course\t{Length:F1}\t{Goal}\t{TimeLimit:F0}\t{Fastest}\t{HoldsGatePace}\n"));
        foreach (var jump in Jumps)
            text.Append(FormattableString.Invariant($"jump\t{jump.Place:F2}\t{jump.Height}\t{jump.Airtime}\t{jump.Extra}\t{jump.Suited}\t{jump.TakeOff:F2}\t{jump.GallopTakeOff:F2}\t{jump.Refusal:F2}\n"));
        foreach (var gate in Gates)
            text.Append(FormattableString.Invariant($"gate\t{gate.Place:F1}\t{gate.Pace}\n"));
        foreach (var stretch in ScaryStretches)
            text.Append(FormattableString.Invariant($"scary\t{stretch.From:F1}\t{stretch.To:F1}\t{stretch.Fastest}\t{stretch.Seconds:F1}\n"));
        return text.ToString();
    }

    public static Course Read(IEnumerable<string> lines)
    {
        var jumps = new List<Jump>();
        var gates = new List<Gate>();
        var stretches = new List<ScaryStretch>();
        var head = Array.Empty<string>();
        foreach (var line in lines)
        {
            var part = line.Split('\t');
            if (part[0] == "course")
                head = part;
            else if (part[0] == "jump")
                jumps.Add(new Jump(Number(part[1]), (int)Number(part[2]), (int)Number(part[3]), (int)Number(part[4]), (int)Number(part[5]), Number(part[6]), Number(part[7]), Number(part[8])));
            else if (part[0] == "gate")
                gates.Add(new Gate(Number(part[1]), Enum.Parse<Pace>(part[2])));
            else if (part[0] == "scary")
                stretches.Add(new ScaryStretch(Number(part[1]), Number(part[2]), Enum.Parse<Pace>(part[3]), Number(part[4])));
        }
        return new Course(Number(head[1]), Enum.Parse<PaceGoal>(head[2]), Number(head[3]), jumps, gates, stretches, Enum.Parse<Pace>(head[4]), bool.Parse(head[5]));
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}

/// <summary>The horse at the start of a ride.</summary>
internal readonly record struct Rider(float MaxStrength, float Endurance, float Trust);

/// <summary>Where the horse is and what it does.</summary>
internal readonly record struct RideState(float Place, Pace Pace, float Strength);
