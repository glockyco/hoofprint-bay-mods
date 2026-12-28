using System;
using System.Collections.Generic;
using System.Linq;

namespace RidingPrompts;

/// <summary>
/// Decides whether the horse stands still before a jump until it has the strength for it. A knocked
/// fence costs as much as 16 seconds over the time limit of a competition.
/// </summary>
internal sealed class RestRule
{
    /// <summary>A jump ahead of the horse.</summary>
    /// <param name="Place">Metres to the take-off.</param>
    /// <param name="Needed">The strength to clear the jump.</param>
    /// <param name="Cost">The strength it takes.</param>
    /// <param name="Suited">The paces that suit it, best first.</param>
    public readonly record struct Jump(float Place, float Needed, float Cost, IReadOnlyList<Pace> Suited);

    /// <summary>What a row of jumps without room for a rest in between asks of the horse at the first take-off.</summary>
    /// <param name="ToLast">The strength to get over all of them, knocked or not.</param>
    /// <param name="ToClear">The strength to clear all of them.</param>
    public readonly record struct Row(float ToLast, float ToClear);

    /// <summary>The horse refuses a jump that costs more strength than it has left.</summary>
    private const float SpareForJump = 2f;

    /// <summary>
    /// The strength for all jumps the horse has to take in one go. Jumps beyond what it can ever have
    /// are left out, because no rest helps there.
    /// </summary>
    /// <param name="jumps">The jumps ahead, nearest first.</param>
    /// <param name="roomToRest">The distance after a jump at a pace that is enough to stop and to run up again.</param>
    /// <param name="speeds">The speed of each pace, indexed like Pace.</param>
    public static Row StrengthForRow(IReadOnlyList<Jump> jumps, float endurance, float maxStrength, Func<Pace, float> roomToRest, float[] speeds)
    {
        var row = new Row(0f, 0f);
        var spent = 0f;
        var pace = jumps.Count > 0 ? jumps[0].Suited[0] : Pace.Trot;
        for (var i = 0; i < jumps.Count; i++)
        {
            var jump = jumps[i];
            if (i > 0)
            {
                var gap = jump.Place - jumps[i - 1].Place;
                if (gap > roomToRest(pace))
                    break;
                // The rider keeps the pace as long as it suits the next jump.
                if (!jump.Suited.Contains(pace))
                    pace = jump.Suited[0];
                spent += Math.Max(0f, -PaceModel.Rate(pace, endurance)) * gap / speeds[(int)pace];
            }
            var toLast = spent + jump.Cost + SpareForJump;
            var toClear = Math.Max(toLast, spent + jump.Needed);
            if (toLast <= maxStrength)
                row = row with { ToLast = Math.Max(row.ToLast, toLast) };
            if (toClear <= maxStrength)
                row = row with { ToClear = Math.Max(row.ToClear, toClear) };
            spent += jump.Cost;
        }
        return row with { ToClear = Math.Max(row.ToClear, row.ToLast) };
    }

    /// <summary>The longest worthwhile rest in seconds, unless the horse would run out of strength.</summary>
    private const float LongestRest = 10f;

    /// <summary>The time from the start of the run-up to the take-off.</summary>
    private const float RunUpSeconds = 2.5f;

    /// <summary>Strength to spare at the take-off.</summary>
    private const float Margin = 1f;

    private object? _restedFor;

    public bool IsResting { get; private set; }

    /// <param name="jump">Identifies the jump, because the horse rests at most once for each.</param>
    /// <param name="row">What the jump and those in a row with it ask of the horse.</param>
    /// <param name="approach">The pace of the run-up, which may use up strength.</param>
    /// <param name="hasTimeFor">Whether the ride can spare a number of seconds.</param>
    public bool Update(object jump, float strength, float maxStrength, float endurance, Row row, Pace approach, Func<float, bool> hasTimeFor)
    {
        if (Equals(_restedFor, jump))
            return IsResting = false;

        var runUp = RunUpSeconds * Math.Max(0f, -PaceModel.Rate(approach, endurance)) + Margin;
        var least = Math.Min(row.ToLast + runUp, maxStrength);
        var enough = Math.Min(row.ToClear + runUp, maxStrength);
        if (IsResting)
        {
            // Close to the most it can have, the horse gains too little to wait any longer.
            if (strength < enough - 0.1f)
                return true;
            _restedFor = jump;
            return IsResting = false;
        }

        var seconds = (enough - strength) / PaceModel.Rate(Pace.Stand, endurance);
        return IsResting = strength < least - 0.1f || (strength < enough - 0.1f && seconds is > 0.5f and < LongestRest && hasTimeFor(seconds));
    }
}
