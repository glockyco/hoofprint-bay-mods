using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>
/// Shows the jumps still ahead as marks on the game's track bar. A short copy of the bar below it
/// shows the next seconds, where each jump and each key for a change of pace reaches the horse at the
/// moment to press.
/// </summary>
internal sealed class TrackAhead
{
    /// <summary>The time the strip covers.</summary>
    public const float Seconds = 5f;

    private const float StripWidth = 560f;
    private const float HorseAt = 28f;
    private const float LabelScale = 0.42f;
    private const float KeyHeight = 40f;
    private static readonly Color JumpColor = new(0.85f, 0.4f, 0.1f);
    private static readonly Color MistakeColor = new(0.8f, 0.08f, 0.08f);

    private readonly RectTransform _bar;
    private readonly RectTransform _strip;
    private readonly RectTransform _markTemplate;
    private readonly GameObject _hintTemplate;
    private readonly Sidescroller _ride;
    private readonly List<RectTransform> _barMarks = new();
    private readonly List<RectTransform> _stripMarks = new();
    private readonly List<PaceKey> _faster = new();
    private readonly List<PaceKey> _slower = new();
    private PaceKey? _praise;

    /// <summary>A copy of the player's key with the name of the pace below it.</summary>
    private sealed record PaceKey(RectTransform Root, RectTransform Box, TextMeshProUGUI Text)
    {
        public string Shown { get; set; } = "";
    }

    public TrackAhead(Sidescroller ride, GameObject hintTemplate)
    {
        _bar = ride.courseProgressBar.GetComponent<RectTransform>();
        _markTemplate = ride.courseProgressBarRoundMarkerTemplate;
        _hintTemplate = hintTemplate;
        _ride = ride;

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

    /// <summary>Marks a jump that went wrong. The mark stays after the ride.</summary>
    public void ShowMistake(float place, float length)
    {
        var mark = NewMark(_bar, new Vector2(9f, 22f), MistakeColor);
        mark.anchoredPosition = new Vector2(_bar.rect.width * place / length, 0f);
        mark.gameObject.SetActive(true);
    }

    /// <param name="jumps">Seconds until each jump key is due.</param>
    /// <param name="paces">Seconds until the key for each change of pace is due, with the name of the new pace.</param>
    /// <param name="praise">Praise helps right now.</param>
    public void ShowStrip(IReadOnlyList<float> jumps, IReadOnlyList<(float Seconds, string Name, bool Faster)> paces, bool praise)
    {
        _strip.gameObject.SetActive(true);
        for (var i = 0; i < jumps.Count; i++)
            MarkAt(_stripMarks, i, _strip, new Vector2(10f, 22f)).anchoredPosition = new Vector2(PositionOf(jumps[i]), 0f);
        HideFrom(_stripMarks, jumps.Count);

        int faster = 0, slower = 0;
        foreach (var pace in paces)
        {
            if (pace.Seconds > Seconds)
                continue;
            var key = pace.Faster ? KeyAt(_faster, faster++, _ride.inputRidingFaster) : KeyAt(_slower, slower++, _ride.inputRidingSlower);
            key.Root.anchoredPosition = new Vector2(PositionOf(pace.Seconds), 0f);
            SetName(key, pace.Name);
        }
        HideFrom(_faster, faster);
        HideFrom(_slower, slower);

        if (praise && _praise == null)
        {
            _praise = NewKey(_ride.inputRidingPraise);
            _praise.Root.anchoredPosition = new Vector2(HorseAt, 0f);
            SetName(_praise, Lang.gs("ui.riding.tutorial.praise"));
        }
        _praise?.Root.gameObject.SetActive(praise);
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
            marks.Add(NewMark(bar, size, JumpColor));
        marks[index].gameObject.SetActive(true);
        return marks[index];
    }

    private RectTransform NewMark(RectTransform bar, Vector2 size, Color color)
    {
        var mark = Object.Instantiate(_markTemplate, bar);
        mark.name = "RidingPrompts Jump";
        mark.sizeDelta = size;
        mark.GetComponent<Image>().color = color;
        // The horse stays in front of the marks.
        mark.SetSiblingIndex(bar.Find("Handle").GetSiblingIndex());
        return mark;
    }

    private static void HideFrom(List<RectTransform> marks, int first)
    {
        for (var i = first; i < marks.Count; i++)
            marks[i].gameObject.SetActive(false);
    }

    private static void HideFrom(List<PaceKey> keys, int first)
    {
        for (var i = first; i < keys.Count; i++)
            keys[i].Root.gameObject.SetActive(false);
    }

    private PaceKey KeyAt(List<PaceKey> keys, int index, InputActionReference input)
    {
        if (index == keys.Count)
            keys.Add(NewKey(input));
        keys[index].Root.gameObject.SetActive(true);
        return keys[index];
    }

    private PaceKey NewKey(InputActionReference input)
    {
        var root = new GameObject("RidingPrompts Pace").AddComponent<RectTransform>();
        root.gameObject.SetActive(false);
        root.SetParent(_strip, false);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
        root.sizeDelta = Vector2.zero;
        // The game's KeyHintUpdater chooses between these two and finds them by their names.
        foreach (var name in new[] { "Key", "Space" })
        {
            var key = Object.Instantiate(_hintTemplate.transform.Find(name).gameObject, root);
            key.name = name;
            Hint.SetKey(key, input);
            var rect = key.GetComponent<RectTransform>();
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one * (KeyHeight / rect.rect.height);
        }

        var box = Object.Instantiate(_hintTemplate.transform.Find("HintDescriptionBG").gameObject, root).GetComponent<RectTransform>();
        var description = box.Find("HintDescriptionText");
        Object.Destroy(description.GetComponent<LanguageUpdater>());
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
        box.pivot = new Vector2(0.5f, 1f);
        box.localScale = Vector3.one * LabelScale;
        box.anchoredPosition = new Vector2(0f, -24f);
        return new PaceKey(root, box, description.GetComponent<TextMeshProUGUI>());
    }

    private static void SetName(PaceKey key, string name)
    {
        if (key.Shown == name)
            return;
        key.Shown = name;
        key.Text.text = name;
        LayoutRebuilder.ForceRebuildLayoutImmediate(key.Text.rectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(key.Box);
    }
}
