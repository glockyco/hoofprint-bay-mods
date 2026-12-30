using System.Collections.Generic;

namespace GroomingHints;

/// <summary>Counts the spots that a grooming tool still has to clean.</summary>
internal static class Spots
{
    /// <param name="dirty">The game's list for one kind of dirt, true where a spot is dirty.</param>
    /// <param name="places">
    /// How many places on the horse the tool can touch. The game's lists can be longer than that for a foal, and
    /// a spot without a place could never be cleaned.
    /// </param>
    /// <returns>The numbers of the dirty spots.</returns>
    public static List<int> Left(IReadOnlyList<bool> dirty, int places)
    {
        var left = new List<int>();
        for (var spot = 0; spot < dirty.Count && spot < places; spot++)
        {
            if (dirty[spot])
                left.Add(spot);
        }

        return left;
    }
}
