using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>A small panel in the style of the game's hints, at an edge of the screen or beside the rider.</summary>
internal sealed class TextBox
{
    /// <summary>The upper edge below the game's bars, and the distance from the edge of the screen.</summary>
    private const float Top = 2.5f;
    private const float Margin = 0.35f;

    private readonly GameObject _root;
    private readonly RectTransform _box;
    private readonly TextMeshProUGUI _text;
    private string _shown = "";

    public TextBox(GameObject hintTemplate, Transform parent, string name, float scale = 0.65f)
    {
        _root = Object.Instantiate(hintTemplate, parent);
        _root.name = name;
        _root.transform.position = new Vector3(0f, Top, -20f);
        _root.transform.localScale *= scale;
        foreach (var part in new[] { "Key", "Space", "RidingSimulatorAction" })
            Object.Destroy(_root.transform.Find(part).gameObject);
        _box = _root.transform.Find("HintDescriptionBG").GetComponent<RectTransform>();
        var description = _box.Find("HintDescriptionText");
        Object.Destroy(description.GetComponent<LanguageUpdater>());
        _text = description.GetComponent<TextMeshProUGUI>();
        _root.SetActive(false);
    }

    /// <summary>Shows a text at an edge of the screen, or hides the panel when it is empty.</summary>
    public void Show(string text, bool atRightEdge)
    {
        if (!Change(text))
            return;
        // Measured from the edge, the box fits windows of any shape.
        var camera = Camera.main;
        var halfWidth = camera.orthographicSize * camera.aspect;
        var (min, max) = (_box.TransformPoint(_box.rect.min), _box.TransformPoint(_box.rect.max));
        var centre = camera.transform.position.x;
        var shift = atRightEdge ? centre + halfWidth - Margin - max.x : centre - halfWidth + Margin - min.x;
        _root.transform.position += new Vector3(shift, Top - max.y, 0f);
    }

    /// <summary>Shows a text to the right of a place, or hides the panel when it is empty.</summary>
    public void ShowFrom(Vector2 place, string text)
    {
        if (!Change(text))
            return;
        var (min, max) = (_box.TransformPoint(_box.rect.min), _box.TransformPoint(_box.rect.max));
        _root.transform.position += new Vector3(place.x - min.x, place.y - (min.y + max.y) / 2f, 0f);
    }

    /// <returns>Whether there is a new text, which needs its place.</returns>
    private bool Change(string text)
    {
        if (text == _shown)
            return false;
        _shown = text;
        _root.SetActive(text.Length > 0);
        _text.text = text;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_text.rectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_box);
        return text.Length > 0;
    }
}
