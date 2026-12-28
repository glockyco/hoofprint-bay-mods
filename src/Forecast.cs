using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>
/// Before the start, a card with what to expect from the ride. During the ride, one status word and
/// a pointer on the strength bar for the strength left at the finish at the current pace.
/// </summary>
internal sealed class Forecast
{
    /// <summary>Height below the game's bars, and distance from the edge of the screen.</summary>
    private const float Height = 2.25f;
    private const float Margin = 0.35f;
    private const float Scale = 0.65f;

    private static readonly Color PointerColor = new(1f, 0.85f, 0.35f);
    private static readonly Color WarningColor = new(0.9f, 0.2f, 0.2f);

    private readonly GameObject _root;
    private readonly RectTransform _box;
    private readonly TextMeshProUGUI _text;
    private readonly RectTransform _pointer;
    private readonly Image _pointerImage;
    private readonly float _barWidth;
    private string _shown = "";

    public Forecast(GameObject hintTemplate, Sidescroller ride)
    {
        _root = Object.Instantiate(hintTemplate, ride.transform);
        _root.name = "RidingPrompts Forecast";
        _root.transform.position = new Vector3(0f, Height, -20f);
        _root.transform.localScale *= Scale;
        foreach (var part in new[] { "Key", "Space", "RidingSimulatorAction" })
            Object.Destroy(_root.transform.Find(part).gameObject);
        _box = _root.transform.Find("HintDescriptionBG").GetComponent<RectTransform>();
        var description = _box.Find("HintDescriptionText");
        Object.Destroy(description.GetComponent<LanguageUpdater>());
        _text = description.GetComponent<TextMeshProUGUI>();
        _root.SetActive(false);

        // The game's own pointer shows the strength from below the bar. Its copy points from above.
        var pointer = Object.Instantiate(ride.strengthNowMarker.gameObject, ride.strengthNowMarker.parent);
        pointer.name = "RidingPrompts StrengthAtFinish";
        _pointer = pointer.GetComponent<RectTransform>();
        _pointer.localEulerAngles += new Vector3(0f, 0f, 180f);
        _pointerImage = pointer.GetComponent<Image>();
        _barWidth = ride.strengthToday.rectTransform.rect.width;
    }

    /// <param name="slowDown">The player has to slow down now, or the horse runs out of strength.</param>
    public void Update(RidePlan plan, bool slowDown)
    {
        var riding = plan.Elapsed > 0f;
        _pointer.gameObject.SetActive(riding);
        if (riding)
        {
            _pointer.anchoredPosition = new Vector2(_barWidth * plan.StrengthAtFinish / 100f, 0f);
            _pointerImage.color = slowDown ? WarningColor : PointerColor;
        }
        SetText(riding ? OutlookText.Status(plan.Outlook) : OutlookText.Card(plan.Outlook), atRightEdge: true);
    }

    /// <summary>
    /// Shows only a text, such as the tip after a ride, or hides everything when it is empty. The
    /// game opens its results on the right, so the text goes to the left edge.
    /// </summary>
    public void ShowOnly(string text)
    {
        _pointer.gameObject.SetActive(false);
        SetText(text, atRightEdge: false);
    }

    private void SetText(string text, bool atRightEdge)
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
        _root.transform.position += new Vector3(shift, 0f, 0f);
    }
}
