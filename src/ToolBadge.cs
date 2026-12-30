using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GroomingHints;

/// <summary>The number of spots left or the check mark beside a tool. It stays in the box while the tool is in the hand.</summary>
internal sealed class ToolBadge
{
    private const float Size = 36f;

    private readonly GameObject _number;
    private readonly GameObject _checkMark;
    private readonly TMP_Text _text;
    private int _shown = -1;

    /// <param name="caption">A text of the game to copy, for its font and color.</param>
    public ToolBadge(StableBrush brush, GameObject caption)
    {
        // The hoof pick's picture is not in the middle of its area, so the picture decides.
        var picture = brush.GetComponentInChildren<Image>(true).rectTransform;
        var corner = new Vector3(picture.rect.xMax, picture.rect.yMin) * 0.8f;
        var box = brush.transform.parent;
        var place = box.InverseTransformPoint(picture.TransformPoint(corner));

        _number = Picture("Spots left", box, place, "UI_bg_round", Size);
        _checkMark = Picture("Done", box, place, GamePictures.CheckMark, Size * 1.15f);
        var text = Object.Instantiate(caption, _number.transform);
        foreach (var updater in text.GetComponentsInChildren<LanguageUpdater>(true))
            Object.DestroyImmediate(updater);
        var area = text.GetComponent<RectTransform>();
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
        _text = text.GetComponent<TMP_Text>();
        _text.alignment = TextAlignmentOptions.Center;
        _text.raycastTarget = false;
        _text.fontSize = 20f;
        _number.SetActive(false);
        _checkMark.SetActive(false);
    }

    public void Show(int left)
    {
        _checkMark.SetActive(left == 0 && Plugin.Tools.Value != ToolHint.Off);
        _number.SetActive(left > 0 && Plugin.Tools.Value == ToolHint.Numbers);
        if (left == _shown)
            return;
        _shown = left;
        _text.text = left.ToString();
    }

    /// <summary>The game puts a tool in front of everything else in the box when the player takes it.</summary>
    public void BringToFront()
    {
        _number.transform.SetAsLastSibling();
        _checkMark.transform.SetAsLastSibling();
    }

    private static GameObject Picture(string name, Transform parent, Vector3 place, string sprite, float size)
    {
        var picture = new GameObject("GroomingHints " + name);
        var image = picture.AddComponent<Image>();
        image.sprite = GamePictures.Find(sprite);
        image.preserveAspect = true;
        // The player reaches for the tool behind it.
        image.raycastTarget = false;
        picture.transform.SetParent(parent, false);
        picture.transform.localPosition = place;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return picture;
    }
}
