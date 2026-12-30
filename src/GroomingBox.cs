using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GroomingHints;

/// <summary>Watches the box with the grooming tools in the stable, and updates what the mod shows there.</summary>
public sealed class GroomingBox : MonoBehaviour
{
    /// <summary>The spots change only while a tool touches the horse, so ten looks a second are enough.</summary>
    private const float SecondsBetweenLooks = 0.1f;

    private readonly List<(GroomingTool Tool, ToolBadge Badge)> _tools = new();
    private SpotLights? _lights;
    private EyeButton? _eye;
    private GroomButtonSign? _buttonSign;
    private float _nextLook;
    private bool _wasInHand;

    private void Start()
    {
        var stable = GetComponent<UiStable>();
        var groomButton = stable.actions.transform.Find("ActionBrush");
        var caption = groomButton.Find("TextAction").gameObject;
        foreach (var brush in stable.brushStorage.GetComponentsInChildren<StableBrush>(true))
            _tools.Add((new GroomingTool(brush), new ToolBadge(brush, caption)));
        _lights = new SpotLights();
        _eye = new EyeButton(stable.brushStorage.transform.Find("ButtonClose"));
        _buttonSign = new GroomButtonSign(groomButton);
    }

    private void Update()
    {
        _lights!.Pulse();
        if (Time.unscaledTime < _nextLook)
            return;
        _nextLook = Time.unscaledTime + SecondsBetweenLooks;
        var lit = Enumerable.Empty<Collider2D>();
        var lightSize = 0f;
        var leftForAll = 0;
        foreach (var (tool, badge) in _tools)
        {
            var left = tool.PlacesLeft();
            leftForAll += left.Count;
            badge.Show(left.Count);
            if (tool.IsInHand && SpotsWanted())
                (lit, lightSize) = (left, tool.LightSize);
        }

        var isInHand = _tools.Any(entry => entry.Tool.IsInHand);
        if (_wasInHand && !isInHand)
        {
            foreach (var (_, badge) in _tools)
                badge.BringToFront();
        }

        _wasInHand = isInHand;
        _lights.Show(lit, lightSize);
        _eye!.Update();
        _buttonSign!.Show(leftForAll);
    }

    private bool SpotsWanted() =>
        Plugin.Spots.Value switch
        {
            SpotHint.Always => true,
            SpotHint.OnRequest => _eye!.IsOn || (Keyboard.current?[Plugin.SpotsKey.Value].isPressed ?? false),
            _ => false,
        };
}
