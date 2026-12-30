using System;
using System.Collections.Concurrent;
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

    /// <summary>What suits most fences.</summary>
    public static JumpWindow Usual { get; } = new(-0.15f, 0.05f);

    public float Room => Latest - Earliest;

    /// <summary>What a rider needs from the moment on, because even a prompt key comes about 0.1 s after it.</summary>
    private const float RoomForRider = 0.13f;

    /// <summary>The start of the window is a guess to within a frame.</summary>
    private const float Margin = 0.02f;

    /// <summary>The moment the hint names. In a short window it comes as early as the fence allows.</summary>
    public float Cue => Math.Max(Earliest + Margin, Math.Min(Earliest + CueShare * Room, Latest - RoomForRider));
}

/// <summary>What becomes of a jump of one height and length over a fence.</summary>
/// <param name="Window">When to press the key, or null when the jump touches the fence in any case.</param>
/// <param name="Falls">The horse falls when it touches the fence, because it hits a part that does not drop.</param>
internal readonly record struct Flight(JumpWindow? Window, bool Falls)
{
    /// <summary>A shorter window than this takes more luck than skill.</summary>
    private const float LeastRoom = 0.12f;

    /// <summary>When to press the key, or would be for a horse that clears the fence.</summary>
    public JumpWindow Key => Window ?? JumpWindow.Usual;

    /// <summary>Whether a careful rider clears the fence like this.</summary>
    public bool IsClean => Window is { } window && window.Room >= LeastRoom;

    /// <summary>The chance that a careful rider does not clear the fence, which only a short window makes likely.</summary>
    public float ChanceOfMissing
    {
        get
        {
            const float enoughRoom = 0.2f;
            return IsClean ? Math.Clamp((enoughRoom - Window!.Value.Room) * 2.5f, 0f, 1f) : 1f;
        }
    }
}

/// <summary>
/// What the game's files say about a kind of fence, written by tools/read_fences.py. The places are
/// metres from the fence to the horse.
/// </summary>
internal sealed class Fence
{
    private static readonly Dictionary<string, Fence> Known = Read();

    /// <summary>The courses of a list are read side by side, so several threads look up fences at once.</summary>
    private static readonly ConcurrentDictionary<string, Fence> ByGameName = new();

    private readonly bool _isSolid;

    /// <summary>What the jumps of each pace do, by height and airtime. Empty for fences on uneven ground.</summary>
    private readonly Dictionary<(Pace, int, int), Flight> _flights;

    private Fence(string name, bool isSolid, float takeOff, float gallopTakeOff, float refusal, float roomBehind, Dictionary<(Pace, int, int), Flight> flights)
    {
        (Name, _isSolid, _flights) = (name, isSolid, flights);
        (TakeOff, GallopTakeOff, Refusal, RoomBehind) = (takeOff, gallopTakeOff, refusal, roomBehind);
    }

    public string Name { get; }

    public float TakeOff { get; }

    public float GallopTakeOff { get; }

    /// <summary>Where a horse that has not jumped refuses.</summary>
    public float Refusal { get; }

    /// <summary>How close a horse that backs up gets to a fence behind it.</summary>
    public float RoomBehind { get; }

    /// <param name="name">The name in the game, with or without the marks of a copy.</param>
    public static Fence Of(string name) => ByGameName.GetOrAdd(name, Find);

    private static Fence Find(string name)
    {
        var plain = Regex.Replace(name, @"^RidingObstacle |\(Clone\)| \(\d+\)", "").Trim();
        // The table does not have the fences of a later game version.
        return Known.GetValueOrDefault(plain) ?? new Fence(plain, false, -2.3f, -2.8f, -1.4f, 2f, new());
    }

    /// <param name="isFull">Whether the jump is as high and long as the fence asks for. Where nothing better is known, that decides.</param>
    public Flight Try(Pace pace, int height, int airtime, bool isFull) =>
        _flights.TryGetValue((pace, height, airtime), out var flight) ? flight
        : isFull ? new Flight(JumpWindow.Usual, _isSolid)
        : new Flight(null, _isSolid);

    private static Dictionary<string, Fence> Read()
    {
        using var stream = typeof(Fence).Assembly.GetManifestResourceStream("Fences.tsv")!;
        using var reader = new StreamReader(stream);
        var fences = new Dictionary<string, Fence>();
        while (reader.ReadLine() is { } line)
        {
            var part = line.Split('\t');
            var flights = new Dictionary<(Pace, int, int), Flight>();
            for (var pace = Pace.Walk; pace <= Pace.Gallop; pace++)
            {
                var text = part[6 + pace - Pace.Walk];
                if (text != "-")
                    AddFlights(flights, pace, text);
            }
            fences[part[0]] = new Fence(part[0], part[1] == "solid", Metres(part[2]), Metres(part[3]), Metres(part[4]), Metres(part[5]), flights);
        }
        return fences;
    }

    /// <summary>Reads jumps such as "90x4:fall,120x6:-23:6:fall".</summary>
    private static void AddFlights(Dictionary<(Pace, int, int), Flight> flights, Pace pace, string text)
    {
        foreach (var jump in text.Split(','))
        {
            var part = jump.Split(':');
            var size = part[0].Split('x');
            JumpWindow? window = part.Length > 2 ? new JumpWindow(Whole(part[1]) / 100f, Whole(part[2]) / 100f) : null;
            flights[(pace, Whole(size[0]), Whole(size[1]))] = new Flight(window, part[^1] == "fall");
        }
    }

    private static int Whole(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static float Metres(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
