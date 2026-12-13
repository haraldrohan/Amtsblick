using System.Globalization;
using System.Text.Json;
using Amtsblick.Core.Ort;

namespace Amtsblick.Modules.Wetter.GeoSphere;

/// <summary>Messstation des Datensatzes klima-v2-1d; nur Hauptreihen (ohne Teilreihen einer zusammengesetzten Station).</summary>
public sealed record Messstation(string Id, string Name, string Bundesland, Koordinate Lage, double? Seehoehe);

/// <summary>Modellwert SNOWGRID für einen Tag, Schneehöhe in cm, Wasserwert in mm (kg/m²).</summary>
public sealed record SchneemodellTag(DateOnly Tag, double? HoeheCm, double? WasserwertMm);

public sealed record Schneemodell(Koordinate Gitterpunkt, IReadOnlyList<SchneemodellTag> Tage);

/// <summary>
/// Schneemessung einer Station zum Termin 06 UTC, in cm. 0 bedeutet „kein Schnee“ (in den Quelldaten -1).
/// </summary>
public sealed record SchneemessungTag(DateOnly Tag, double? Schneepegel, double? Handmessung, double? Neuschnee)
{
    public bool HatWert => Schneepegel is not null || Handmessung is not null;
}

public static class SchneeParser
{
    public static Schneemodell LiesModell(JsonElement wurzel)
    {
        var tage = Tage(wurzel);
        var feature = wurzel.GetProperty("features")[0];
        var koordinaten = feature.GetProperty("geometry").GetProperty("coordinates");
        var parameter = feature.GetProperty("properties").GetProperty("parameters");
        var hoehe = Werte(parameter, "snow_depth");
        var wasser = Werte(parameter, "swe_tot");
        return new Schneemodell(
            new Koordinate(koordinaten[1].GetDouble(), koordinaten[0].GetDouble()),
            tage.Select((t, i) => new SchneemodellTag(
                t,
                hoehe.ElementAtOrDefault(i) is { } m ? Math.Round(m * 100) : null,
                wasser.ElementAtOrDefault(i) is { } w ? Math.Round(w) : null)).ToList());
    }

    public static IReadOnlyList<Messstation> LiesStationen(JsonElement wurzel) =>
        wurzel.GetProperty("stations").EnumerateArray()
            .Where(s => s.TryGetProperty("is_active", out var aktiv) && aktiv.ValueKind == JsonValueKind.True)
            .Where(s => !s.TryGetProperty("group_id", out var gruppe) || gruppe.ValueKind == JsonValueKind.Null)
            .Select(s => new Messstation(
                Text(s.GetProperty("id")),
                s.GetProperty("name").GetString() ?? "",
                s.TryGetProperty("state", out var land) ? land.GetString() ?? "" : "",
                new Koordinate(s.GetProperty("lat").GetDouble(), s.GetProperty("lon").GetDouble()),
                s.TryGetProperty("altitude", out var hoehe) && hoehe.ValueKind == JsonValueKind.Number ? hoehe.GetDouble() : null))
            .ToList();

    /// <summary>Messungen je Station-ID. Die Koordinaten der Antwort werden nicht gelesen; die Lage kommt aus den Metadaten.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<SchneemessungTag>> LiesMessungen(JsonElement wurzel)
    {
        var tage = Tage(wurzel);
        var ergebnis = new Dictionary<string, IReadOnlyList<SchneemessungTag>>();
        foreach (var feature in wurzel.GetProperty("features").EnumerateArray())
        {
            var eigenschaften = feature.GetProperty("properties");
            var parameter = eigenschaften.GetProperty("parameters");
            var pegel = Werte(parameter, "sh");
            var hand = Werte(parameter, "sh_manu");
            var neu = Werte(parameter, "shneu_manu");
            ergebnis[Text(eigenschaften.GetProperty("station"))] = tage
                .Select((t, i) => new SchneemessungTag(
                    t, KeinSchnee(pegel.ElementAtOrDefault(i)), KeinSchnee(hand.ElementAtOrDefault(i)), KeinSchnee(neu.ElementAtOrDefault(i))))
                .ToList();
        }

        return ergebnis;
    }

    // -1 steht laut Metadaten für „kein Schnee“.
    private static double? KeinSchnee(double? wert) => wert is < 0 ? 0 : wert;

    private static List<DateOnly> Tage(JsonElement wurzel) =>
        wurzel.GetProperty("timestamps").EnumerateArray()
            .Select(t => DateOnly.FromDateTime(DateTimeOffset.Parse(t.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).UtcDateTime))
            .ToList();

    private static List<double?> Werte(JsonElement parameter, string name) =>
        parameter.TryGetProperty(name, out var reihe)
            ? reihe.GetProperty("data").EnumerateArray()
                .Select(w => w.ValueKind == JsonValueKind.Number ? w.GetDouble() : (double?)null)
                .ToList()
            : [];

    private static string Text(JsonElement element) =>
        element.ValueKind == JsonValueKind.Number ? element.GetRawText() : element.GetString() ?? "";
}
