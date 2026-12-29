using System.Globalization;

namespace RidingPrompts;

/// <summary>
/// The mod's own words, in English and German. The names of keys, paces and actions come from the
/// game, which has them in all of its languages.
/// </summary>
internal static class Texts
{
    public static string Now => In("Now!", "Jetzt!");
    public static string Presses(int presses) => In($"press {presses}x", $"{presses}x drücken");
    public static string KeepPace => In("Keep the pace", "Tempo halten");
    public static string WantsFaster => In("the horse wants to speed up", "das Pferd will schneller werden");
    public static string WantsSlower => In("the horse wants to slow down", "das Pferd will langsamer werden");
    public static string MakeRoom => In("make room for the jump", "Platz für den Anlauf");
    public static string TooClose => In("too close", "zu nah dran");
    public static string StopBeforeWorried => In("before it gets worried", "bevor es Angst bekommt");
    public static string ForScare => In("something scary ahead", "gleich wird es unheimlich");
    public static string CalmItDown => In("it is getting too stressed", "es ist zu gestresst");
    public static string Wait => In("Wait", "Warte");
    public static string WaitFor(int seconds) => In($"Wait {seconds} s", $"Warte {seconds} s");
    public static string Balks => In("your horse has stopped", "dein Pferd ist stehen geblieben");
    public static string Rests => In("your horse needs a rest", "dein Pferd braucht eine Pause");
    public static string CalmsDown => In("your horse is calming down", "dein Pferd beruhigt sich");
    public static string WalkPast => In("walk past the scary thing", "langsam am Unheimlichen vorbei");
    public static string SaveStrength => In("save strength", "Kraft sparen");
    public static string SaveTime => In("save time", "Zeit sparen");
    public static string RestBeforeJump => In("rest before the jump", "vor dem Sprung ausruhen");
    public static string ForJump => In("for the next jump", "für den nächsten Sprung");
    public static string ForGate => In("for the gate", "für das Tor");
    public static string EasierPath => In("the other path is easier", "der andere Weg ist leichter");
    public static string FasterPath => In("the other path is faster", "der andere Weg ist schneller");

    public static string FinishUnlikely => In("Finish unlikely", "Ziel kaum erreichbar");
    public static string TooWeak => In("too little strength", "zu wenig Kraft");
    public static string TooWild => In("too much energy, exercise it first", "zu viel Energie, erst bewegen");
    public static string TooScared => In("scared on the way", "erschrickt unterwegs");
    public static string LateAtFinish(int seconds) => In($"{seconds} s late at the finish", $"{seconds} s zu spät im Ziel");
    public static string OverTimeLimit => In("over the time limit", "über dem Zeitlimit");
    public static string Overworked => In("overworked", "überanstrengt");
    public static string LowConfidence => In("low confidence", "wenig Vertrauen");
    public static string HardJumps => In("difficult jumps", "schwierige Sprünge");
    public static string Risky => In("risky", "riskant");
    public static string Tight => In("tight", "knapp");

    public static string FinishChance(int percent) => In($"Finish chance: {percent}%", $"Chance aufs Ziel: {percent} %");

    public static string UsualTime(string time, string limit) => In($"Expected time: {time} of {limit}", $"Erwartete Zeit: {time} von {limit}");

    public static string StrengthToFinish(int strength) => In($"Would work with a strength of about {strength}", $"Würde mit etwa {strength} Kraft klappen");

    public static string LikelyMistakes(int mistakes) => mistakes == 1
            ? In("About 1 mistake likely", "Etwa 1 Fehler wahrscheinlich")
            : In($"About {mistakes} mistakes likely", $"Etwa {mistakes} Fehler wahrscheinlich");

    public static string StrengthForHighJumps(int strength) => In($"High jumps need a strength of {strength}", $"Hohe Sprünge brauchen {strength} Kraft");
    public static string MoreConfidence => In("More confidence would help near scary things", "Mehr Vertrauen würde bei Unheimlichem helfen");

    public static string HighJumps(int jumps) => jumps == 1
            ? In("1 jump too high", "1 Sprung zu hoch")
            : In($"{jumps} jumps too high", $"{jumps} Sprünge zu hoch");

    public static string Mistake(int jump, string reason) => In($"Jump {jump}: {reason}", $"Sprung {jump}: {reason}");
    public static string MoreMistakes(int more) => In($"and {more} more", $"und {more} weitere");
    public static string CleanJumps(int clean, int jumps) => In($"{clean} of {jumps} jumps clean", $"{clean} von {jumps} Sprüngen fehlerfrei");
    public static string Late(float seconds) => In($"{Seconds(seconds)} s too late", $"{Seconds(seconds)} s zu spät");
    public static string Early(float seconds) => In($"{Seconds(seconds)} s too early", $"{Seconds(seconds)} s zu früh");
    public static string TooWeakForJump(int strength, int needed) =>
        In($"too little strength ({strength}, needs {needed})", $"zu wenig Kraft ({strength}, braucht {needed})");
    public static string BetterPace(string pace) => In($"{pace} is better", $"besser im {pace}");
    public static string KeyNotPressed => In("jump key not pressed in time", "Sprungtaste nicht rechtzeitig gedrückt");
    public static string ReasonUnclear => In("reason unclear", "Grund unklar");

    public static string AllJumpsOnTime(int jumps) => In($"All {jumps} jumps well timed", $"Alle {jumps} Sprünge gut getimt");

    public static string JumpsTooLate(int late, int jumps) => In($"{late} of {jumps} jumps too late", $"{late} von {jumps} Sprüngen zu spät");

    public static string JumpsTooEarly(int early, int jumps) => In($"{early} of {jumps} jumps too early", $"{early} von {jumps} Sprüngen zu früh");

    public static string HelpChanged(HelpLevel level) =>
        level switch
        {
            HelpLevel.Full => In("Riding help: full", "Reithilfe: alles"),
            HelpLevel.JumpsOnly => In("Riding help: jumps only", "Reithilfe: nur Sprünge"),
            _ => In("Riding help: off", "Reithilfe: aus"),
        };

    public static string SettingJumps => In("Show when to jump", "Zeigen, wann du springen sollst");
    public static string SettingPace => In("Show when to change pace", "Zeigen, wann du das Tempo ändern sollst");
    public static string SettingPaceWarnings => In("Warn when the horse changes pace by itself", "Warnen, wenn das Pferd selbst das Tempo ändert");
    public static string SettingScaryThings => In("Help with scary things", "Bei unheimlichen Dingen helfen");
    public static string SettingPaths => In("Show the better path at a fork", "An Gabelungen den besseren Weg zeigen");
    public static string SettingPraise => In("Show when praise raises confidence", "Zeigen, wann Lob das Vertrauen stärkt");
    public static string SettingComingUp => In("Show the jumps ahead at the top", "Kommende Sprünge oben anzeigen");
    public static string SettingForecast => In("Show the finish chance", "Chance aufs Ziel anzeigen");
    public static string SettingLessons => In("Help with riding lessons", "Bei Reitstunden helfen");
    public static string SettingRideLog => In("Save a log of each ride on this computer", "Jeden Ritt auf diesem Computer aufzeichnen");

    private static string Seconds(float seconds)
    {
        var text = seconds.ToString("0.00", CultureInfo.InvariantCulture);
        return In(text, text.Replace('.', ','));
    }

    private static string In(string english, string german) => DataManager.i.settings.language == "DE" ? german : english;
}
