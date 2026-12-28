using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>
/// Shows the jumps still ahead as marks on the game's track bar. A short copy of the bar below it
/// shows the next seconds, where each jump reaches the horse at the moment to press the key.
/// </summary>
internal sealed class TrackAhead
{
    /// <summary>The time the strip covers.</summary>
    public const float Seconds = 5f;

    private const float StripWidth = 560f;
    private const float HorseAt = 28f;
    private const float LabelScale = 0.42f;
    private static readonly Color JumpColor = new(0.85f, 0.4f, 0.1f);

    private readonly RectTransform _bar;
    private readonly RectTransform _strip;
    private readonly RectTransform _markTemplate;
    private readonly GameObject _labelTemplate;
    private readonly List<RectTransform> _barMarks = new();
    private readonly List<RectTransform> _stripMarks = new();
    private readonly List<Label> _labels = new();

    private sealed record Label(RectTransform Box, TextMeshProUGUI Text)
    {
        public string Shown { get; set; } = "";
    }

    public TrackAhead(Sidescroller ride, GameObject hintTemplate)
    {
        _bar = ride.courseProgressBar.GetComponent<RectTransform>();
        _markTemplate = ride.courseProgressBarRoundMarkerTemplate;
        _labelTemplate = hintTemplate.transform.Find("HintDescriptionBG").gameObject;

        var strip = Object.Instantiate(ride.courseProgressBar.gameObject, _bar.parent);
        strip.name = "RidingPrompts TrackAhead";
        var slider = strip.GetComponent<Slider>();
        slider.value = 0f;
        Object.Destroy(slider);
        _strip = strip.GetComponent<RectTransform>();
        for (var i = _strip.childCount - 1; i >= 0; i--)
        {
            var child = _strip.GetChild(i);
            if (child.name is "Background" or "Handle")
                continue;
            child.gameObject.SetActive(false);
            Object.Destroy(child.gameObject);
        }
        _strip.anchorMin = _strip.anchorMax = new Vector2(0f, 0f);
        _strip.pivot = new Vector2(0f, 1f);
        _strip.sizeDelta = new Vector2(StripWidth, 26f);
        _strip.anchoredPosition = new Vector2(40f, -36f);
        _strip.Find("Handle").GetComponent<RectTransform>().anchoredPosition = new Vector2(HorseAt, 0f);
    }

    /// <param name="places">The jumps still ahead, in metres from the start.</param>
    public void ShowJumps(IReadOnlyList<float> places, float length)
    {
        var width = _bar.rect.width;
        for (var i = 0; i < places.Count; i++)
            MarkAt(_barMarks, i, _bar, new Vector2(6f, 16f)).anchoredPosition = new Vector2(width * places[i] / length, 0f);
        HideFrom(_barMarks, places.Count);
    }

    /// <param name="jumps">Seconds until each jump key is due.</param>
    /// <param name="paces">Seconds until each pace is due, with its name.</param>
    public void ShowStrip(IReadOnlyList<float> jumps, IReadOnlyList<(float Seconds, string Name)> paces)
    {
        _strip.gameObject.SetActive(true);
        for (var i = 0; i < jumps.Count; i++)
            MarkAt(_stripMarks, i, _strip, new Vector2(10f, 22f)).anchoredPosition = new Vector2(PositionOf(jumps[i]), 0f);
        HideFrom(_stripMarks, jumps.Count);

        var shown = 0;
        foreach (var (seconds, name) in paces)
        {
            // Once it is due, the hint itself shows the pace.
            if (seconds is <= 0f or > Seconds)
                continue;
            var label = LabelAt(shown++, name);
            label.Box.anchoredPosition = new Vector2(PositionOf(seconds), -16f);
        }
        for (var i = shown; i < _labels.Count; i++)
            _labels[i].Box.gameObject.SetActive(false);
    }

    public void HideStrip() => _strip.gameObject.SetActive(false);

    public void Hide()
    {
        HideStrip();
        HideFrom(_barMarks, 0);
    }

    private static float PositionOf(float seconds) => HorseAt + (StripWidth - HorseAt) * Mathf.Clamp01(seconds / Seconds);

    private RectTransform MarkAt(List<RectTransform> marks, int index, RectTransform bar, Vector2 size)
    {
        if (index == marks.Count)
        {
            var mark = Object.Instantiate(_markTemplate, bar);
            mark.name = "RidingPrompts Jump";
            mark.sizeDelta = size;
            mark.GetComponent<Image>().color = JumpColor;
            // The horse stays in front of the marks.
            mark.SetSiblingIndex(bar.Find("Handle").GetSiblingIndex());
            marks.Add(mark);
        }
        marks[index].gameObject.SetActive(true);
        return marks[index];
    }

    private static void HideFrom(List<RectTransform> marks, int first)
    {
        for (var i = first; i < marks.Count; i++)
            marks[i].gameObject.SetActive(false);
    }

    private Label LabelAt(int index, string text)
    {
        if (index == _labels.Count)
        {
            var root = Object.Instantiate(_labelTemplate, _strip);
            root.name = "RidingPrompts Pace";
            var description = root.transform.Find("HintDescriptionText");
            Object.Destroy(description.GetComponent<LanguageUpdater>());
            var box = root.GetComponent<RectTransform>();
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.pivot = new Vector2(0f, 1f);
            box.localScale = Vector3.one * LabelScale;
            _labels.Add(new Label(box, description.GetComponent<TextMeshProUGUI>()));
        }
        var label = _labels[index];
        label.Box.gameObject.SetActive(true);
        if (label.Shown != text)
        {
            label.Shown = text;
            label.Text.text = text;
            LayoutRebuilder.ForceRebuildLayoutImmediate(label.Text.rectTransform);
            LayoutRebuilder.ForceRebuildLayoutImmediate(label.Box);
        }
        return label;
    }
}
