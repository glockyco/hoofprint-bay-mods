using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// A small key beside the confidence bar while praise can raise the confidence. The gain is small, so it
/// stays away from the hints for pace and jumps.
/// </summary>
internal sealed class PraiseMark
{
    /// <summary>Above this trust praise after a change of pace gains too little.</summary>
    private const int TrustWorthRaising = 50;
    private const float KeyHeight = 26f;
    private const float Gap = 18f;

    private readonly Sidescroller _ride;
    private readonly RectTransform _key;

    public PraiseMark(Sidescroller ride, GameObject hintTemplate)
    {
        _ride = ride;
        var bar = ride.trustNow.rectTransform.parent;
        _key = Hint.CopyKey(hintTemplate, bar, ride.inputRidingPraise, KeyHeight);
        _key.name = "RidingPrompts Praise";
        _key.anchorMin = _key.anchorMax = new Vector2(1f, 0.5f);
        _key.anchoredPosition = new Vector2(Gap, 0f);
    }

    /// <summary>
    /// The game rewards praise within a second of a change of pace, at most every three seconds.
    /// </summary>
    public void Update(bool isAllowed)
    {
        var helps =
            isAllowed
            && _ride.horse.mood == Mood.NORMAL
            && _ride.horse.Data.trust < TrustWorthRaising
            && Time.time < _ride.timestampLastCorrectGaitChange + 1f
            && Time.time > _ride.timestampLastPraise + 3f;
        if (_key.gameObject.activeSelf != helps)
            _key.gameObject.SetActive(helps);
    }
}
