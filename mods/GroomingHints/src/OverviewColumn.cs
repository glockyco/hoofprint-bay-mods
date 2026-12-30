using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GroomingHints;

/// <summary>Adds a column for grooming to the horse overview, beside the one for health.</summary>
[HarmonyPatch(typeof(UiHorseOverview))]
internal static class OverviewColumn
{
    private const string Name = "GroomingHints Column";
    private const float Width = 55f;

    /// <summary>Where the health column ends in the header, measured from its left edge.</summary>
    private const float HeaderSplit = 664f;

    private static bool _mostFirst;

    [HarmonyPatch(nameof(UiHorseOverview.OnEnable))]
    [HarmonyPrefix]
    private static void BeforeOpened(UiHorseOverview __instance)
    {
        if (!Plugin.Overview.Value || __instance.horseEntryTemplate.Find(Name) != null)
            return;
        var header = __instance.transform.Find("HeaderPanel").GetComponent<RectTransform>();
        var body = __instance.transform.Find("BodyPanel").GetComponent<RectTransform>();
        MakeRoom(header, HeaderSplit);
        // The list inside it always fills it.
        Widen(body, body.rect.width + Width);
        AddHeader(header, __instance);

        // All rows are copies of this one. It has no size of its own yet when the overview opens for the first
        // time, so only places relative to its anchors are reliable.
        var row = __instance.horseEntryTemplate;
        var health = row.Find("IconHealth").GetComponent<RectTransform>();
        var sign = UnityEngine.Object.Instantiate(health.gameObject, row).GetComponent<RectTransform>();
        sign.name = Name;
        foreach (var column in Children(row).Select(column => column.GetComponent<RectTransform>()))
        {
            if (column.anchoredPosition.x > health.anchoredPosition.x)
                column.anchoredPosition += new Vector2(Width, 0f);
        }

        sign.anchoredPosition = health.anchoredPosition + new Vector2(Width, 0f);
    }

    [HarmonyPatch(nameof(UiHorseOverview.UpdateData))]
    [HarmonyPostfix]
    private static void AfterRowsWritten(UiHorseOverview __instance)
    {
        // The rows from before are still there until the end of the frame.
        var horses = __instance.dataToShow;
        var firstRow = __instance.content.childCount - horses.Count;
        for (var i = 0; i < horses.Count; i++)
        {
            var sign = __instance.content.GetChild(firstRow + i).Find(Name)?.GetComponent<Image>();
            if (sign == null)
                continue;
            // The other tabs show horses that are boarded elsewhere or gone.
            sign.enabled = __instance.tabIndex == 0;
            sign.sprite = GamePictures.Sign(HorseGrooming.SpotsLeft(horses[i]) == 0);
        }
    }

    private static void MakeRoom(RectTransform panel, float split)
    {
        var columns = Children(panel).Select(column => (Column: column, FromLeft: column.localPosition.x - panel.rect.xMin)).ToList();
        Widen(panel, panel.rect.width + Width);
        foreach (var (column, fromLeft) in columns)
        {
            var place = column.localPosition;
            place.x = panel.rect.xMin + fromLeft + (fromLeft >= split ? Width : 0f);
            column.localPosition = place;
        }
    }

    private static void Widen(RectTransform panel, float width) =>
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);

    private static void AddHeader(RectTransform header, UiHorseOverview overview)
    {
        var health = header.Find("Health");
        var tab = UnityEngine.Object.Instantiate(health.gameObject, header);
        tab.name = Name;
        tab.transform.localPosition = health.localPosition + new Vector3(Width, 0f, 0f);
        foreach (var updater in tab.GetComponentsInChildren<LanguageUpdater>(true))
            UnityEngine.Object.DestroyImmediate(updater);
        tab.GetComponent<Tooltip>().tooltipText = Texts.Grooming;
        tab.transform.Find("IconHealth").GetComponent<Image>().sprite = GamePictures.Find(GamePictures.Brush);
        var button = tab.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener((UnityAction)(() => Sort(overview)));
    }

    private static void Sort(UiHorseOverview overview)
    {
        _mostFirst = !_mostFirst;
        var horses = new HorseData[overview.dataToShow.Count];
        for (var i = 0; i < horses.Length; i++)
            horses[i] = overview.dataToShow[i];
        var sorted = new Il2CppSystem.Collections.Generic.List<HorseData>();
        foreach (var horse in horses.OrderBy(horse => HorseGrooming.SpotsLeft(horse) * (_mostFirst ? -1 : 1)))
            sorted.Add(horse);
        overview.dataToShow = sorted;
        overview.UpdateData();
    }

    private static Transform[] Children(Transform parent) =>
        Enumerable.Range(0, parent.childCount).Select(parent.GetChild).ToArray();
}
