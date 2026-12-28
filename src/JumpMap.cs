using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// Where the jumps of the whole ride are, in metres from the start. The game lays out the sections
/// of a course in the same order in every round, so all jumps are known before the start. Only at a
/// fork does the player decide, and there the jumps that really stand on the track count.
/// </summary>
internal sealed class JumpMap
{
    /// <summary>The same jump from two sources differs by less than this.</summary>
    private const float SameJump = 1f;

    private readonly List<float> _planned = new();
    private readonly bool _hasForks;

    /// <param name="places">The jumps of one round, in metres from its start.</param>
    public JumpMap(IEnumerable<float> places, float roundLength, int rounds, bool hasForks)
    {
        _hasForks = hasForks;
        foreach (var place in places)
        {
            for (var round = 0; round < rounds; round++)
                AddOnce(_planned, place + round * roundLength);
        }
    }

    /// <summary>The jumps still ahead, nearest first.</summary>
    /// <param name="standing">The jumps that stand on the player's path now.</param>
    /// <param name="laidOutTo">How far the game has already built the track.</param>
    public List<float> Ahead(float travelled, IEnumerable<float> standing, float laidOutTo)
    {
        var ahead = new List<float>();
        foreach (var place in standing)
        {
            if (place > travelled)
                AddOnce(ahead, place);
        }
        foreach (var place in _planned)
        {
            if (place > (_hasForks ? Math.Max(travelled, laidOutTo) : travelled))
                AddOnce(ahead, place);
        }
        ahead.Sort();
        return ahead;
    }

    private static void AddOnce(List<float> places, float place)
    {
        if (!places.Exists(known => Math.Abs(known - place) < SameJump))
            places.Add(place);
    }
}
