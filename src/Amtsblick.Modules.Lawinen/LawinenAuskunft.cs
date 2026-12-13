using System.Globalization;
using Amtsblick.Core;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;
using Amtsblick.Modules.Lawinen.Caaml;

namespace Amtsblick.Modules.Lawinen;

/// <summary>Baut die Antworten zu Lawinenberichten aus den Daten des <see cref="LawinenDienst"/>.</summary>
public sealed class LawinenAuskunft(
    LawinenDienst dienst,
    Lawinenregionen regionen,
    OrtResolver orte,
    StatistikAustriaQuelle statistik,
    TimeProvider zeit) : IQuellenAnbieter
{
    public const string Hinweis =
        "Kein amtlicher Lawinenbericht von Amtsblick. Maßgeblich ist der Lawinenbericht des zuständigen Lawinenwarndienstes.";

    public const string Regionshinweis =
        "Der Lawinenbericht beschreibt die Gefahr für Regionen; die Beurteilung einzelner Hänge vor Ort ersetzt er nicht.";

    /// <summary>Höchstzahl der Berichtsgruppen je Antwort (Vorgabe: höchstens 20 Datensätze).</summary>
    public int MaxBerichte { get; init; } = 20;

    /// <summary>Lawinenwarndienste mit Lawinenberichten, deren Lizenz nicht geklärt ist; für den Hinweis.</summary>
    private static readonly IReadOnlySet<string> LaenderOhneFreigabe = new HashSet<string>
    {
        "Vorarlberg", "Salzburg", "Steiermark", "Oberösterreich", "Niederösterreich",
    };

    /// <summary>Quellenangabe laut Open-Data-Seite von lawinen.report, je Land.</summary>
    public static string Warndienst(string bundesland) => bundesland switch
    {
        "Tirol" => "Lawinenwarndienst des Landes Tirol",
        "Kärnten" => "Lawinenwarndienst Kärnten, Amt der Kärntner Landesregierung",
        _ => $"Lawinenwarndienst {bundesland}",
    };

    public static Quellenvermerk Vermerk(string bundesland, DateTimeOffset? abgerufen) => new(
        Quelle: Warndienst(bundesland),
        Lizenz: Quellenvermerk.CcBy40,
        LizenzLink: Quellenvermerk.CcBy40Link,
        Vermerk: Warndienst(bundesland),
        Link: "https://lawinen.report",
        Datensatz: $"Lawinenbericht CAAML v6 ({Lawinenregionen.Landcode(bundesland)})",
        Stand: Zeit.Iso(abgerufen),
        Bearbeitung: "Berichte nach Gemeinde, Koordinate oder Region ausgewählt; Gefahrenstufen, Lawinenprobleme, "
            + "Expositionen und Tageszeiten aus den Codes ins Deutsche übertragen; HTML-Zeilenumbrüche umgesetzt. "
            + "Die Texte des Berichts sind unverändert.")
    {
        BearbeitungKurz = "nach Ort ausgewählt, Codes übertragen, Texte unverändert",
    };

    public IEnumerable<Quellenvermerk> Quellen() =>
        Lawinenregionen.Laender.Select(l =>
        {
            var abgerufen = dienst.LetzterAbruf(l.Value);
            return Vermerk(l.Key, abgerufen) with { LetzterAbruf = Zeit.Iso(abgerufen) };
        });

    /// <summary>Tool <c>lawinenlage</c>.</summary>
    public async Task<Teilantwort> LageAsync(string ort, string? datum = null, CancellationToken ct = default)
    {
        var heute = DateOnly.FromDateTime(Zeit.Lokal(zeit.GetUtcNow()).DateTime);
        if (!LiesDatum(datum, heute, out var tag))
        {
            return new Teilantwort(
                $"Datum \"{datum}\" nicht verstanden. Möglich: leer für den aktuellen Bericht, \"heute\", \"morgen\", \"gestern\" oder ein Datum wie 2026-12-13.",
                null, [], [Hinweis]);
        }

        var aufloesung = orte.Loese(ort);
        if (aufloesung.Eindeutig)
        {
            var gemeinde = aufloesung.Gemeinde!;
            if (Lawinenregionen.Landcode(gemeinde.Bundesland) is null)
            {
                return NichtAbgedeckt(gemeinde, aufloesung.Hinweis);
            }

            var istKoordinate = aufloesung.Treffer.FirstOrDefault()?.Art == TrefferArt.Koordinate;
            var auswahl = istKoordinate && regionen.An(aufloesung.Punkt) is { } region
                ? [new Regionsanteil(region, 1)]
                : regionen.Fuer(gemeinde);
            if (auswahl.Count == 0)
            {
                return new Teilantwort(
                    $"{gemeinde.Name} ({gemeinde.Bundesland}) liegt in keiner Lawinenregion; der Lawinenbericht des "
                    + $"{Warndienst(gemeinde.Bundesland)} deckt dieses Gebiet nicht ab.",
                    new { Ort = new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland } },
                    [statistik.Vermerk],
                    aufloesung.Hinweis is null ? [Hinweis] : [aufloesung.Hinweis, Hinweis]);
            }

            var bezeichnung = istKoordinate
                ? string.Create(CultureInfo.InvariantCulture, $"Punkt {aufloesung.Punkt.Lat:0.0###}, {aufloesung.Punkt.Lon:0.0###} (Gemeinde {gemeinde.Name})")
                : gemeinde.Name;
            return await AntwortAsync(
                bezeichnung,
                new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland },
                auswahl,
                istKoordinate ? null : auswahl.Count > 1,
                tag,
                aufloesung.Hinweis,
                ct);
        }

        if (aufloesung.Treffer.Count == 0 && regionen.Suche(ort) is { Count: > 0 } gefunden)
        {
            var anzeige = gefunden.Count == 1 ? $"Region {gefunden[0].Name}" : $"{gefunden.Count} Regionen \"{ort}\"";
            return await AntwortAsync(
                anzeige,
                new { Suche = ort, Regionen = gefunden.Select(r => new { r.Id, r.Name, r.Land }).ToList() },
                gefunden.Select(r => new Regionsanteil(r, 1)).ToList(),
                null,
                tag,
                null,
                ct);
        }

        return Teilantwort.OrtUnklar(aufloesung, statistik.Vermerk, Hinweis);
    }

    /// <summary>
    /// Kurzangabe für <c>lage_am_ort</c>: höchste Gefahrenstufe des aktuellen Berichts in der Gemeinde.
    /// Null, wenn das Land nicht abgedeckt ist oder kein aktueller Bericht vorliegt (z. B. im Sommer).
    /// </summary>
    public async Task<Teilantwort?> KurzAsync(OrtAufloesung aufloesung, CancellationToken ct = default)
    {
        if (aufloesung.Gemeinde is not { } gemeinde || Lawinenregionen.Landcode(gemeinde.Bundesland) is not { } code)
        {
            return null;
        }

        var stand = await dienst.HoleAsync(code, null, ct);
        if (stand.Abgeschaltet)
        {
            return null;
        }

        var heute = DateOnly.FromDateTime(Zeit.Lokal(zeit.GetUtcNow()).DateTime);
        var aktuelle = stand.Berichte.Where(b => b.Tag >= heute).ToList();
        if (aktuelle.Count == 0)
        {
            return stand.Abgerufen is null && stand.Fehler is not null
                ? new Teilantwort($"Lawinenbericht derzeit nicht verfügbar.", null, [Vermerk(gemeinde.Bundesland, null)], [Hinweis])
                : null;
        }

        // Bei einer Koordinate wie in lawinenlage nur die Region an diesem Punkt.
        var istKoordinate = aufloesung.Treffer.FirstOrDefault()?.Art == TrefferArt.Koordinate;
        IReadOnlyList<Regionsanteil> auswahl = istKoordinate && regionen.An(aufloesung.Punkt) is { } regionAmPunkt
            ? [new Regionsanteil(regionAmPunkt, 1)]
            : regionen.Fuer(gemeinde);
        var zeilen = auswahl
            .Select(a => (a.Region, Bericht: aktuelle.FirstOrDefault(b => b.Gilt(a.Region.Id))))
            .Where(z => z.Bericht is not null)
            .ToList();
        if (zeilen.Count == 0)
        {
            return null;
        }

        var hoechste = zeilen.MaxBy(z => Begriffe.HoechsteStufe(z.Bericht!.Gefahrenstufen));
        var bericht = hoechste.Bericht!;
        var link = Link(bericht, hoechste.Region.Id);
        var zusammenfassung =
            $"Lawinengefahr {Begriffe.Stufentext(bericht.Gefahrenstufen)}"
            + (zeilen.Count > 1 ? $" (höchste Stufe in der Gemeinde, Region {hoechste.Region.Name})" : $" (Region {hoechste.Region.Name})")
            + $", Bericht für {bericht.Tag:dd.MM.}";

        return new Teilantwort(
            zusammenfassung,
            new
            {
                Warndienst = Warndienst(gemeinde.Bundesland),
                BerichtFuer = bericht.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Regionen = zeilen.Select(z => new
                {
                    z.Region.Id,
                    z.Region.Name,
                    HoechsteStufe = Begriffe.StufeMitName(z.Bericht!.Gefahrenstufen.MaxBy(s => Begriffe.Stufe(s.Wert))?.Wert ?? "no_rating"),
                    Gefahrenstufen = Begriffe.Stufentext(z.Bericht.Gefahrenstufen),
                    Lawinenprobleme = z.Bericht.Probleme.Select(p => Begriffe.Problem(p.Typ)).Distinct().ToList(),
                }).ToList(),
                Kernaussage = bericht.Kernaussage,
                Link = link,
            },
            [Vermerk(gemeinde.Bundesland, stand.Abgerufen)],
            [Aufbereitungshinweis(gemeinde.Bundesland, link), Hinweis]);
    }

    private async Task<Teilantwort> AntwortAsync(
        string bezeichnung,
        object ort,
        IReadOnlyList<Regionsanteil> auswahl,
        bool? mehrereRegionenEinerGemeinde,
        DateOnly? tag,
        string? ortshinweis,
        CancellationToken ct)
    {
        var heute = DateOnly.FromDateTime(Zeit.Lokal(zeit.GetUtcNow()).DateTime);
        var eintraege = new List<object>();
        var kurz = new List<string>();
        var einzeln = new List<string>();
        var quellen = new List<Quellenvermerk>();
        var hinweise = new List<string>();
        if (ortshinweis is not null)
        {
            hinweise.Add(ortshinweis);
        }

        var linksJeLand = new Dictionary<string, string>();
        DateOnly? berichtFuer = null;
        DateTimeOffset? standAbruf = null;
        var veraltet = false;
        foreach (var land in auswahl.GroupBy(a => a.Region.Land))
        {
            var code = Lawinenregionen.Landcode(land.Key)!;
            var (stand, berichte, meldung) = await BerichteAsync(code, tag, heute, ct);
            quellen.Add(Vermerk(land.Key, stand.Abgerufen));
            standAbruf ??= stand.Abgerufen;
            veraltet |= stand.Veraltet;
            if (stand.Veraltet)
            {
                hinweise.Add($"Veraltet: {stand.Fehler} Es gilt der Stand vom {Zeit.Kurz(stand.Abgerufen!.Value)}.");
            }

            if (meldung is not null)
            {
                kurz.Add($"{Warndienst(land.Key)}: {meldung}");
                continue;
            }

            foreach (var gruppe in land
                .Select(a => (Anteil: a, Bericht: berichte.FirstOrDefault(b => b.Gilt(a.Region.Id))))
                .GroupBy(z => z.Bericht))
            {
                var regionenDerGruppe = gruppe.Select(z => z.Anteil).ToList();
                if (gruppe.Key is not { } bericht)
                {
                    kurz.Add($"{string.Join(", ", regionenDerGruppe.Select(r => r.Region.Name))}: kein Bericht für diese Region");
                    continue;
                }

                var link = Link(bericht, regionenDerGruppe[0].Region.Id);
                linksJeLand.TryAdd(land.Key, link);
                berichtFuer ??= bericht.Tag;
                eintraege.Add(Eintrag(bericht, regionenDerGruppe, land.Key, link, mehrereRegionenEinerGemeinde == true));
                einzeln.Add($"Lawinengefahr {Begriffe.Stufentext(bericht.Gefahrenstufen)}{ProblemText(bericht)}");
                kurz.Add($"{string.Join(", ", regionenDerGruppe.Select(r => r.Region.Name))}: {Begriffe.Stufentext(bericht.Gefahrenstufen)}");
            }
        }

        if (eintraege.Count == 0)
        {
            hinweise.Add(Hinweis);
            return new Teilantwort($"{bezeichnung}: {string.Join(" ", kurz)}", new { Ort = ort }, quellen, hinweise);
        }

        var zusammenfassung = eintraege.Count == 1 && kurz.Count == 1
            ? $"{bezeichnung}: {einzeln[0]} ({Warndienst(linksJeLand.Keys.First())}, Bericht für {berichtFuer:dd.MM.})."
            : $"{bezeichnung}, Bericht für {berichtFuer:dd.MM.}: {string.Join("; ", kurz)}.";

        if (mehrereRegionenEinerGemeinde == true)
        {
            hinweise.Add("Die Gemeinde liegt in mehreren Lawinenregionen; die Flächenanteile sind geschätzt.");
        }

        // Namensnennung je Warndienst, der tatsächlich Berichte geliefert hat (CC BY).
        foreach (var (land, link) in linksJeLand)
        {
            hinweise.Add(Aufbereitungshinweis(land, link));
        }

        if (eintraege.Count > MaxBerichte)
        {
            hinweise.Add($"Ausgegeben sind die ersten {MaxBerichte} von {eintraege.Count} Berichtsgruppen; für die übrigen Regionen bitte genauer suchen.");
        }

        hinweise.Add("Lawinenberichte können jederzeit aktualisiert werden; der aktuelle Bericht wird höchstens alle 10 Minuten neu abgefragt.");
        hinweise.Add(Regionshinweis);
        hinweise.Add(Hinweis);

        return new Teilantwort(
            zusammenfassung,
            new
            {
                Ort = ort,
                BerichtFuer = berichtFuer?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                StandAbruf = Zeit.Iso(standAbruf),
                Veraltet = veraltet,
                Berichte = eintraege.Take(MaxBerichte).ToList(),
            },
            quellen,
            hinweise);
    }

    /// <summary>Wählt die Berichte für den gewünschten Tag; <c>meldung</c> erklärt, warum es keine gibt.</summary>
    private async Task<(Berichtsstand Stand, IReadOnlyList<Lawinenbericht> Berichte, string? Meldung)> BerichteAsync(
        string code, DateOnly? tag, DateOnly heute, CancellationToken ct)
    {
        var aktuell = await dienst.HoleAsync(code, null, ct);
        if (aktuell.Abgerufen is null)
        {
            return (aktuell, [], $"Lawinenbericht derzeit nicht verfügbar. {aktuell.Fehler}".TrimEnd());
        }

        var letzterTag = aktuell.Berichte.Count == 0 ? (DateOnly?)null : aktuell.Berichte.Max(b => b.Tag);
        if (tag is null)
        {
            var gueltig = aktuell.Berichte.Where(b => b.Tag >= heute).ToList();
            return gueltig.Count > 0
                ? (aktuell, gueltig, null)
                : (aktuell, [], letzterTag is { } l
                    ? $"Derzeit kein aktueller Lawinenbericht; der letzte galt für {l:dd.MM.yyyy}. Außerhalb der Lawinensaison erscheinen keine täglichen Berichte."
                    : "Derzeit kein Lawinenbericht veröffentlicht.");
        }

        var gewuenscht = tag.Value;
        if (letzterTag is { } letzter && gewuenscht == letzter)
        {
            return (aktuell, aktuell.Berichte.Where(b => b.Tag == gewuenscht).ToList(), null);
        }

        if (letzterTag is null || gewuenscht > letzterTag)
        {
            // Nur ein künftiger Tag kann noch erscheinen; ein vergangener Tag nach dem letzten Bericht lag außerhalb der Saison.
            return (aktuell, [], gewuenscht > heute
                ? $"Der Bericht für {gewuenscht:dd.MM.yyyy} ist noch nicht veröffentlicht; er erscheint in der Lawinensaison am Vortag um 17 Uhr."
                : $"Für {gewuenscht:dd.MM.yyyy} gibt es keinen Lawinenbericht; außerhalb der Lawinensaison erscheinen keine täglichen Berichte."
                    + (letzterTag is { } l ? $" Der letzte galt für {l:dd.MM.yyyy}." : ""));
        }

        var archiv = await dienst.HoleAsync(code, gewuenscht, ct);
        // Nur Berichte, die für den gewünschten Tag gelten; nie stillschweigend die eines anderen Tages.
        var berichte = archiv.Berichte.Where(b => b.Tag == gewuenscht).ToList();

        return berichte.Count > 0
            ? (archiv, berichte, null)
            : (archiv, [], archiv.Abgerufen is null
                ? $"Lawinenbericht für {gewuenscht:dd.MM.yyyy} derzeit nicht verfügbar. {archiv.Fehler}".TrimEnd()
                : $"Für {gewuenscht:dd.MM.yyyy} gibt es keinen Lawinenbericht.");
    }

    private static object Eintrag(Lawinenbericht b, IReadOnlyList<Regionsanteil> anteile, string land, string link, bool mitAnteil) => new
    {
        Regionen = anteile.Select(a => new
        {
            a.Region.Id,
            a.Region.Name,
            AnteilProzent = mitAnteil ? Math.Round(a.Anteil * 100) : (double?)null,
        }).ToList(),
        Warndienst = Warndienst(land),
        BerichtFuer = b.Tag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        GueltigAb = Zeit.Iso(b.GueltigAb),
        GueltigBis = Zeit.Iso(b.GueltigBis),
        Veroeffentlicht = Zeit.Iso(b.Veroeffentlicht),
        Aktualisiert = b.Unplanmaessig ? true : (bool?)null,
        HoechsteStufe = Begriffe.StufeMitName(b.Gefahrenstufen.MaxBy(s => Begriffe.Stufe(s.Wert))?.Wert ?? "no_rating"),
        Gefahrenstufen = b.Gefahrenstufen.Select(s => new
        {
            Stufe = Begriffe.Stufe(s.Wert) is var n and > 0 ? n : (int?)null,
            Bezeichnung = Begriffe.Stufenname(s.Wert),
            Hoehe = Begriffe.Hoehenbereich(s.Untergrenze, s.Obergrenze),
            Tageszeit = Begriffe.Tageszeit(s.Zeitraum),
        }).ToList(),
        Lawinenprobleme = b.Probleme.Select(p => new
        {
            Problem = Begriffe.Problem(p.Typ),
            Hoehe = Begriffe.Hoehenbereich(p.Untergrenze, p.Obergrenze),
            Expositionen = p.Expositionen.Select(Begriffe.Exposition).ToList(),
            Tageszeit = Begriffe.Tageszeit(p.Zeitraum),
            Gefahrenstufe = p.Gefahrenstufe is { } w ? Begriffe.StufeMitName(w) : null,
            p.Lawinengroesse,
            Haeufigkeit = Begriffe.Haeufigkeit(p.Haeufigkeit),
            Schneedeckenstabilitaet = Begriffe.Stabilitaet(p.Stabilitaet),
        }).ToList(),
        Tendenz = Begriffe.Tendenz(b.Tendenztyp),
        Originaltext = new
        {
            b.Kernaussage,
            b.Gefahrenbeschreibung,
            b.Schneedecke,
            b.Wetter,
            b.Tendenz,
            Lawinenprobleme = b.Probleme.Where(p => p.Kommentar is not null)
                .Select(p => new { Problem = Begriffe.Problem(p.Typ), p.Kommentar })
                .ToList() is { Count: > 0 } k ? k : null,
        },
        Link = link,
    };

    private static string ProblemText(Lawinenbericht b)
    {
        var probleme = b.Probleme.Select(p => Begriffe.Problem(p.Typ)).Distinct().ToList();
        return probleme.Count == 0 ? "" : $"; Lawinenproblem{(probleme.Count == 1 ? "" : "e")}: {string.Join(", ", probleme)}";
    }

    private static string Link(Lawinenbericht b, string regionId) =>
        $"https://lawinen.report/bulletin/{b.Tag:yyyy-MM-dd}?region={regionId}";

    private static string Aufbereitungshinweis(string land, string link) =>
        "Stufen, Lawinenprobleme und Zusammenfassung hat Amtsblick aus den Codes des Berichts übertragen; die Texte unter "
        + $"originaltext stammen unverändert vom {Warndienst(land)}. Der Warndienst hat diese Aufbereitung weder erstellt "
        + $"noch geprüft. Maßgeblich ist der Originalbericht: {link}";

    private Teilantwort NichtAbgedeckt(Gemeinde gemeinde, string? ortshinweis)
    {
        var land = gemeinde.Bundesland;
        var zusammenfassung = LaenderOhneFreigabe.Contains(land)
            ? $"Für {gemeinde.Name} ({land}) gibt Amtsblick keine Lawinenberichte aus: Für die Berichte des Lawinenwarndienstes {land} "
              + "ist keine offene Lizenz ausgewiesen. Abgedeckt sind Tirol und Kärnten."
            : $"Für {gemeinde.Name} ({land}) gibt es keinen Lawinenbericht; Amtsblick deckt Tirol und Kärnten ab.";
        List<string> hinweise = ortshinweis is null ? [] : [ortshinweis];
        if (LaenderOhneFreigabe.Contains(land))
        {
            hinweise.Add($"Den Lawinenbericht für {land} veröffentlicht der Lawinenwarndienst des Landes; eine Übersicht aller "
                + "europäischen Lawinenwarndienste bietet https://www.avalanches.org");
        }

        hinweise.Add(Hinweis);
        return new Teilantwort(
            zusammenfassung,
            new { Ort = new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland }, Abgedeckt = Lawinenregionen.Laender.Keys.ToList() },
            [statistik.Vermerk],
            hinweise);
    }

    private static bool LiesDatum(string? text, DateOnly heute, out DateOnly? tag)
    {
        tag = null;
        var eingabe = text?.Trim().ToLowerInvariant() ?? "";
        switch (eingabe)
        {
            case "" or "aktuell" or "jetzt":
                return true;
            case "heute":
                tag = heute;
                return true;
            case "morgen":
                tag = heute.AddDays(1);
                return true;
            case "gestern":
                tag = heute.AddDays(-1);
                return true;
        }

        if (DateOnly.TryParseExact(eingabe, ["yyyy-MM-dd", "d.M.yyyy", "dd.MM.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum))
        {
            tag = datum;
            return true;
        }

        return false;
    }
}
