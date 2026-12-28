using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RidingPrompts;

/// <summary>
/// The outlook for many horses or courses at once. The rides are simulated side by side and kept, so
/// sorting a list or opening it again costs nothing.
/// </summary>
internal static class ListForecast
{
    /// <summary>Everything the outlook depends on, as plain numbers that another thread may use.</summary>
    public readonly record struct Request(string Course, Rider Rider, float InjuryChance);

    private const int MostKept = 500;

    private static readonly Dictionary<Request, Outlook> Known = new();

    public static Request Ask(int courseIndex, HorseData horse) =>
        new(
            CourseLayout.OfListed(courseIndex, horse).Describe().Write(),
            new Rider(horse.GetStrength(true), horse.GetEndurance(true), horse.trust),
            RidePlan.InjuryChanceAtStart(horse)
        );

    public static bool Knows(in Request request) => Known.ContainsKey(request);

    public static Outlook Of(in Request request) => Known[request];

    public static void Answer(IEnumerable<Request> requests)
    {
        if (Known.Count > MostKept)
            Known.Clear();
        var open = requests.Distinct().Where(request => !Known.ContainsKey(request)).ToArray();
        var outlooks = new Outlook[open.Length];
        Parallel.For(
            0,
            open.Length,
            i => outlooks[i] = Preparation.For(Course.Read(open[i].Course.Split('\n')), open[i].Rider, open[i].InjuryChance, isRough: true).Outlook
        );
        for (var i = 0; i < open.Length; i++)
            Known[open[i]] = outlooks[i];
    }
}
