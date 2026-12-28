using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RidingPrompts;

/// <summary>How much help the mod shows during a ride.</summary>
public enum HelpLevel
{
    Full,
    JumpsOnly,
    Off,
}

[HarmonyPatch]
[BepInPlugin("glockyco.hoofprintbay.ridingprompts", "Riding Prompts", "0.1.0")]
public sealed class Plugin : BasePlugin
{
    internal static ConfigEntry<bool> Jumps = null!;
    internal static ConfigEntry<bool> Pace = null!;
    internal static ConfigEntry<bool> PaceWarnings = null!;
    internal static ConfigEntry<bool> ScaryThings = null!;
    internal static ConfigEntry<bool> Paths = null!;
    internal static ConfigEntry<bool> Praise = null!;
    internal static ConfigEntry<bool> Lessons = null!;
    internal static ConfigEntry<bool> Forecast = null!;
    internal static ConfigEntry<bool> ComingUp = null!;
    internal static ConfigEntry<bool> RideLog = null!;
    internal static ConfigEntry<HelpLevel> Help = null!;
    internal static ConfigEntry<Key> HelpKey = null!;

    public override void Load()
    {
        const string section = "Prompts";
        Jumps = Config.Bind(section, "Jumps", true, "Show when to press the jump key.");
        Pace = Config.Bind(section, "Pace", true, "Show when an obstacle or a gait gate needs another pace.");
        PaceWarnings = Config.Bind(section, "PaceWarnings", true, "Show the key that stops the horse from changing pace by itself.");
        ScaryThings = Config.Bind(section, "ScaryThings", true, "Show when to praise, stop or back up near something scary.");
        Paths = Config.Bind(section, "Paths", true, "Show the key that switches to the other path at a fork.");
        Praise = Config.Bind(section, "Praise", true, "Show when praise after a pace change can raise confidence.");
        Lessons = Config.Bind(section, "Lessons", true, "Highlight the button that corrects the student in riding lessons.");
        Forecast = Config.Bind("Display", "Forecast", true, "Show the chance to finish in the horse and course lists, before the start and during the ride.");

        ComingUp = Config.Bind("Display", "ComingUp", true, "Show all jumps on the track bar, and the next five seconds on a strip below it.");
        Help = Config.Bind("Display", "Help", HelpLevel.Full, "How much help to show: Full, JumpsOnly or Off.");
        HelpKey = Config.Bind("Display", "HelpKey", Key.F8, "The key that switches between the help levels during a ride.");
        RideLog = Config.Bind("Debug", "RideLog", false, "Save the hints, key presses and mistakes of each ride to BepInEx/RidingPrompts.");

        ClassInjector.RegisterTypeInIl2Cpp<RidePrompts>();
        ClassInjector.RegisterTypeInIl2Cpp<LessonPrompts>();
        Harmony.CreateAndPatchAll(typeof(Plugin).Assembly);
    }

    [HarmonyPatch(typeof(Sidescroller), nameof(Sidescroller.Start))]
    [HarmonyPostfix]
    private static void OnRideStarted(Sidescroller __instance) =>
        __instance.gameObject.AddComponent<RidePrompts>();

    [HarmonyPatch(typeof(Fork), nameof(Fork.Activate))]
    [HarmonyPostfix]
    private static void OnForkChanged(Fork __instance) => RidePrompts.ReachedFork = __instance;

    [HarmonyPatch(typeof(Sidescroller), nameof(Sidescroller.DelayedSpeedUp))]
    [HarmonyPatch(typeof(Sidescroller), nameof(Sidescroller.DelayedSlowDown))]
    [HarmonyPostfix]
    private static void OnPaceChangeRequested(Sidescroller __instance) =>
        RidePrompts.PaceChangeDue = Time.time + RideRules.ChangeDelay(__instance.horse.Data.trust) + 0.05f;

    [HarmonyPatch(typeof(Sidescroller), nameof(Sidescroller.FinishCourse))]
    [HarmonyPrefix]
    private static void OnRideEnded(bool crossedFinishLine, string failureReason) =>
        RidePrompts.Ending = !string.IsNullOrEmpty(failureReason) ? failureReason : crossedFinishLine ? "finished" : "failed";

    [HarmonyPatch(typeof(RidingLesson), nameof(RidingLesson.Start))]
    [HarmonyPostfix]
    private static void OnLessonStarted(RidingLesson __instance) =>
        __instance.gameObject.AddComponent<LessonPrompts>();
}
