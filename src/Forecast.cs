using UnityEngine;
using UnityEngine.UI;

namespace RidingPrompts;

/// <summary>
/// Before the start, a card with what to expect from the ride. During the ride, one status word and
/// a pointer on the strength bar for the strength left at the finish at the current pace.
/// </summary>
internal sealed class Forecast
{
    private static readonly Color PointerColor = new(1f, 0.85f, 0.35f);
    private static readonly Color WarningColor = new(0.9f, 0.2f, 0.2f);

    private readonly TextBox _box;
    private readonly RectTransform _pointer;
    private readonly Image _pointerImage;
    private readonly float _barWidth;

    public Forecast(GameObject hintTemplate, Sidescroller ride)
    {
        _box = new TextBox(hintTemplate, ride.transform, "RidingPrompts Forecast");

        // The game's own pointer shows the strength from below the bar. Its copy points from above.
        var pointer = Object.Instantiate(ride.strengthNowMarker.gameObject, ride.strengthNowMarker.parent);
        pointer.name = "RidingPrompts StrengthAtFinish";
        _pointer = pointer.GetComponent<RectTransform>();
        _pointer.localEulerAngles += new Vector3(0f, 0f, 180f);
        _pointerImage = pointer.GetComponent<Image>();
        _barWidth = ride.strengthToday.rectTransform.rect.width;
    }

    /// <param name="isSlowingDown">The hint asks for a slower pace.</param>
    /// <param name="strengthToFinish">What would help a horse that will probably fail, or null.</param>
    public void Update(Preparation plan, int? strengthToFinish, RideWatch watch, bool isSlowingDown)
    {
        var riding = watch.SecondsSinceStart > 0f;
        _pointer.gameObject.SetActive(riding);
        if (riding)
        {
            var left = plan.StrengthAtFinish(watch.State);
            _pointer.anchoredPosition = new Vector2(_barWidth * left / 100f, 0f);
            // The plan may well ask for a sprint that would not last, so the pointer warns only with the hint.
            _pointerImage.color = isSlowingDown && left <= 0f ? WarningColor : PointerColor;
        }
        _box.Show(riding ? OutlookText.Status(plan.Outlook) : OutlookText.Card(plan.Outlook, strengthToFinish), atRightEdge: true);
    }

    /// <summary>
    /// Shows only a text, such as the tip after a ride, or hides everything when it is empty. The
    /// game opens its results on the right, so the text goes to the left edge.
    /// </summary>
    public void ShowOnly(string text)
    {
        _pointer.gameObject.SetActive(false);
        _box.Show(text, atRightEdge: false);
    }
}
