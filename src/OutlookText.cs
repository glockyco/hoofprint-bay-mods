using UnityEngine;

namespace RidingPrompts;

/// <summary>What a horse is missing for a course.</summary>
/// <param name="Strength">The strength that would make a likely failure a likely success, or null.</param>
/// <param name="Confidence">It would do clearly better if it were not frightened.</param>
internal readonly record struct WhatHelps(int? Strength, bool Confidence);

/// <summary>Puts the outlook on a ride into words, in the same way in the lists, on the card and during the ride.</summary>
internal static class OutlookText
{
    private const string Warning = "#B5560B";
    private const string Bad = "#A31515";

    /// <summary>A time this close to the limit leaves no room for a mistake.</summary>
    private const float TightShare = 0.93f;

    /// <summary>One line for the lists: the chance and the main thing that speaks against it.</summary>
    public static string Line(in Outlook outlook)
    {
        var percent = Mathf.RoundToInt(outlook.FinishChance * 100f);
        var chance = percent < 5 ? Texts.FinishUnlikely : Texts.FinishChance(percent);
        var reason = outlook.Problem switch
        {
            RideProblem.TooWeak => $" ({Texts.TooWeak})",
            RideProblem.JumpsTooHigh => $" ({Texts.HighJumps(outlook.JumpsTooHigh)})",
            RideProblem.TooSlow => $" ({Texts.OverTimeLimit})",
            RideProblem.Overworked => $" ({Texts.Overworked})",
            RideProblem.TooWild => $" ({Texts.TooWild})",
            RideProblem.TooScared => $" ({Texts.TooScared})",
            RideProblem.LowConfidence => $" ({Texts.LowConfidence})",
            RideProblem.Mistakes => $" ({Texts.HardJumps})",
            _ => "",
        };
        var color =
            percent < 60 ? Bad
            : outlook.Problem == RideProblem.None ? null
            : Warning;
        return Paint(color, chance + reason);
    }

    /// <summary>What to expect before the start.</summary>
    public static string Card(in Outlook outlook, in WhatHelps whatHelps)
    {
        var card = Line(outlook);
        if (outlook.TimeLimit > 0f && !float.IsPositiveInfinity(outlook.Seconds))
            card += "\n" + Paint(TimeColor(outlook), Texts.UsualTime(Clock(outlook.Seconds), Clock(outlook.TimeLimit)));
        var mistakes = Mathf.RoundToInt(outlook.Mistakes);
        if (mistakes > 0)
            card += "\n" + Texts.LikelyMistakes(mistakes);
        if (outlook.StrengthForJumps > 0)
            card += "\n" + Texts.StrengthForHighJumps(outlook.StrengthForJumps);
        if (whatHelps.Strength is { } strength && strength != outlook.StrengthForJumps)
            card += "\n" + Texts.StrengthToFinish(strength);
        if (whatHelps.Confidence)
            card += "\n" + Texts.MoreConfidence;
        return card;
    }

    /// <summary>A few words during the ride, or nothing while all is well.</summary>
    public static string Status(in Outlook outlook)
    {
        if (outlook.FinishChance < 0.9f)
            return Paint(outlook.FinishChance < 0.6f ? Bad : Warning, Texts.Risky);
        if (outlook.TimeLimit <= 0f || TimeColor(outlook) is not { } color)
            return "";
        return Paint(color, color == Bad ? Texts.LateAtFinish(Mathf.CeilToInt(outlook.Seconds - outlook.TimeLimit)) : Texts.Tight);
    }

    private static string? TimeColor(in Outlook outlook) =>
        outlook.Seconds > outlook.TimeLimit ? Bad
        : outlook.Seconds > outlook.TimeLimit * TightShare ? Warning
        : null;

    /// <summary>Text without a color keeps the one of the game's own text around it.</summary>
    private static string Paint(string? color, string text) => color == null ? text : $"<color={color}>{text}</color>";

    private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
}
