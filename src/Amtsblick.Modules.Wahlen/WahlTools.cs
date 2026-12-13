using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Amtsblick.Modules.Wahlen;

[McpServerToolType]
public sealed class WahlTools(WahlAuskunft auskunft)
{
    [McpServerTool(Name = "wahlergebnis", Title = "Wahlergebnis", ReadOnly = true, Destructive = false, OpenWorld = true)]
    [Description("""
        Ergebnis der Nationalratswahl 2024 oder 2019 in einer Gemeinde laut Open-Data-Datensatz des BMI:
        Stimmen und Anteile je Partei, zum Vergleich die Anteile im Bundesland, in Österreich und bei der
        vorigen Wahl in derselben Gemeinde. Bei Statutarstädten, Wiener Bezirken und Wien sind die
        Wahlkarten enthalten; sonst sind im Bezirk ausgezählte Wahlkarten keiner Gemeinde zugeordnet und
        werden gesondert genannt. EU-Wahlen, Bundespräsidenten-, Landtags- und Gemeinderatswahlen sind
        nicht enthalten.
        Beispielfragen: "Wie hat Sölden bei der Nationalratswahl gewählt?" · "Wahlergebnis 2019 in Graz?" ·
        "Wie stark war die FPÖ 2024 in Wien-Favoriten?"
        Die Antwort endet mit dem Quellenvermerk des Datengebers samt Lizenz (CC BY 4.0) und Lizenzlink.
        """)]
    public string Wahlergebnis(
        [Description("Gemeindename, optional \"Name, Bundesland\"; oder fünfstellige GKZ; oder Koordinate \"Breite, Länge\".")]
        string ort,
        [Description("Optional: \"2024\" oder \"2019\" (Nationalratswahl). Ohne Angabe die Nationalratswahl 2024.")]
        string? wahl = null) =>
        auskunft.Ergebnis(ort, wahl).AlsJson();
}
