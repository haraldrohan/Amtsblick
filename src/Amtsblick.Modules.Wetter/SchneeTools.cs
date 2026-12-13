using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Amtsblick.Modules.Wetter;

[McpServerToolType]
public sealed class SchneeTools(SchneeAuskunft auskunft)
{
    [McpServerTool(Name = "schneelage", Title = "Schneelage", ReadOnly = true, Destructive = false, OpenWorld = true)]
    [Description("""
        Schneehöhe für eine österreichische Gemeinde aus zwei Quellen der GeoSphere Austria: Modellwert SNOWGRID
        am Gemeindemittelpunkt (1-km-Raster, Tageswerte der letzten Woche, meist bis zum Vortag) und gemessene
        Schneehöhen der nächstgelegenen Klimastationen im Umkreis von 30 km mit Seehöhe, Entfernung und Messart
        (Handmessung mit Neuschnee, automatischer Schneepegel), gemessen um 7 Uhr. Keine Aussage über
        Lawinengefahr oder Pistenzustand.
        Beispielfragen: "Wie viel Schnee liegt in Sölden?" · "Liegt in Mariazell Schnee?" ·
        "Wie hoch ist der Schnee in St. Anton am Arlberg?"
        Die Antwort endet mit dem Quellenvermerk des Datengebers samt Lizenz (CC BY 4.0) und Lizenzlink.
        """)]
    public async Task<string> Schneelage(
        [Description("Gemeindename, optional \"Name, Bundesland\"; oder fünfstellige GKZ; oder Koordinate \"Breite, Länge\", z. B. \"47.05, 11.02\".")]
        string ort,
        CancellationToken ct = default) =>
        (await auskunft.SchneelageAsync(ort, ct)).AlsJson();
}
