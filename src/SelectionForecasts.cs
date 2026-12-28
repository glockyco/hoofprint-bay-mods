using HarmonyLib;
using TMPro;

namespace RidingPrompts;

/// <summary>
/// Adds the chance to finish to the game's own lists, where the player picks a horse for a course
/// or a course for a horse.
/// </summary>
[HarmonyPatch]
internal static class SelectionForecasts
{
    /// <summary>The course whose horse list the game is opening right now.</summary>
    private static int? _courseBeingSelected;

    /// <summary>The course the open horse list is for. The game uses the same list for sales and more.</summary>
    private static int? _course;

    [HarmonyPatch(typeof(BuildingRidingArena), nameof(BuildingRidingArena.SelectTraining))]
    [HarmonyPatch(typeof(BuildingTrails), nameof(BuildingTrails.SelectTrail))]
    [HarmonyPatch(typeof(UiCompetitions), nameof(UiCompetitions.SelectCompetition))]
    [HarmonyPrefix]
    private static void BeforeCourseSelected(int courseIndex) => _courseBeingSelected = courseIndex;

    [HarmonyPatch(typeof(BuildingRidingArena), nameof(BuildingRidingArena.SelectTraining))]
    [HarmonyPatch(typeof(BuildingTrails), nameof(BuildingTrails.SelectTrail))]
    [HarmonyPatch(typeof(UiCompetitions), nameof(UiCompetitions.SelectCompetition))]
    [HarmonyPostfix]
    private static void AfterCourseSelected() => _courseBeingSelected = null;

    [HarmonyPatch(typeof(UiHorseSelection), nameof(UiHorseSelection.Open))]
    [HarmonyPrefix]
    private static void BeforeHorseListOpened() =>
        _course = Plugin.Forecast.Value ? _courseBeingSelected : null;

    /// <summary>Runs when the list opens and again whenever the player sorts or filters it.</summary>
    [HarmonyPatch(typeof(UiHorseSelection), nameof(UiHorseSelection.UpdateData))]
    [HarmonyPostfix]
    private static void AfterHorseListFilled(UiHorseSelection __instance)
    {
        if (_course is not { } course)
            return;
        var entry = 0;
        foreach (var horse in __instance.horseDatas)
        {
            // The list has entries only for the genders the player has not filtered out.
            if (!__instance.showGender[(int)horse.gender])
                continue;
            var text = __instance.horseListEntries[entry++].GetComponentInChildren<TMP_Text>();
            if (string.IsNullOrEmpty(__instance.GetReasonForUnavailability?.Invoke(horse)))
                text.text += "\n" + Line(course, horse);
        }
    }

    [HarmonyPatch(typeof(Stable), nameof(Stable.GetCourseDescription))]
    [HarmonyPostfix]
    private static void AfterCourseDescribed(Stable __instance, int courseIndex, ref string __result)
    {
        if (Plugin.Forecast.Value && string.IsNullOrEmpty(__instance.GetCourseUnavailability(courseIndex)))
            __result += "\n" + Line(courseIndex, __instance.horseData);
    }

    private static string Line(int courseIndex, HorseData horse) =>
        OutlookText.Line(new RidePlan(CourseLayout.OfListed(courseIndex, horse), horse).Outlook);
}
