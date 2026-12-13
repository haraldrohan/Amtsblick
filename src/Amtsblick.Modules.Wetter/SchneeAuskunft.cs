using System.Globalization;
using Amtsblick.Core;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;
using Amtsblick.Modules.Wetter.GeoSphere;

namespace Amtsblick.Modules.Wetter;

/// <summary>Tool <c>schneelage</c>: Modellwert am Ort und Messungen der nächsten Stationen.</summary>
public sealed class SchneeAuskunft(OrtResolver orte, SchneeDienst dienst, StatistikAustriaQuelle statistik) : IQuellenAnbieter
{
    public const string Hinweis = "Keine Aussage über Lawinengefahr oder die Befahrbarkeit von Pisten, Loipen und Wegen.";

    public const string Schwankungshinweis =
        "Schneehöhen schwanken auf kurze Distanz und mit der Seehöhe stark. Der Modellwert gilt für die 1-km-Rasterzelle "
        + "des Gemeindemittelpunkts bzw. der Koordinate, ein Messwert nur für den Messpunkt der Station.";

    public const string Messarthinweis =
        "Handmessung und automatischer Schneepegel messen an verschiedenen Stellen und können deutlich voneinander abweichen. "
        + "Stationswerte werden von GeoSphere geprüft und können sich nachträglich ändern.";

    /// <summary>Umkreis, in dem Stationen gesucht werden.</summary>
    public const double RadiusKm = 30;

    /// <summary>So viele nächstgelegene Stationen werden abgefragt; viele messen keinen Schnee.</summary>
    public const int Kandidaten = 8;

    /// <summary>So viele Stationen mit Schneemessung kommen in die Antwort.</summary>
    public const int MaxStationen = 3;

    public IEnumerable<Quellenvermerk> Quellen() =>
        new[] { Ressource.Schneemodell, Ressource.Klimastationen }
            .Select(r => WetterAuskunft.Vermerk(r, null) with { LetzterAbruf = Zeit.Iso(dienst.LetzterAbruf(r)) });

    public async Task<Teilantwort> SchneelageAsync(string ort, CancellationToken ct = default)
    {
        var aufloesung = orte.Loese(ort);
        if (!aufloesung.Eindeutig)
        {
            return Teilantwort.OrtUnklar(aufloesung, statistik.Vermerk, Hinweis);
        }

        var gemeinde = aufloesung.Gemeinde!;
        var punkt = aufloesung.Punkt;
        var istKoordinate = aufloesung.Treffer.FirstOrDefault()?.Art == TrefferArt.Koordinate;
        var bezeichnung = istKoordinate
            ? string.Create(CultureInfo.InvariantCulture, $"Punkt {punkt.Lat:0.0###}, {punkt.Lon:0.0###} (Gemeinde {gemeinde.Name})")
            : $"{gemeinde.Name} ({gemeinde.Bundesland})";

        var modellAbruf = dienst.ModellAsync(punkt, ct);
        var stationenAbruf = dienst.StationenAsync(ct);
        var modell = await modellAbruf;
        var stationen = await stationenAbruf;

        var hinweise = new List<string>();
        if (aufloesung.Hinweis is not null)
        {
            hinweise.Add(aufloesung.Hinweis);
        }

        var kandidaten = (stationen.Wert ?? [])
            .Select(s => (Station: s, Km: punkt.EntfernungKm(s.Lage)))
            .Where(s => s.Km <= RadiusKm)
            .OrderBy(s => s.Km)
            .Take(Kandidaten)
            .ToList();
        var messungen = kandidaten.Count == 0
            ? null
            : await dienst.MessungenAsync(kandidaten.Select(k => k.Station.Id).ToList(), ct);

        var gemessen = kandidaten
            .Select(k => (k.Station, k.Km, Tag: messungen?.Wert?.GetValueOrDefault(k.Station.Id)?.LastOrDefault(t => t.HatWert)))
            .Where(k => k.Tag is not null)
            .Take(MaxStationen)
            .ToList();

        var modellTag = modell.Wert?.Tage.LastOrDefault(t => t.HoeheCm is not null);
        var teile = new List<string>();
        if (modellTag is not null)
        {
            teile.Add($"Schneehöhe laut Modell SNOWGRID am {(istKoordinate ? "Punkt" : "Gemeindemittelpunkt")} "
                + $"{Schneetext(modellTag.HoeheCm)} ({modellTag.Tag:dd.MM.})");
        }
        else
        {
            teile.Add($"Modellwert derzeit nicht verfügbar{Grund(modell.Fehler)}");
        }

        if (gemessen.Count > 0)
        {
            teile.Add("gemessen: " + string.Join("; ", gemessen.Select(g =>
                $"{g.Station.Name} ({Hoehe(g.Station.Seehoehe)}{g.Km:0} km) {Messtext(g.Tag!)} am {g.Tag!.Tag:dd.MM.}")));
        }
        else if (stationen.Wert is null || (kandidaten.Count > 0 && messungen?.Wert is null))
        {
            teile.Add($"Stationsmessungen derzeit nicht verfügbar{Grund(messungen?.Fehler ?? stationen.Fehler)}");
        }
        else
        {
            teile.Add($"keine Station im Umkreis von {RadiusKm:0} km meldet eine Schneehöhe");
        }

        foreach (var stand in new[] { (modell.Veraltet, modell.Abgerufen), (messungen?.Veraltet ?? false, messungen?.Abgerufen) })
        {
            if (stand.Item1 && stand.Item2 is { } abgerufen)
            {
                hinweise.Add($"Veraltet: GeoSphere derzeit nicht abrufbar; es gilt der Stand vom {Zeit.Kurz(abgerufen)}.");
            }
        }

        hinweise.Add(Schwankungshinweis);
        if (gemessen.Count > 0)
        {
            hinweise.Add(Messarthinweis);
        }

        hinweise.Add(Hinweis);

        List<Quellenvermerk> quellen = [WetterAuskunft.Vermerk(Ressource.Schneemodell, null) with { Stand = modellTag?.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }];
        if (kandidaten.Count > 0)
        {
            quellen.Add(WetterAuskunft.Vermerk(Ressource.Klimastationen, null) with
            {
                Stand = gemessen.Count == 0 ? null : gemessen.Max(g => g.Tag!.Tag).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
        }

        return new Teilantwort(
            $"{bezeichnung}: {string.Join("; ", teile).TrimEnd('.')}.",
            new
            {
                Ort = new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland, Punkt = punkt.Gerundet(4).ToString() },
                Modell = modell.Wert is null ? null : new
                {
                    Gitterpunkt = modell.Wert.Gitterpunkt.Gerundet(4).ToString(),
                    Tag = modellTag?.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    SchneehoeheCm = modellTag?.HoeheCm,
                    WasserwertMm = modellTag?.WasserwertMm,
                    Verlauf = modell.Wert.Tage.Where(t => t.HoeheCm is not null).Select(t => new
                    {
                        Tag = t.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        SchneehoeheCm = t.HoeheCm,
                    }).ToList(),
                },
                Stationen = gemessen.Select(g => new
                {
                    g.Station.Name,
                    g.Station.Id,
                    SeehoeheM = g.Station.Seehoehe is { } h ? Math.Round(h) : (double?)null,
                    EntfernungKm = Math.Round(g.Km, 1),
                    Tag = g.Tag!.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    HandmessungCm = g.Tag.Handmessung,
                    SchneepegelCm = g.Tag.Schneepegel,
                    NeuschneeCm = g.Tag.Neuschnee,
                }).ToList(),
                Messzeit = "Stationswerte zum Termin 06 UTC (7 Uhr MEZ); Modellwerte als Tageswert",
            },
            quellen,
            hinweise);
    }

    private static string Schneetext(double? cm) => cm switch
    {
        null => "unbekannt",
        0 => "kein Schnee",
        _ => $"{cm:0} cm",
    };

    /// <summary>Handmessung bevorzugt, sonst Schneepegel; jeweils mit Messart.</summary>
    private static string Messtext(SchneemessungTag tag) => tag.Handmessung is { } hand
        ? $"{Schneetext(hand)} (Handmessung{(tag.Neuschnee is > 0 ? $", davon {tag.Neuschnee:0} cm Neuschnee" : "")})"
        : $"{Schneetext(tag.Schneepegel)} (Schneepegel)";

    private static string Hoehe(double? seehoehe) => seehoehe is { } h ? $"{h:0} m, " : "";

    private static string Grund(string? fehler) => fehler is null ? "" : $" ({fehler})";
}
