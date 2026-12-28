using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace RidingPrompts;

/// <summary>
/// When to press the jump key, in seconds from the game's own take-off point. Outside this window the
/// horse knocks the obstacle.
/// </summary>
internal readonly record struct JumpWindow(float Earliest, float Latest)
{
    /// <summary>
    /// Where in the window the hint names the moment. Downhill the legs come down sooner, which takes
    /// away from the start of the window, and riders press a little late rather than early.
    /// </summary>
    private const float CueShare = 0.6f;

    /// <summary>For obstacles the table does not have, such as banks and those of a later game version.</summary>
    private static readonly JumpWindow AtGallop = new(-0.13f, 0.05f);
    private static readonly JumpWindow AtOtherPaces = new(-0.15f, 0.05f);

    /// <summary>Clean windows per obstacle and pace, written by tools/jump_windows.py.</summary>
    private static readonly Dictionary<(string, Pace), JumpWindow> Known = Read();

    private static readonly Dictionary<string, string> Names = new();

    /// <summary>The moment the hint names.</summary>
    public float Cue => Earliest + CueShare * (Latest - Earliest);

    /// <param name="obstacle">The name of the obstacle in the game, with or without the marks of a copy.</param>
    public static JumpWindow For(string obstacle, Pace pace)
    {
        if (!Names.TryGetValue(obstacle, out var name))
            Names[obstacle] = name = Regex.Replace(obstacle, @"^RidingObstacle |\(Clone\)| \(\d+\)", "").Trim();
        return Known.TryGetValue((name, pace), out var window) ? window
            : pace >= Pace.Gallop ? AtGallop
            : AtOtherPaces;
    }

    private static Dictionary<(string, Pace), JumpWindow> Read()
    {
        using var stream = typeof(JumpWindow).Assembly.GetManifestResourceStream("JumpWindows.tsv")!;
        using var reader = new StreamReader(stream);
        var windows = new Dictionary<(string, Pace), JumpWindow>();
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('\t');
            windows[(parts[0], Enum.Parse<Pace>(parts[1], ignoreCase: true))] = new JumpWindow(Hundredths(parts[2]), Hundredths(parts[3]));
        }
        return windows;

        static float Hundredths(string text) => int.Parse(text, CultureInfo.InvariantCulture) / 100f;
    }
}
