using Amtsblick.Modules.Lawinen.Caaml;

namespace Amtsblick.Modules.Lawinen;

/// <summary>Deutsche Bezeichnungen der CAAML-Codes nach der Terminologie der EAWS.</summary>
public static class Begriffe
{
    /// <summary>Stufe 1 bis 5; 0 für "kein Schnee" und "keine Beurteilung".</summary>
    public static int Stufe(string wert) => wert switch
    {
        "low" => 1,
        "moderate" => 2,
        "considerable" => 3,
        "high" => 4,
        "very_high" => 5,
        _ => 0,
    };

    public static string Stufenname(string wert) => wert switch
    {
        "low" => "gering",
        "moderate" => "mäßig",
        "considerable" => "erheblich",
        "high" => "groß",
        "very_high" => "sehr groß",
        "no_snow" => "kein Schnee",
        _ => "keine Beurteilung",
    };

    /// <summary>"3 – erheblich" bzw. "kein Schnee".</summary>
    public static string StufeMitName(string wert) =>
        Stufe(wert) is var stufe and > 0 ? $"{stufe} – {Stufenname(wert)}" : Stufenname(wert);

    public static string Problem(string typ) => typ switch
    {
        "new_snow" => "Neuschnee",
        "wind_slab" => "Triebschnee",
        "persistent_weak_layers" => "Altschnee",
        "wet_snow" => "Nassschnee",
        "gliding_snow" => "Gleitschnee",
        "cornices" => "Wechten",
        "favourable_situation" => "günstige Situation",
        "no_distinct_avalanche_problem" => "kein ausgeprägtes Lawinenproblem",
        _ => typ,
    };

    public static string Exposition(string code) => code switch
    {
        "N" => "N",
        "NE" => "NO",
        "E" => "O",
        "SE" => "SO",
        "S" => "S",
        "SW" => "SW",
        "W" => "W",
        "NW" => "NW",
        _ => code,
    };

    public static string? Tageszeit(string zeitraum) => zeitraum switch
    {
        "earlier" => "vormittags",
        "later" => "nachmittags",
        _ => null,
    };

    public static string? Tendenz(string? typ) => typ switch
    {
        "decreasing" => "abnehmend",
        "steady" => "gleichbleibend",
        "increasing" => "zunehmend",
        _ => null,
    };

    public static string? Haeufigkeit(string? code) => code switch
    {
        "none" => "keine",
        "few" => "einzelne",
        "some" => "einige",
        "many" => "viele",
        _ => null,
    };

    public static string? Stabilitaet(string? code) => code switch
    {
        "good" => "gut",
        "fair" => "mittel",
        "poor" => "schlecht",
        "very_poor" => "sehr schlecht",
        _ => null,
    };

    /// <summary>"oberhalb der Waldgrenze", "unterhalb 2400 m", "2000 bis 2600 m", "zwischen Waldgrenze und 2600 m" oder null für alle Höhen.</summary>
    public static string? Hoehenbereich(string? untergrenze, string? obergrenze) => (untergrenze, obergrenze) switch
    {
        (null, null) => null,
        ({ } u, null) => $"oberhalb {Hoehe(u)}",
        (null, { } o) => $"unterhalb {Hoehe(o)}",
        ({ } u, { } o) when u != "treeline" && o != "treeline" => $"{u} bis {o} m",
        ({ } u, { } o) => $"zwischen {Grenze(u)} und {Grenze(o)}",
    };

    private static string Grenze(string grenze) => grenze == "treeline" ? "Waldgrenze" : $"{grenze} m";

    private static string Hoehe(string grenze) => grenze == "treeline" ? "der Waldgrenze" : $"{grenze} m";

    /// <summary>
    /// Kurzform aller Gefahrenstufen eines Berichts, höchste zuerst, z. B.
    /// "3 – erheblich oberhalb der Waldgrenze, 2 – mäßig unterhalb der Waldgrenze".
    /// </summary>
    public static string Stufentext(IEnumerable<Gefahrenstufe> stufen) =>
        string.Join(", ", stufen
            .OrderByDescending(s => Stufe(s.Wert))
            .Select(s =>
            {
                var teile = new[] { StufeMitName(s.Wert), Hoehenbereich(s.Untergrenze, s.Obergrenze), Tageszeit(s.Zeitraum) };
                return string.Join(" ", teile.Where(t => t is not null));
            })
            .Distinct());

    public static int HoechsteStufe(IEnumerable<Gefahrenstufe> stufen) =>
        stufen.Select(s => Stufe(s.Wert)).DefaultIfEmpty(0).Max();
}
