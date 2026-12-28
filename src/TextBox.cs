using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>A small panel in the style of the game's hints, at the left or right edge of the screen.</summary>
internal sealed class TextBox
{
    /// <summary>The upper edge below the game's bars, and the distance from the edge of the screen.</summary>
    private const float Top = 2.5f;
    private const float Margin = 0.35f;
    private const float Scale = 0.65f;

    private readonly GameObject _root;
    private readonly RectTransform _box;
    private readonly TextMeshProUGUI _text;
    private string _shown = "";

    public TextBox(GameObject hintTemplate, Transform parent, string name)
    {
        _root = Object.Instantiate(hintTemplate, parent);
        _root.name = name;
        _root.transform.position = new Vector3(0f, Top, -20f);
        _root.transform.localScale *= Scale;
        foreach (var part in new[] { "Key", "Space", "RidingSimulatorAction" })
            Object.Destroy(_root.transform.Find(part).gameObject);
        _box = _root.transform.Find("HintDescriptionBG").GetComponent<RectTransform>();
        var description = _box.Find("HintDescriptionText");
        Object.Destroy(description.GetComponent<LanguageUpdater>());
        _text = description.GetComponent<TextMeshProUGUI>();
        _root.SetActive(false);
    }

    /// <summary>Shows a text, or hides the panel when it is empty.</summary>
    public void Show(string text, bool atRightEdge)
    {
        if (text == _shown)
            return;
        _shown = text;
        _root.SetActive(text.Length > 0);
        _text.text = text;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_text.rectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_box);

        // Measured from the edge, the box fits windows of any shape.
        var camera = Camera.main;
        var halfWidth = camera.orthographicSize * camera.aspect;
        var left = _box.TransformPoint(_box.rect.min).x;
        var right = _box.TransformPoint(_box.rect.max).x;
        var centre = camera.transform.position.x;
        var shift = atRightEdge ? centre + halfWidth - Margin - right : centre - halfWidth + Margin - left;
        _root.transform.position += new Vector3(shift, Top - _box.TransformPoint(_box.rect.max).y, 0f);
    }
}
