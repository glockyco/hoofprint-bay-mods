using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using HoofprintBay;
using Il2CppInterop.Runtime.Injection;

namespace GroomingHints;

/// <summary>What a tool shows about the spots it still has to clean.</summary>
public enum ToolHint
{
    Numbers,
    CheckMarks,
    Off,
}

[HarmonyPatch]
[BepInPlugin("glockyco.hoofprintbay.groominghints", "Grooming Hints", BuildInfo.Version)]
public sealed class Plugin : BasePlugin
{
    internal static ConfigEntry<ToolHint> Tools = null!;
    internal static ConfigEntry<bool> Spots = null!;
    internal static ConfigEntry<bool> Eye = null!;
    internal static ConfigEntry<bool> GroomButton = null!;
    internal static ConfigEntry<bool> Overview = null!;
    internal static ConfigEntry<bool> Yard = null!;

    public override void Load()
    {
        Tools = Config.Bind("Display", "Tools", ToolHint.Numbers, "What each tool shows: Numbers (spots left, then a check mark), CheckMarks (only when it is done) or Off.");
        Spots = Config.Bind("Display", "LightUpSpots", false, "Light up the spots for the tool in your hand on the horse. The eye button below the tools switches this too.");
        Eye = Config.Bind("Display", "EyeButton", true, "Show the eye button below the tools.");
        GroomButton = Config.Bind("Display", "GroomButton", true, "Show on the Groom button whether the horse still needs grooming.");
        Overview = Config.Bind("Display", "Overview", true, "Add a column for grooming to the horse overview.");
        Yard = Config.Bind("Display", "Yard", true, "Show a small brush above the horses in the yard that still need grooming.");

        SettingsPage.Fill("Grooming Hints", AddControls);
        ClassInjector.RegisterTypeInIl2Cpp<GroomingBox>();
        ClassInjector.RegisterTypeInIl2Cpp<YardSign>();
        Harmony.CreateAndPatchAll(typeof(Plugin).Assembly);
    }

    private static void AddControls()
    {
        SettingsPage.AddChoice(Tools, Texts.Tools);
        SettingsPage.AddSwitch(Spots, () => Texts.Spots);
        SettingsPage.AddSwitch(Eye, () => Texts.Eye);
        SettingsPage.AddSwitch(GroomButton, () => Texts.GroomButton);
        SettingsPage.AddSwitch(Overview, () => Texts.Overview);
        SettingsPage.AddSwitch(Yard, () => Texts.Yard);
    }

    [HarmonyPatch(typeof(UiStable), nameof(UiStable.Awake))]
    [HarmonyPostfix]
    private static void OnStableOpened(UiStable __instance) => __instance.gameObject.AddComponent<GroomingBox>();

    [HarmonyPatch(typeof(YardHorse), nameof(YardHorse.Start))]
    [HarmonyPostfix]
    private static void OnYardHorseAdded(YardHorse __instance) => __instance.gameObject.AddComponent<YardSign>();
}
