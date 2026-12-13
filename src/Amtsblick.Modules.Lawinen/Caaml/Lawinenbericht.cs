using System.Text.Json;
using System.Text.RegularExpressions;
using Amtsblick.Core;

namespace Amtsblick.Modules.Lawinen.Caaml;

/// <summary>Gefahrenstufe für einen Höhenbereich und eine Tageszeit; Werte als Codes laut CAAML v6.</summary>
/// <param name="Wert">low, moderate, considerable, high, very_high, no_snow oder no_rating.</param>
/// <param name="Untergrenze">"treeline" oder Meter als Text; null, wenn der Bereich nach unten offen ist.</param>
/// <param name="Zeitraum">all_day, earlier oder later.</param>
public sealed record Gefahrenstufe(string Wert, string? Untergrenze, string? Obergrenze, string Zeitraum);

public sealed record Lawinenproblem(
    string Typ,
    string? Untergrenze,
    string? Obergrenze,
    IReadOnlyList<string> Expositionen,
    string Zeitraum,
    string? Gefahrenstufe,
    int? Lawinengroesse,
    string? Haeufigkeit,
    string? Stabilitaet,
    string? Kommentar);

public sealed record BerichtsRegion(string Id, string Name);

/// <summary>
/// Ein Lawinenbericht (CAAML v6 "bulletin") für eine Gruppe von Mikroregionen. Die Texte sind die
/// des Warndienstes; nur HTML-Zeilenumbrüche sind in Zeilenumbrüche umgesetzt.
/// </summary>
public sealed record Lawinenbericht(
    string Id,
    DateTimeOffset Veroeffentlicht,
    DateTimeOffset GueltigAb,
    DateTimeOffset GueltigBis,
    bool Unplanmaessig,
    IReadOnlyList<BerichtsRegion> Regionen,
    IReadOnlyList<Gefahrenstufe> Gefahrenstufen,
    IReadOnlyList<Lawinenproblem> Probleme,
    string? Kernaussage,
    string? Gefahrenbeschreibung,
    string? Schneedecke,
    string? Wetter,
    string? Tendenz,
    string? Tendenztyp)
{
    /// <summary>Der Tag, für den der Bericht gilt: das Ende der Gültigkeit in Ortszeit (Berichte laufen 17 bis 17 Uhr).</summary>
    public DateOnly Tag => DateOnly.FromDateTime(Zeit.Lokal(GueltigBis).AddMinutes(-1).DateTime);

    public bool Gilt(string regionId) => Regionen.Any(r => r.Id == regionId);
}

public static partial class LawinenberichtParser
{
    /// <summary>Liest eine CAAML-v6-Datei im JSON-Format (Wurzelobjekt mit "bulletins").</summary>
    public static IReadOnlyList<Lawinenbericht> Lies(JsonElement wurzel)
    {
        if (!wurzel.TryGetProperty("bulletins", out var berichte) || berichte.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("CAAML-Datei ohne \"bulletins\".");
        }

        return berichte.EnumerateArray().Select(LiesBericht).ToList();
    }

    private static Lawinenbericht LiesBericht(JsonElement b)
    {
        var gueltig = b.GetProperty("validTime");
        var tendenz = b.TryGetProperty("tendency", out var t) && t.ValueKind == JsonValueKind.Array && t.GetArrayLength() > 0
            ? t[0]
            : (JsonElement?)null;

        return new Lawinenbericht(
            Text(b, "bulletinID") ?? "",
            b.GetProperty("publicationTime").GetDateTimeOffset(),
            gueltig.GetProperty("startTime").GetDateTimeOffset(),
            gueltig.GetProperty("endTime").GetDateTimeOffset(),
            b.TryGetProperty("unscheduled", out var u) && u.ValueKind == JsonValueKind.True,
            Liste(b, "regions").Select(r => new BerichtsRegion(Text(r, "regionID") ?? "", Text(r, "name") ?? "")).ToList(),
            Liste(b, "dangerRatings").Select(r => new Gefahrenstufe(
                Text(r, "mainValue") ?? "no_rating",
                Hoehe(r, "lowerBound"),
                Hoehe(r, "upperBound"),
                Text(r, "validTimePeriod") ?? "all_day")).ToList(),
            Liste(b, "avalancheProblems").Select(p => new Lawinenproblem(
                Text(p, "problemType") ?? "",
                Hoehe(p, "lowerBound"),
                Hoehe(p, "upperBound"),
                Liste(p, "aspects").Select(a => a.GetString() ?? "").Where(a => a.Length > 0).ToList(),
                Text(p, "validTimePeriod") ?? "all_day",
                Text(p, "dangerRatingValue"),
                p.TryGetProperty("avalancheSize", out var g) && g.ValueKind == JsonValueKind.Number ? g.GetInt32() : null,
                Text(p, "frequency"),
                Text(p, "snowpackStability"),
                Bereinige(Text(p, "comment")))).ToList(),
            Bereinige(Unter(b, "avalancheActivity", "highlights")),
            Bereinige(Unter(b, "avalancheActivity", "comment")),
            Bereinige(Unter(b, "snowpackStructure", "comment")),
            Bereinige(Unter(b, "weatherForecast", "comment")),
            Bereinige(tendenz is { } x ? Text(x, "highlights") ?? Text(x, "comment") : null),
            tendenz is { } y ? Text(y, "tendencyType") : null);
    }

    private static IEnumerable<JsonElement> Liste(JsonElement e, string name) =>
        e.TryGetProperty(name, out var liste) && liste.ValueKind == JsonValueKind.Array ? liste.EnumerateArray() : [];

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.String ? wert.GetString() : null;

    private static string? Unter(JsonElement e, string objekt, string name) =>
        e.TryGetProperty(objekt, out var o) && o.ValueKind == JsonValueKind.Object ? Text(o, name) : null;

    // Höhengrenzen kommen als Text ("2400", "treeline") oder als Zahl.
    private static string? Hoehe(JsonElement e, string grenze)
    {
        if (!e.TryGetProperty("elevation", out var hoehe) || hoehe.ValueKind != JsonValueKind.Object
            || !hoehe.TryGetProperty(grenze, out var wert))
        {
            return null;
        }

        return wert.ValueKind switch
        {
            JsonValueKind.String => wert.GetString(),
            JsonValueKind.Number => wert.GetRawText(),
            _ => null,
        };
    }

    /// <summary>Setzt HTML-Zeilenumbrüche in Zeilenumbrüche um; der Wortlaut bleibt unverändert.</summary>
    public static string? Bereinige(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var ohneUmbrueche = Zeilenumbruch().Replace(text, "\n");
        return LeerraumUmZeilen().Replace(ohneUmbrueche, "\n").Trim();
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Zeilenumbruch();

    [GeneratedRegex(@"[ \t]*\n[ \t]*")]
    private static partial Regex LeerraumUmZeilen();
}
