using UnityEngine;

namespace GroomingHints;

/// <summary>A small brush above a horse in the yard that still needs grooming.</summary>
public sealed class YardSign : MonoBehaviour
{
    private const float SecondsBetweenLooks = 0.5f;
    private const float Height = 1.55f;
    private const float Size = 0.75f;

    private YardHorse? _horse;
    private GameObject? _sign;
    private float _nextLook;

    private void Start()
    {
        _horse = GetComponent<YardHorse>();
        _sign = new GameObject("GroomingHints Sign");
        _sign.transform.SetParent(transform, false);
        _sign.transform.localPosition = new Vector3(0f, Height, -1f);
        Layer("UI_bg_round", Size, 0f);
        Layer(GamePictures.Brush, Size * 0.72f, -0.01f);
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextLook)
            return;
        _nextLook = Time.unscaledTime + SecondsBetweenLooks;
        var data = _horse!.data;
        _sign!.SetActive(Plugin.Yard.Value && data != null && HorseGrooming.SpotsLeftWithFoal(data) > 0);
    }

    private void Layer(string picture, float size, float depth)
    {
        var sprite = GamePictures.Find(picture);
        if (sprite == null)
            return;
        var layer = new GameObject(picture).AddComponent<SpriteRenderer>();
        layer.sprite = sprite;
        layer.transform.SetParent(_sign!.transform, false);
        layer.transform.localPosition = new Vector3(0f, 0f, depth);
        layer.transform.localScale = Vector3.one * (size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
    }
}
