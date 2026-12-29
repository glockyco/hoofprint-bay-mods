using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>
/// A copy of one of the riding tutorial's key hints. The copied KeyHintUpdater shows the player's
/// own key binding in the player's keyboard layout.
/// </summary>
internal sealed class Hint
{
    private static readonly Color NowColor = new(1f, 0.6f, 0.2f);
    private static readonly Color HoldColor = new(0.6f, 0.8f, 1f);
    private static readonly Color BarColor = new(0.85f, 0.4f, 0.1f);
    private static readonly Color TrackColor = new(0.25f, 0.13f, 0.08f);
    private const float BarWidth = 220f;

    private readonly GameObject _root;
    private readonly RectTransform _box;
    private readonly TextMeshProUGUI _text;
    private readonly Image[] _keys;
    private readonly RectTransform? _bar;
    private readonly string _label;
    private string _shown = "";

    public Hint(GameObject template, Transform parent, InputActionReference input, string labelKey, Vector3 position, bool withBar = false)
    {
        _root = Object.Instantiate(template, parent);
        _root.name = "RidingPrompts " + labelKey;
        _root.transform.position = position;
        SetKey(_root, input);

        _box = _root.transform.Find("HintDescriptionBG").GetComponent<RectTransform>();
        var description = _box.Find("HintDescriptionText");
        Object.Destroy(description.GetComponent<LanguageUpdater>());
        _text = description.GetComponent<TextMeshProUGUI>();
        _label = Lang.gs(labelKey);
        _keys = new[]
        {
            _root.transform.Find("Key").GetComponent<Image>(),
            _root.transform.Find("Space").GetComponent<Image>(),
        };
        if (withBar)
            _bar = CreateBar(_root.transform);
        _root.SetActive(false);
    }

    /// <summary>
    /// Makes copied keys show a binding, and keeps them still. In the tutorial they pulse all the
    /// time, which is too restless for hints that appear throughout a ride.
    /// </summary>
    public static void SetKey(GameObject copy, InputActionReference input)
    {
        foreach (var updater in copy.GetComponentsInChildren<KeyHintUpdater>(true))
            updater.inputAction = input;
        foreach (var pulse in copy.GetComponentsInChildren<Animation>(true))
        {
            pulse.transform.localScale = Vector3.one;
            Object.DestroyImmediate(pulse);
        }
    }

    /// <summary>A small, hidden copy of only the key, without the words.</summary>
    public static RectTransform CopyKey(GameObject template, Transform parent, InputActionReference input, float height)
    {
        var root = new GameObject("RidingPrompts Key").AddComponent<RectTransform>();
        root.gameObject.SetActive(false);
        root.SetParent(parent, false);
        root.sizeDelta = Vector2.zero;
        // The game's KeyHintUpdater chooses between these two and finds them by their names.
        foreach (var name in new[] { "Key", "Space" })
        {
            var key = Object.Instantiate(template.transform.Find(name).gameObject, root);
            key.name = name;
            SetKey(key, input);
            var rect = key.GetComponent<RectTransform>();
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one * (height / rect.rect.height);
        }
        return root;
    }

    /// <param name="detail">Text after the label, such as the pace to reach and the reason.</param>
    /// <param name="progress">How close the moment to press is, from 0 to 1, where 1 means now.</param>
    /// <param name="title">Replaces the label.</param>
    /// <param name="holds">The key holds the pace instead of changing it.</param>
    public void Show(string detail = "", float progress = 1f, string? title = null, bool holds = false)
    {
        if (!_root.activeSelf)
            _root.SetActive(true);

        var now = progress >= 1f;
        var text = (title ?? _label) + detail;
        if (_shown != text)
        {
            _shown = text;
            _text.text = text;
            // The box is sized from the text, so the text has to be measured first.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_text.rectTransform);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_box);
        }

        foreach (var key in _keys)
            key.color = holds ? HoldColor : _bar != null && now ? NowColor : Color.white;
        if (_bar != null)
            _bar.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(progress), 14f);
    }

    public void Hide()
    {
        if (_root.activeSelf)
            _root.SetActive(false);
    }

    private static RectTransform CreateBar(Transform canvas)
    {
        CreateStrip(canvas, "CountdownTrack", TrackColor).sizeDelta = new Vector2(BarWidth + 6f, 20f);
        return CreateStrip(canvas, "Countdown", BarColor);
    }

    private static RectTransform CreateStrip(Transform canvas, string name, Color color)
    {
        var strip = new GameObject(name).AddComponent<Image>();
        strip.color = color;
        strip.raycastTarget = false;
        var rect = strip.rectTransform;
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(name == "Countdown" ? 3f : 0f, -50f);
        return rect;
    }
}
