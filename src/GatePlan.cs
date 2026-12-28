using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// Predicts a Caprilli test. Its gates set the pace, so the time and the strength follow from the
/// distances between them.
/// </summary>
internal sealed class GatePlan
{
    private readonly List<(Pace Pace, float Metres)> _stretches = new();
    private readonly float[] _speeds;

    /// <param name="gates">The gates of one round with their distance from its start.</param>
    /// <param name="speeds">The speed of each pace, indexed like Pace.</param>
    public GatePlan(List<(float Distance, Pace Pace)> gates, float roundLength, int rounds, float[] speeds)
    {
        _speeds = speeds;
        gates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        for (var round = 0; round < rounds; round++)
        {
            // Until the first gate the pace of the last one still counts, and before any gate the walk.
            _stretches.Add((round == 0 ? Pace.Walk : gates[^1].Pace, gates[0].Distance));
            for (var i = 0; i < gates.Count; i++)
            {
                var end = i + 1 < gates.Count ? gates[i + 1].Distance : roundLength;
                _stretches.Add((gates[i].Pace, end - gates[i].Distance));
            }
        }
    }

    /// <summary>The seconds and the lowest strength from a point of the ride to the finish.</summary>
    public (float Seconds, float LowestStrength) From(float distance, float strength, float maxStrength, float endurance, int jumps)
    {
        var left = 0f;
        foreach (var (_, metres) in _stretches)
            left += metres;
        left -= distance;
        var costPerMetre = left > 0f ? jumps * PaceModel.JumpCost / left : 0f;

        var seconds = 0f;
        var lowest = strength;
        foreach (var (pace, metres) in _stretches)
        {
            var ahead = metres - distance;
            distance = Math.Max(0f, distance - metres);
            if (ahead <= 0f)
                continue;
            var time = ahead / _speeds[(int)pace];
            seconds += time;
            strength = Math.Min(maxStrength, strength + PaceModel.Rate(pace, endurance) * time - costPerMetre * ahead);
            lowest = Math.Min(lowest, strength);
        }
        return (seconds, lowest);
    }
}
