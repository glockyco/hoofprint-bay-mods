using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GroomingHints;

/// <summary>
/// The button below the box that switches the lights on the missed spots on and off, for all horses and until
/// the next click. A click with a tool in the hand puts the tool back, so it cannot work only while held.
/// </summary>
internal sealed class EyeButton
{
    private const int PictureSize = 96;

    private static readonly Color Ink = new(0.23f, 0.13f, 0.1f);

    private readonly GameObject _button;
    private readonly Image _eye;

    public EyeButton(Transform closeButton)
    {
        _button = Object.Instantiate(closeButton.gameObject, closeButton.parent);
        _button.name = "GroomingHints Eye";
        _button.transform.localPosition = closeButton.localPosition - new Vector3(90f, 0f, 0f);
        var button = _button.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener((UnityAction)(() => Plugin.Spots.Value = !Plugin.Spots.Value));
        _eye = _button.transform.Find("Icon").GetComponent<Image>();
        _eye.sprite = Eye();
        _eye.preserveAspect = true;
    }

    public void Update()
    {
        _button.SetActive(Plugin.Eye.Value);
        _eye.color = Plugin.Spots.Value ? new Color(1f, 0.8f, 0.3f) : Color.white;
    }

    /// <summary>Draws an open eye with ink lines like the game's, because the game has no such picture.</summary>
    private static Sprite Eye()
    {
        var texture = new Texture2D(PictureSize, PictureSize, TextureFormat.RGBA32, false);
        for (var x = 0; x < PictureSize; x++)
        {
            for (var y = 0; y < PictureSize; y++)
            {
                var (across, up) = ((x + 0.5f) / PictureSize * 2f - 1f, (y + 0.5f) / PictureSize * 2f - 1f);
                // The lids are two circles that overlap.
                var lids = Mathf.Max(Distance(across, up + 0.62f), Distance(across, up - 0.62f)) - 1.08f;
                var iris = Distance(across, up) - 0.3f;
                var shine = Distance(across + 0.1f, up - 0.1f) - 0.08f;
                var isInk = lids > -0.1f || (iris < 0f && shine > 0f);
                var color = isInk ? Ink : Color.white;
                color.a = Mathf.Clamp01(-lids * PictureSize / 2f);
                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, PictureSize, PictureSize), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float Distance(float across, float up) => Mathf.Sqrt(across * across + up * up);
}
