using System.Collections.Generic;
using UnityEngine;

namespace GroomingHints;

/// <summary>Soft lights on the places that a tool still has to clean.</summary>
internal sealed class SpotLights
{
    private const int PictureSize = 64;

    /// <summary>In front of the horse, but behind the foal that stands before it.</summary>
    private const float InFront = 0.3f;

    private static readonly Color Gold = new(1f, 0.82f, 0.25f);

    private readonly List<SpriteRenderer> _lights = new();
    private readonly Sprite _picture = SoftCircle();
    private int _lit;

    /// <param name="size">How large a light is on a spot that the game draws at its full size.</param>
    public void Show(IEnumerable<Collider2D> places, float size)
    {
        _lit = 0;
        foreach (var place in places)
        {
            if (!place.gameObject.activeInHierarchy)
                continue;
            if (_lit == _lights.Count)
                _lights.Add(NewLight());
            var light = _lights[_lit++];
            light.gameObject.SetActive(true);
            light.transform.position = place.transform.position - new Vector3(0f, 0f, InFront);
            light.transform.localScale = Vector3.one * (size * Mathf.Abs(place.transform.lossyScale.x));
        }

        for (var spare = _lit; spare < _lights.Count; spare++)
            _lights[spare].gameObject.SetActive(false);
    }

    /// <summary>Makes the lights swell and fade, so that they also stand out on a light coat.</summary>
    public void Pulse()
    {
        var color = Gold;
        color.a = 0.65f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
        for (var light = 0; light < _lit; light++)
            _lights[light].color = color;
    }

    private SpriteRenderer NewLight()
    {
        var light = new GameObject("GroomingHints Light").AddComponent<SpriteRenderer>();
        light.sprite = _picture;
        return light;
    }

    private static Sprite SoftCircle()
    {
        var texture = new Texture2D(PictureSize, PictureSize, TextureFormat.RGBA32, false);
        var middle = (PictureSize - 1) / 2f;
        for (var x = 0; x < PictureSize; x++)
        {
            for (var y = 0; y < PictureSize; y++)
            {
                var outwards = Mathf.Sqrt((x - middle) * (x - middle) + (y - middle) * (y - middle)) / middle;
                var fade = Mathf.Clamp01(1f - outwards);
                var soft = fade * fade * (3f - 2f * fade);
                // Weaker in the middle, so that the dirt itself stays visible.
                var middleGlow = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(outwards / 0.45f));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Min(1f, soft * 1.6f) * middleGlow));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, PictureSize, PictureSize), new Vector2(0.5f, 0.5f), PictureSize);
    }
}
