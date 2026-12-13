using System.Collections.Concurrent;
using System.Text.Json;
using Amtsblick.Core.Ort;

namespace Amtsblick.Modules.Lawinen;

/// <summary>Mikroregion der EAWS, für die ein Lawinenwarndienst seine Gefahrenstufe angibt.</summary>
public sealed record Lawinenregion(string Id, string Name, string Land, Flaeche Flaeche);

/// <summary>Anteil einer Lawinenregion an der Fläche einer Gemeinde (0 bis 1).</summary>
public sealed record Regionsanteil(Lawinenregion Region, double Anteil);

/// <summary>
/// Die derzeit gültigen EAWS-Mikroregionen der Länder, deren Lawinenberichte Amtsblick ausgibt.
/// Die Grenzen liegen fest im Modul (CC0 1.0, erzeugt mit <c>scripts/lawinenregionen.py</c>).
/// </summary>
public sealed class Lawinenregionen
{
    /// <summary>Bundesland → Regionscode der EAWS. Nur für diese Länder ist die Lizenz geklärt.</summary>
    public static IReadOnlyDictionary<string, string> Laender { get; } = new Dictionary<string, string>
    {
        ["Kärnten"] = "AT-02",
        ["Tirol"] = "AT-07",
    };

    // Rasterpunkte je Achse, mit denen die Anteile einer Gemeinde an den Regionen geschätzt werden.
    private const int Raster = 24;
    private const double MindestAnteil = 0.05;

    private static readonly Lazy<Lawinenregionen> EingebetteteDaten = new(LadeEingebettet);

    private readonly ConcurrentDictionary<string, IReadOnlyList<Regionsanteil>> _nachGemeinde = new();
    private readonly Dictionary<string, Lawinenregion> _nachId;

    public Lawinenregionen(IEnumerable<Lawinenregion> regionen, string stand)
    {
        Alle = regionen.ToList();
        Stand = stand;
        _nachId = Alle.ToDictionary(r => r.Id);
    }

    public static Lawinenregionen Eingebettet => EingebetteteDaten.Value;

    public IReadOnlyList<Lawinenregion> Alle { get; }

    /// <summary>Datum des Commits im EAWS-Repository, aus dem die Grenzen stammen.</summary>
    public string Stand { get; }

    public Lawinenregion? NachId(string id) => _nachId.GetValueOrDefault(id);

    public static string? Landcode(string bundesland) => Laender.GetValueOrDefault(bundesland);

    public Lawinenregion? An(Koordinate punkt) => Alle.FirstOrDefault(r => r.Flaeche.Enthaelt(punkt));

    /// <summary>
    /// Regionen, in denen eine Gemeinde liegt, mit geschätztem Flächenanteil, größter zuerst.
    /// Regionen unter 5 % entfallen, außer der Region des Gemeindemittelpunkts.
    /// </summary>
    public IReadOnlyList<Regionsanteil> Fuer(Gemeinde gemeinde) =>
        _nachGemeinde.GetOrAdd($"{gemeinde.Gkz}|{gemeinde.Mittelpunkt}", _ => Berechne(gemeinde));

    /// <summary>Regionen, deren Name die Eingabe enthält, z. B. "Stubaier Alpen" für alle Teilregionen.</summary>
    public IReadOnlyList<Lawinenregion> Suche(string? text)
    {
        var gesucht = Namensnormalisierung.Normalisiere(text);
        if (gesucht.Length < 3)
        {
            return [];
        }

        var genau = Alle.Where(r => Namensnormalisierung.Normalisiere(r.Name) == gesucht).ToList();
        return genau.Count > 0
            ? genau
            : Alle.Where(r => Namensnormalisierung.Normalisiere(r.Name).Contains(gesucht, StringComparison.Ordinal)).ToList();
    }

    private IReadOnlyList<Regionsanteil> Berechne(Gemeinde gemeinde)
    {
        var mitte = An(gemeinde.Mittelpunkt);
        if (gemeinde.Flaeche is not { } flaeche)
        {
            return mitte is null ? [] : [new Regionsanteil(mitte, 1)];
        }

        var kandidaten = Alle
            .Where(r => r.Flaeche.MaxLat >= flaeche.MinLat && r.Flaeche.MinLat <= flaeche.MaxLat
                     && r.Flaeche.MaxLon >= flaeche.MinLon && r.Flaeche.MinLon <= flaeche.MaxLon)
            .ToList();
        var zaehler = new Dictionary<Lawinenregion, int>();
        var innen = 0;
        for (var i = 0; i < Raster; i++)
        {
            for (var j = 0; j < Raster; j++)
            {
                var punkt = new Koordinate(
                    flaeche.MinLat + (i + 0.5) * (flaeche.MaxLat - flaeche.MinLat) / Raster,
                    flaeche.MinLon + (j + 0.5) * (flaeche.MaxLon - flaeche.MinLon) / Raster);
                if (!flaeche.Enthaelt(punkt))
                {
                    continue;
                }

                innen++;
                if (kandidaten.FirstOrDefault(r => r.Flaeche.Enthaelt(punkt)) is { } region)
                {
                    zaehler[region] = zaehler.GetValueOrDefault(region) + 1;
                }
            }
        }

        if (innen == 0)
        {
            return mitte is null ? [] : [new Regionsanteil(mitte, 1)];
        }

        // Die Region des Mittelpunkts bleibt, auch wenn kein Rasterpunkt in ihr liegt (schmaler Zipfel).
        if (mitte is not null && !zaehler.ContainsKey(mitte))
        {
            zaehler[mitte] = 0;
        }

        return zaehler
            .Select(z => new Regionsanteil(z.Key, Math.Max((double)z.Value / innen, z.Key == mitte ? 0.01 : 0)))
            .Where(a => a.Anteil >= MindestAnteil || a.Region == mitte)
            .OrderByDescending(a => a.Anteil)
            .ToList();
    }

    private static Lawinenregionen LadeEingebettet()
    {
        using var strom = typeof(Lawinenregionen).Assembly.GetManifestResourceStream("lawinenregionen.json")
            ?? throw new InvalidOperationException("Ressource lawinenregionen.json fehlt.");
        using var dokument = JsonDocument.Parse(strom);
        return Lies(dokument.RootElement);
    }

    /// <summary>Liest das Format von <c>scripts/lawinenregionen.py</c>.</summary>
    public static Lawinenregionen Lies(JsonElement wurzel)
    {
        var regionen = wurzel.GetProperty("regionen").EnumerateArray()
            .Select(r => new Lawinenregion(
                r.GetProperty("id").GetString()!,
                r.GetProperty("name").GetString()!,
                r.GetProperty("land").GetString()!,
                Flaeche.AusGeoJson(r.GetProperty("geometrie"))))
            .ToList();
        return new Lawinenregionen(regionen, wurzel.GetProperty("stand").GetString() ?? "");
    }
}
