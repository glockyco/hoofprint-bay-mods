using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace HoofprintBay;

/// <summary>Adds a mod's settings to the end of the game's settings page, made from copies of the game's own controls.</summary>
[HarmonyPatch(typeof(UiSettings))]
internal static class SettingsPage
{
    /// <summary>The texts on the page, which follow the language that the player picks there.</summary>
    private static readonly List<(TMP_Text Label, Func<string> Text)> Labels = new();

    private static readonly List<(Toggle Toggle, ConfigEntry<bool> Setting)> Switches = new();

    private static string _title = "";
    private static Action _addControls = () => { };
    private static UiSettings? _page;

    /// <summary>Sets the mod's title on the page, and what adds its controls below the title.</summary>
    public static void Fill(string title, Action addControls) => (_title, _addControls) = (title, addControls);

    /// <summary>Adds a button that goes on to the next choice with every click.</summary>
    public static void AddChoice<T>(ConfigEntry<T> setting, Func<T, string> text)
        where T : struct, Enum
    {
        var button = Copy(Controls!.Find("ButtonReset").gameObject).GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener((UnityAction)(() =>
        {
            var choices = Enum.GetValues<T>();
            setting.Value = choices[(Array.IndexOf(choices, setting.Value) + 1) % choices.Length];
            ReadLabels();
        }));
        Name(button.gameObject, () => text(setting.Value));
    }

    public static void AddSwitch(ConfigEntry<bool> setting, Func<string> text)
    {
        var toggle = Copy(_page!.toggleAutoJump.gameObject).GetComponent<Toggle>();
        // The copy still calls the game's own setting.
        toggle.onValueChanged = new Toggle.ToggleEvent();
        toggle.SetIsOnWithoutNotify(setting.Value);
        toggle.onValueChanged.AddListener((UnityAction<bool>)(value => setting.Value = value));
        Switches.Add((toggle, setting));
        Name(toggle.gameObject, text);
    }

    private static Transform? Controls => _page?.toggleAutoJump?.transform.parent;

    [HarmonyPatch(nameof(UiSettings.Start))]
    [HarmonyPostfix]
    private static void Add(UiSettings __instance)
    {
        _page = __instance;
        var title = Controls?.Find("TextSettingTitleOther");
        // The page for a single savegame has no such controls to copy.
        if (title == null || Controls!.Find("ButtonReset") == null)
            return;

        Labels.Clear();
        Switches.Clear();
        Name(Copy(title.gameObject), () => _title);
        _addControls();
        ReadLabels();
    }

    /// <summary>A mod's keys and buttons change its settings too, so the page looks at them again whenever it opens.</summary>
    [HarmonyPatch(nameof(UiSettings.OnEnable))]
    [HarmonyPostfix]
    private static void ReadSettings()
    {
        foreach (var (toggle, setting) in Switches)
        {
            if (toggle != null)
                toggle.SetIsOnWithoutNotify(setting.Value);
        }

        ReadLabels();
    }

    [HarmonyPatch(nameof(UiSettings.ChangeLanguage))]
    [HarmonyPostfix]
    private static void ReadLabels()
    {
        foreach (var (label, text) in Labels)
        {
            if (label != null)
                label.text = text();
        }
    }

    private static GameObject Copy(GameObject template)
    {
        var copy = UnityEngine.Object.Instantiate(template, template.transform.parent);
        copy.name = $"{_title} {template.name}";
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
