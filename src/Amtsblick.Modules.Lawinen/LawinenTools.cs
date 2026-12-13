using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Amtsblick.Modules.Lawinen;

[McpServerToolType]
public sealed class LawinenTools(LawinenAuskunft auskunft)
{
    [McpServerTool(Name = "lawinenlage", Title = "Lawinenlage", ReadOnly = true, Destructive = false, OpenWorld = true)]
    [Description("""
        Lawinenbericht der Lawinenwarndienste Tirol und Kärnten für eine Gemeinde, eine Koordinate oder eine
        Lawinenregion: Gefahrenstufe nach Höhenlage und Tageszeit, Lawinenprobleme mit Höhe und Expositionen,
        Tendenz sowie die Texte des Berichts unverändert, dazu der Link zum Originalbericht. Liegt eine Gemeinde
        in mehreren Regionen, kommen alle mit geschätztem Flächenanteil. Andere Bundesländer sind nicht
        abgedeckt. Berichte erscheinen in der Saison täglich um 17 Uhr für den Folgetag; ältere Tage aus dem
        Archiv. Kein amtlicher Lawinenbericht.
        Beispielfragen: "Wie ist die Lawinengefahr in Sölden?" · "Lawinenlage in Heiligenblut morgen?" ·
        "Welche Lawinenprobleme gab es am 2026-12-10 in den Stubaier Alpen?"
        Die Antwort endet mit dem Quellenvermerk des Datengebers samt Lizenz (CC BY 4.0) und Lizenzlink.
        """)]
    public async Task<string> Lawinenlage(
        [Description("Gemeindename, optional \"Name, Bundesland\"; oder fünfstellige GKZ; oder Koordinate \"Breite, Länge\"; oder Name einer Lawinenregion, z. B. \"Stubaier Alpen Mitte\".")]
        string ort,
        [Description("Optional: \"heute\", \"morgen\", \"gestern\" oder Datum JJJJ-MM-TT. Ohne Angabe der aktuell gültige Bericht.")]
        string? datum = null,
        CancellationToken ct = default) =>
        (await auskunft.LageAsync(ort, datum, ct)).AlsJson();
}
