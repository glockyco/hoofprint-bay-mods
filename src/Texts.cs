namespace RidingPrompts;

/// <summary>
/// The mod's own words, in English and German. The names of keys, paces and actions come from the
/// game, which has them in all of its languages.
/// </summary>
internal static class Texts
{
    public static string KeepPace => In("keep the pace", "Tempo halten");
    public static string MakeRoom => In("make room for the jump", "Platz für den Anlauf");
    public static string TooClose => In("too close", "zu nah dran");
    public static string StopBeforeWorried => In("stop before it gets worried", "anhalten, bevor es Angst bekommt");
    public static string WalkPast => In("walk past it", "langsam vorbeigehen");
    public static string SaveStrength => In("save strength", "Kraft sparen");
    public static string SaveTime => In("save time", "Zeit sparen");
    public static string RestBeforeJump => In("rest before the jump", "vor dem Sprung ausruhen");
    public static string ForJump => In("for the jump", "für den Sprung");
    public static string ForGate => In("for the gate", "für das Tor");
    public static string EasierPath => In("the other path is easier", "der andere Weg ist leichter");
    public static string FasterPath => In("the other path is faster", "der andere Weg ist schneller");

    public static string Next(string steps) => In($"Next: {steps}", $"Gleich: {steps}");

    public static string FinishUnlikely => In("Finish unlikely", "Ziel kaum erreichbar");
    public static string TooWeak => In("too little strength", "zu wenig Kraft");
    public static string TooSlow => In("too slow", "zu langsam");
    public static string OverTimeLimit => In("over the time limit", "über dem Zeitlimit");
    public static string Overworked => In("overworked", "überanstrengt");
    public static string LowConfidence => In("low confidence", "wenig Vertrauen");
    public static string Risky => In("risky", "riskant");
    public static string Tight => In("tight", "knapp");
    public static string OnTrack => In("on track", "im Zeitplan");

    public static string FinishChance(int percent) => In($"Finish chance: {percent}%", $"Chance aufs Ziel: {percent} %");

    public static string BestTime(string best, string limit) => In($"Best time: {best} of {limit}", $"Bestzeit: {best} von {limit}");

    public static string HighJumps(int jumps) => jumps == 1
            ? In("1 jump too high", "1 Sprung zu hoch")
            : In($"{jumps} jumps too high", $"{jumps} Sprünge zu hoch");

    public static string AllJumpsOnTime(int jumps) => In($"All {jumps} jumps on time", $"Alle {jumps} Sprünge rechtzeitig");

    public static string JumpsTooLate(int late, int jumps) => In($"{late} of {jumps} jumps too late", $"{late} von {jumps} Sprüngen zu spät");

    public static string JumpsTooEarly(int early, int jumps) => In($"{early} of {jumps} jumps too early", $"{early} von {jumps} Sprüngen zu früh");

    public static string HelpChanged(HelpLevel level) =>
        level switch
        {
            HelpLevel.Full => In("Riding help: full", "Reithilfe: alles"),
            HelpLevel.JumpsOnly => In("Riding help: jumps only", "Reithilfe: nur Sprünge"),
            _ => In("Riding help: off", "Reithilfe: aus"),
        };

    private static string In(string english, string german) => DataManager.i.settings.language == "DE" ? german : english;
}
