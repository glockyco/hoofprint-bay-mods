using System.Collections.Generic;

namespace RidingPrompts;

internal enum JumpProblem
{
    Unclear,
    TooEarly,
    TooLate,
    TooWeak,
    WrongPace,
    KeyNotPressed,
    LowConfidence,
}

/// <summary>What happened at one jump that went wrong.</summary>
/// <param name="Offset">Seconds after the take-off point. Negative when the key came early.</param>
/// <param name="Earliest">The earliest offset that works at this pace.</param>
/// <param name="Latest">The latest offset that works at this pace.</param>
/// <param name="ClearsNow">The horse can clear the jump at this pace and strength.</param>
/// <param name="ClearsWhenStrong">The horse could clear it at this pace with full strength.</param>
internal readonly record struct JumpAttempt(
    bool Refused,
    bool KeyPressed,
    float Offset,
    float Earliest,
    float Latest,
    bool ClearsNow,
    bool ClearsWhenStrong,
    bool Confident
)
{
    /// <summary>The first reason that explains the mistake. A jump the horse cannot clear fails at any timing.</summary>
    public JumpProblem Problem =>
        !ClearsNow ? (ClearsWhenStrong ? JumpProblem.TooWeak : JumpProblem.WrongPace)
        : Refused ? (!KeyPressed ? JumpProblem.KeyNotPressed : !Confident ? JumpProblem.LowConfidence : JumpProblem.Unclear)
        : Offset < Earliest ? JumpProblem.TooEarly
        : Offset > Latest ? JumpProblem.TooLate
        : JumpProblem.Unclear;
}

/// <summary>Collects the jumps that went wrong, one entry for each jump.</summary>
internal sealed class JumpMistakes
{
    private const int MostLines = 5;

    private readonly List<(int Jump, string Reason)> _mistakes = new();

    /// <returns>Whether the jump was not in the list yet.</returns>
    public bool Add(int jump, string reason)
    {
        if (_mistakes.Exists(mistake => mistake.Jump == jump))
            return false;
        _mistakes.Add((jump, reason));
        return true;
    }

    public int Count => _mistakes.Count;

    /// <summary>The first few mistakes in riding order, and how many there are beyond those.</summary>
    public (IReadOnlyList<(int Jump, string Reason)> Shown, int More) Summary()
    {
        var shown = _mistakes.Count <= MostLines ? _mistakes : _mistakes.GetRange(0, MostLines);
        return (shown, _mistakes.Count - shown.Count);
    }
}
