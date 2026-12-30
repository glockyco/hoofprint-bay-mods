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

    public static string Spots => In("Light up missed spots", "Offene Stellen aufleuchten lassen");
    public static string Eye => In("Show the eye button that switches the lights", "Augen-Knopf zum Ein- und Ausschalten zeigen");

    public static string Grooming => In("Grooming", "Putzen");
    public static string GroomButton => In("Show on the Groom button if something is left", "Auf dem Putzen-Knopf zeigen, ob etwas fehlt");
    public static string Overview => In("Show grooming in the horse overview", "Putzen in der Pferdeübersicht zeigen");
    public static string Yard => In("Show a brush above horses that need grooming", "Bürste über ungeputzten Pferden zeigen");

    private static string In(string english, string german) => DataManager.i.settings.language == "DE" ? german : english;
}
