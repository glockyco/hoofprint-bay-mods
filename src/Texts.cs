namespace GroomingHints;

/// <summary>The mod's own words, in English and German.</summary>
internal static class Texts
{
    public static string Tools(ToolHint hint) =>
        hint switch
        {
            ToolHint.Numbers => In("On the tools: spots left", "Auf dem Putzzeug: offene Stellen"),
            ToolHint.CheckMarks => In("On the tools: check marks only", "Auf dem Putzzeug: nur Haken"),
            _ => In("On the tools: nothing", "Auf dem Putzzeug: nichts"),
        };

    public static string Spots(SpotHint hint) =>
        hint switch
        {
            SpotHint.OnRequest => In($"Light up missed spots: hold {Plugin.SpotsKey.Value} or click the eye", $"Offene Stellen zeigen: {Plugin.SpotsKey.Value} halten oder Auge"),
            SpotHint.Always => In("Light up missed spots: always", "Offene Stellen zeigen: immer"),
            _ => In("Light up missed spots: never", "Offene Stellen zeigen: nie"),
        };

    public static string Grooming => In("Grooming", "Putzen");
    public static string GroomButton => In("Show on the Groom button if something is left", "Auf dem Putzen-Knopf zeigen, ob etwas fehlt");
    public static string Overview => In("Show grooming in the horse overview", "Putzen in der Pferdeübersicht zeigen");
    public static string Yard => In("Show a brush above horses that need grooming", "Bürste über ungeputzten Pferden zeigen");

    private static string In(string english, string german) => DataManager.i.settings.language == "DE" ? german : english;
}
