using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>A jump ahead of the horse, with the pace it needs, or null when the current one will do.</summary>
internal readonly record struct JumpAhead(float Distance, Pace? Pace);

/// <summary>One entry of the strip: a pace to change to, or a number of jumps in a row.</summary>
internal readonly record struct Step(Pace? Pace, int Jumps);

/// <summary>Turns the jumps ahead into the next few things the rider has to do.</summary>
internal static class ComingUp
{
    /// <summary>Jumps closer together than this follow each other without time to read a new hint.</summary>
    private const float CombinationGap = 9f;
    private const int MostSteps = 3;

    /// <param name="jumps">The jumps ahead, nearest first.</param>
    public static List<Step> Steps(IReadOnlyList<JumpAhead> jumps, Pace current)
    {
        var steps = new List<Step>();
        var pace = current;
        for (var i = 0; i < jumps.Count && steps.Count < MostSteps; i++)
        {
            if (jumps[i].Pace is { } needed && needed != pace)
            {
                steps.Add(new Step(needed, 0));
                pace = needed;
                if (steps.Count == MostSteps)
                    break;
            }
            var inARow = 1;
            while (i + 1 < jumps.Count && jumps[i + 1].Distance - jumps[i].Distance < CombinationGap && Fits(jumps[i + 1], pace))
            {
                inARow++;
                i++;
            }
            steps.Add(new Step(null, inARow));
        }
        return steps;
    }

    private static bool Fits(JumpAhead jump, Pace pace) => jump.Pace is not { } needed || needed == pace;
}
