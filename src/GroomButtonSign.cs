using UnityEngine;
using UnityEngine.UI;

namespace GroomingHints;

/// <summary>The check mark or "!" on the button that opens the box with the tools.</summary>
internal sealed class GroomButtonSign
{
    private readonly Image _image;

    public GroomButtonSign(Transform button)
    {
        var sign = new GameObject("GroomingHints Sign");
        _image = sign.AddComponent<Image>();
        _image.preserveAspect = true;
        _image.raycastTarget = false;
        sign.transform.SetParent(button, false);
        sign.transform.localPosition = new Vector3(92f, 0f, 0f);
        _image.rectTransform.sizeDelta = new Vector2(34f, 34f);
    }

    public void Show(int spotsLeft)
    {
        _image.gameObject.SetActive(Plugin.GroomButton.Value);
        _image.sprite = GamePictures.Sign(spotsLeft == 0);
    }
}
