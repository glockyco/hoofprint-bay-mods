using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace RidingPrompts;

/// <summary>
/// When to press the jump key, in seconds from the game's own take-off point. Outside this window the
/// horse knocks the fence.
/// </summary>
internal readonly record struct JumpWindow(float Earliest, float Latest)
{
    /// <summary>
    /// Where in the window the hint names the moment. It lies before the middle, because riders press a
    /// little late rather than early and the picture on the screen is late as well. The start of the
    /// window needs room of its own, because downhill the legs come down sooner.
    /// </summary>
    private const float CueShare = 0.4f;

    public float Room => Latest - Earliest;

    /// <summary>The moment the hint names.</summary>
    public float Cue => Earliest + CueShare * (Latest - Earliest);
}

/// <summary>
/// What the game's files say about a kind of fence, written by tools/read_fences.py. The places are
/// metres from the fence to the horse.
/// </summary>
internal sealed class Fence
{
    /// <summary>For fences that the table does not have, such as those of a later game version.</summary>
    private static readonly Fence Usual = new(-2.3f, -2.8f, -1.4f, null, null, null);
    private static readonly JumpWindow UsualWindow = new(-0.15f, 0.05f);
    private static readonly JumpWindow UsualGallopWindow = new(-0.13f, 0.05f);

    private static readonly Dictionary<string, Fence> Known = Read();
    private static readonly Dictionary<string, Fence> ByGameName = new();

    private readonly JumpWindow? _trot;
    private readonly JumpWindow? _canter;
    private readonly JumpWindow? _gallop;

    private Fence(float takeOff, float gallopTakeOff, float refusal, JumpWindow? trot, JumpWindow? canter, JumpWindow? gallop)
    {
        (TakeOff, GallopTakeOff, Refusal) = (takeOff, gallopTakeOff, refusal);
        (_trot, _canter, _gallop) = (trot, canter, gallop);
    }

    public float TakeOff { get; }

    public float GallopTakeOff { get; }

    /// <summary>Where a horse that has not jumped refuses.</summary>
    public float Refusal { get; }

    /// <param name="name">The name in the game, with or without the marks of a copy.</param>
    public static Fence Of(string name)
    {
        if (!ByGameName.TryGetValue(name, out var fence))
        {
            var plain = Regex.Replace(name, @"^RidingObstacle |\(Clone\)| \(\d+\)", "").Trim();
            ByGameName[name] = fence = Known.GetValueOrDefault(plain, Usual);
        }
        return fence;
    }

    public JumpWindow Window(Pace pace) =>
        pace switch
        {
            Pace.Gallop => _gallop ?? UsualGallopWindow,
            Pace.Canter => _canter ?? UsualWindow,
            _ => _trot ?? UsualWindow,
        };

    private static Dictionary<string, Fence> Read()
    {
        using var stream = typeof(Fence).Assembly.GetManifestResourceStream("Fences.tsv")!;
        using var reader = new StreamReader(stream);
        var fences = new Dictionary<string, Fence>();
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('\t');
            fences[parts[0]] = new Fence(Metres(parts[1]), Metres(parts[2]), Metres(parts[3]), Window(parts[4]), Window(parts[5]), Window(parts[6]));
        }
        return fences;
    }

    private static float Metres(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static JumpWindow? Window(string text)
    {
        if (text == "-")
            return null;
        var split = text.IndexOf(':');
        return new JumpWindow(int.Parse(text[..split], CultureInfo.InvariantCulture) / 100f, int.Parse(text[(split + 1)..], CultureInfo.InvariantCulture) / 100f);
    }
}
