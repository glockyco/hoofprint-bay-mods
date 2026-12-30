using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine.InputSystem;

namespace GroomingHints;

/// <summary>What a tool shows about the spots it still has to clean.</summary>
public enum ToolHint
{
    Numbers,
    CheckMarks,
    Off,
}

/// <summary>When the spots for the tool in the hand light up on the horse.</summary>
public enum SpotHint
{
    OnRequest,
    Always,
    Off,
}

[HarmonyPatch]
[BepInPlugin("glockyco.hoofprintbay.groominghints", "Grooming Hints", BuildInfo.Version)]
public sealed class Plugin : BasePlugin
{
    internal static ConfigEntry<ToolHint> Tools = null!;
    internal static ConfigEntry<SpotHint> Spots = null!;
    internal static ConfigEntry<Key> SpotsKey = null!;
    internal static ConfigEntry<bool> GroomButton = null!;
    internal static ConfigEntry<bool> Overview = null!;
    internal static ConfigEntry<bool> Yard = null!;

    public override void Load()
    {
        Tools = Config.Bind("Display", "Tools", ToolHint.Numbers, "What each tool shows: Numbers (spots left, then a check mark), CheckMarks (only when it is done) or Off.");
        Spots = Config.Bind("Display", "Spots", SpotHint.OnRequest, "When the spots for the tool in your hand light up on the horse: OnRequest (with the key or the eye button), Always or Off.");
        SpotsKey = Config.Bind("Display", "SpotsKey", Key.H, "The key that lights up the spots while you hold it.");
        GroomButton = Config.Bind("Display", "GroomButton", true, "Show on the Groom button whether the horse still needs grooming.");
        Overview = Config.Bind("Display", "Overview", true, "Add a column for grooming to the horse overview.");
        Yard = Config.Bind("Display", "Yard", true, "Show a small brush above the horses in the yard that still need grooming.");

        ClassInjector.RegisterTypeInIl2Cpp<GroomingBox>();
        ClassInjector.RegisterTypeInIl2Cpp<YardSign>();
        Harmony.CreateAndPatchAll(typeof(Plugin).Assembly);
    }

    [HarmonyPatch(typeof(UiStable), nameof(UiStable.Awake))]
    [HarmonyPostfix]
    private static void OnStableOpened(UiStable __instance) => __instance.gameObject.AddComponent<GroomingBox>();

    [HarmonyPatch(typeof(YardHorse), nameof(YardHorse.Start))]
    [HarmonyPostfix]
    private static void OnYardHorseAdded(YardHorse __instance) => __instance.gameObject.AddComponent<YardSign>();
}
