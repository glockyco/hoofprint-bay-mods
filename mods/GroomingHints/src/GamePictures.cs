using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GroomingHints;

/// <summary>The game's own pictures, which the mod uses so that its signs look like the game's.</summary>
internal static class GamePictures
{
    public const string Brush = "ui-icons_brush";
    public const string CheckMark = "icons-gui_tickmark_green";
    public const string ToDo = "icons-gui_exclamationmark-yellow";

    private static readonly Dictionary<string, Sprite> Found = new();

    public static Sprite? Sign(bool done) => Find(done ? CheckMark : ToDo);

    /// <summary>Finds a picture by its name among those that the game has loaded.</summary>
    public static Sprite? Find(string name)
    {
        // The game can unload a picture with its scene.
        if (Found.TryGetValue(name, out var known) && known != null)
            return known;
        var sprite = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(sprite => sprite.name == name);
        if (sprite != null)
            Found[name] = sprite;
        return sprite;
    }
}
