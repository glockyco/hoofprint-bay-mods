using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GroomingHints;

/// <summary>Adds the mod's settings to the end of the game's settings page, made from copies of the game's own controls.</summary>
[HarmonyPatch(typeof(UiSettings))]
internal static class SettingsPage
{
    /// <summary>The texts on the page, which follow the language that the player picks there.</summary>
    private static readonly List<(TMP_Text Label, Func<string> Text)> Labels = new();

    private static readonly List<(Toggle Toggle, ConfigEntry<bool> Setting)> Switches = new();

    [HarmonyPatch(nameof(UiSettings.Start))]
    [HarmonyPostfix]
    private static void Add(UiSettings __instance)
    {
        // The page for a single savegame has no such controls to copy.
        var controls = __instance.toggleAutoJump?.transform.parent;
        var title = controls?.Find("TextSettingTitleOther");
        var button = controls?.Find("ButtonReset");
        if (title == null || button == null)
            return;

        Labels.Clear();
        Switches.Clear();
        Name(Copy(title.gameObject), () => "Grooming Hints");
        AddChoice(button.gameObject, Plugin.Tools, Texts.Tools);
        AddSwitch(__instance.toggleAutoJump!, Plugin.Spots, () => Texts.Spots);
        AddSwitch(__instance.toggleAutoJump!, Plugin.Eye, () => Texts.Eye);
        AddSwitch(__instance.toggleAutoJump!, Plugin.GroomButton, () => Texts.GroomButton);
        AddSwitch(__instance.toggleAutoJump!, Plugin.Overview, () => Texts.Overview);
        AddSwitch(__instance.toggleAutoJump!, Plugin.Yard, () => Texts.Yard);
        WriteLabels();
    }

    /// <summary>The eye button changes a setting too, so the page looks at them again whenever it opens.</summary>
    [HarmonyPatch(nameof(UiSettings.OnEnable))]
    [HarmonyPostfix]
    private static void ReadSwitches()
    {
        foreach (var (toggle, setting) in Switches)
        {
            if (toggle != null)
                toggle.SetIsOnWithoutNotify(setting.Value);
        }
    }

    [HarmonyPatch(nameof(UiSettings.ChangeLanguage))]
    [HarmonyPostfix]
    private static void WriteLabels()
    {
        foreach (var (label, text) in Labels)
        {
            if (label != null)
                label.text = text();
        }
    }

    /// <summary>Adds a button that goes on to the next choice with every click.</summary>
    private static void AddChoice<T>(GameObject template, ConfigEntry<T> setting, Func<T, string> text)
        where T : struct, Enum
    {
        var button = Copy(template).GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener((UnityAction)(() =>
        {
            var choices = Enum.GetValues<T>();
            setting.Value = choices[(Array.IndexOf(choices, setting.Value) + 1) % choices.Length];
            WriteLabels();
        }));
        Name(button.gameObject, () => text(setting.Value));
    }

    private static void AddSwitch(Toggle template, ConfigEntry<bool> setting, Func<string> text)
    {
        var toggle = Copy(template.gameObject).GetComponent<Toggle>();
        // The copy still calls the game's own setting.
        toggle.onValueChanged = new Toggle.ToggleEvent();
        toggle.SetIsOnWithoutNotify(setting.Value);
        toggle.onValueChanged.AddListener((UnityAction<bool>)(value => setting.Value = value));
        Switches.Add((toggle, setting));
        Name(toggle.gameObject, text);
    }

    private static GameObject Copy(GameObject template)
    {
        var copy = UnityEngine.Object.Instantiate(template, template.transform.parent);
        copy.name = "GroomingHints " + template.name;
        copy.SetActive(true);
        return copy;
    }

    private static void Name(GameObject control, Func<string> text)
    {
        // It would put the text of the template back.
        foreach (var updater in control.GetComponentsInChildren<LanguageUpdater>(true))
            UnityEngine.Object.DestroyImmediate(updater);
        Labels.Add((control.GetComponentInChildren<TMP_Text>(true), text));
    }
}
