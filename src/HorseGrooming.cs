using System.Collections.Generic;
using System.Linq;

namespace GroomingHints;

/// <summary>How much grooming a horse still needs, for the places outside the box with the tools.</summary>
internal static class HorseGrooming
{
    /// <summary>Below this age, the game gives a horse the hoof of a foal.</summary>
    private const int GrownUp = 4;

    public static int SpotsLeft(HorseData horse) =>
        Dirty(horse.bodyDirts, horse.bodyDirts.Length)
        + Dirty(horse.bodyRoughFurs, horse.bodyRoughFurs.Length)
        + Dirty(horse.maneAndTailDirts, horse.maneAndTailDirts.Length)
        // A foal's small hoof has fewer spots, but its list is as long as a grown horse's.
        + Dirty(horse.hoofDirts, horse.age < GrownUp ? ValueLibrary.numHoofDirtsFoal : ValueLibrary.numHoofDirts);

    /// <summary>A mare and her foal stand together, so one sign speaks for both.</summary>
    public static int SpotsLeftWithFoal(HorseData horse)
    {
        var foal = horse.GetFoal();
        return SpotsLeft(horse) + (foal == null ? 0 : SpotsLeft(foal));
    }

    private static int Dirty(IEnumerable<bool> spots, int places) => Spots.Left(spots.ToArray(), places).Count;
}
