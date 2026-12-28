using UnityEngine;

namespace RidingPrompts;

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
        var chance = outlook.IsOutOfReach ? Texts.FinishUnlikely : Texts.FinishChance(percent);
        var reason = outlook.Problem switch
        {
            RideProblem.TooWeak => $" ({Texts.TooWeak})",
            RideProblem.JumpsTooHigh => $" ({Texts.HighJumps(outlook.JumpsTooHigh)})",
            RideProblem.TooSlow => $" ({Texts.OverTimeLimit})",
            RideProblem.Overworked => $" ({Texts.Overworked})",
            RideProblem.LowConfidence => $" ({Texts.LowConfidence})",
            _ => "",
        };
        var color =
            outlook.IsOutOfReach || percent < 60 ? Bad
            : outlook.Problem == RideProblem.None ? null
            : Warning;
        return Paint(color, chance + reason);
    }

    /// <summary>What to expect before the start.</summary>
    public static string Card(in Outlook outlook)
    {
        var card = Line(outlook);
        if (outlook.TimeLimit > 0f)
            card += "\n" + Paint(TimeColor(outlook), Texts.BestTime(Clock(outlook.FastestTime), Clock(outlook.TimeLimit)));
        return card;
    }

    /// <summary>One word during the ride.</summary>
    public static string Status(in Outlook outlook)
    {
        if (outlook.FinishChance < 0.9f)
            return Paint(outlook.FinishChance < 0.6f ? Bad : Warning, Texts.Risky);
        if (outlook.TimeLimit <= 0f)
            return "";
        var color = TimeColor(outlook);
        return Paint(color, color == Bad ? Texts.TooSlow : color == Warning ? Texts.Tight : Texts.OnTrack);
    }

    private static string? TimeColor(in Outlook outlook) =>
        outlook.FastestTime > outlook.TimeLimit ? Bad
        : outlook.FastestTime > outlook.TimeLimit * TightShare ? Warning
        : null;

    /// <summary>Text without a color keeps the one of the game's own text around it.</summary>
    private static string Paint(string? color, string text) => color == null ? text : $"<color={color}>{text}</color>";

    private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
}
