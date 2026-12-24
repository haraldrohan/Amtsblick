using Amtsblick.Core.Ort;

namespace Amtsblick.Modules.Wetter.GeoSphere;

/// <summary>Datensatz der GeoSphere Dataset API mit den Parametern, die Amtsblick abruft.</summary>
/// <param name="Doi">DOI, die GeoSphere für den Datensatz vergibt, als URL.</param>
/// <param name="Bearbeitung">Was Amtsblick an den Daten dieses Datensatzes verändert (Angabe nach CC BY 4.0).</param>
public sealed partial record Ressource(
    string Id, string Pfad, IReadOnlyList<string> Parameter, TimeSpan Ttl, string Doi, string Bearbeitung)
{
    /// <summary>Stündliche Prognose, 61 h, neuer Lauf alle 3 h.</summary>
    public static Ressource Prognose { get; } = new(
        "nwp-v2-1h-1km",
        "timeseries/forecast/nwp-v2-1h-1km",
        ["2t", "tp", "rain", "sf", "snowlmt", "10u", "10v", "10fg", "tcc", "sund", "ssrd"],
        TimeSpan.FromHours(3),
        "https://doi.org/10.60669/rv80-9d61",
        "Einheiten umgerechnet (kg/m² in mm, m/s in km/h, s in min), Wind aus u/v berechnet, Globalstrahlung zur Einstrahlung in kWh/m² aufsummiert, je nach Tool zu Zeitblöcken und Tageswerten zusammengefasst");

    /// <summary>Nowcast in 15-Minuten-Schritten, 13 Schritte.</summary>
    public static Ressource Nowcast { get; } = new(
        "nowcast-v1-15min-1km",
        "timeseries/forecast/nowcast-v1-15min-1km",
        ["rr", "pt", "t2m", "ff", "fx"],
        TimeSpan.FromMinutes(15),
        "https://doi.org/10.60669/ahad-4y43",
        "Einheiten umgerechnet (kg/m² in mm, m/s in km/h), Werte gerundet");
}

public sealed partial record Ressource
{
    /// <summary>Schneehöhe und Wasserwert aus dem Modell SNOWGRID-CL, Tageswerte bis zum Vortag, 1-km-Raster.</summary>
    public static Ressource Schneemodell { get; } = new(
        "snowgrid_cl-v2-1d-1km",
        "timeseries/historical/snowgrid_cl-v2-1d-1km",
        ["snow_depth", "swe_tot"],
        TimeSpan.FromHours(3),
        "https://doi.org/10.60669/fsxx-6977",
        "Schneehöhe von m in cm umgerechnet und gerundet; Wert der Rasterzelle des Gemeindemittelpunkts bzw. der Koordinate");

    /// <summary>Tageswerte der Klimastationen; Schneehöhen zum Termin 06 UTC.</summary>
    public static Ressource Klimastationen { get; } = new(
        "klima-v2-1d",
        "station/historical/klima-v2-1d",
        ["sh", "sh_manu", "shneu_manu"],
        TimeSpan.FromHours(1),
        "https://doi.org/10.60669/gs6w-jd70",
        "Stationen nach Entfernung ausgewählt, Code -1 als „kein Schnee“ ausgegeben, Handmessung und Schneepegel getrennt ausgewiesen");
}

public sealed record Parameterreihe(string Name, string Einheit, IReadOnlyList<double?> Werte);

/// <summary>Punkt-Zeitreihe. Der Wert zum Zeitpunkt T gilt für das Intervall, das bei T endet.</summary>
public sealed record Zeitreihe(
    DateTimeOffset Referenzzeit,
    IReadOnlyList<DateTimeOffset> Zeitpunkte,
    Koordinate Gitterpunkt,
    IReadOnlyDictionary<string, Parameterreihe> Parameter)
{
    public double? Wert(string parameter, int index) =>
        Parameter.TryGetValue(parameter, out var reihe) && index < reihe.Werte.Count ? reihe.Werte[index] : null;
}

public sealed record ParameterInfo(string Name, string Beschreibung, string Einheit);

public sealed record Metadaten(
    string Titel,
    DateTimeOffset LetzterLauf,
    int Vorhersagelaenge,
    string Frequenz,
    IReadOnlyList<ParameterInfo> Parameter);
