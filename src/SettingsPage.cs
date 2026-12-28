using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>Adds the mod's settings to the end of the game's settings page, made from copies of the game's own controls.</summary>
[HarmonyPatch(typeof(UiSettings))]
internal static class SettingsPage
{
    /// <summary>The texts on the page, which follow the language that the player picks there.</summary>
    private static readonly List<(TMP_Text Label, Func<string> Text)> Labels = new();

    [HarmonyPatch(nameof(UiSettings.Start))]
    [HarmonyPostfix]
    private static void Add(UiSettings __instance)
    {
        // The page for a single savegame has no such controls to copy.
        var toggle = __instance.toggleAutoJump;
        var title = toggle?.transform.parent.Find("TextSettingTitleOther");
        var button = toggle?.transform.parent.Find("ButtonReset");
        if (title == null || button == null)
            return;

        Labels.Clear();
        Name(Copy(title.gameObject), () => "Riding Prompts");
        var help = Copy(button.gameObject).GetComponent<Button>();
        help.onClick = new Button.ButtonClickedEvent();
        help.onClick.AddListener((UnityAction)NextHelpLevel);
        Name(help.gameObject, () => Texts.HelpChanged(Plugin.Help.Value));
        AddSwitch(toggle!, Plugin.Jumps, () => Texts.SettingJumps);
        AddSwitch(toggle!, Plugin.Pace, () => Texts.SettingPace);
        AddSwitch(toggle!, Plugin.PaceWarnings, () => Texts.SettingPaceWarnings);
        AddSwitch(toggle!, Plugin.ScaryThings, () => Texts.SettingScaryThings);
        AddSwitch(toggle!, Plugin.Paths, () => Texts.SettingPaths);
        AddSwitch(toggle!, Plugin.Praise, () => Texts.SettingPraise);
        AddSwitch(toggle!, Plugin.ComingUp, () => Texts.SettingComingUp);
        AddSwitch(toggle!, Plugin.Forecast, () => Texts.SettingForecast);
        AddSwitch(toggle!, Plugin.Lessons, () => Texts.SettingLessons);
        AddSwitch(toggle!, Plugin.RideLog, () => Texts.SettingRideLog);
        WriteLabels();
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

    private static void NextHelpLevel()
    {
        Plugin.ChangeHelp();
        WriteLabels();
    }

    private static void AddSwitch(Toggle template, ConfigEntry<bool> setting, Func<string> text)
    {
        var toggle = Copy(template.gameObject).GetComponent<Toggle>();
        // The copy still calls the game's own setting.
        toggle.onValueChanged = new Toggle.ToggleEvent();
        toggle.SetIsOnWithoutNotify(setting.Value);
        toggle.onValueChanged.AddListener((UnityAction<bool>)(value => setting.Value = value));
        Name(toggle.gameObject, text);
    }

    private static GameObject Copy(GameObject template)
    {
        var copy = UnityEngine.Object.Instantiate(template, template.transform.parent);
        copy.name = "RidingPrompts " + template.name;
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
