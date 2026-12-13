using System.Globalization;
using Amtsblick.Core;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;

namespace Amtsblick.Modules.Wahlen;

/// <summary>Baut die Antworten zu Wahlergebnissen aus den eingebetteten Daten des BMI.</summary>
public sealed class WahlAuskunft(Wahlergebnisse daten, OrtResolver orte, StatistikAustriaQuelle statistik) : IQuellenAnbieter
{
    public const string Hinweis =
        "Ergebnis laut Open-Data-Datensatz des BMI; maßgeblich ist das von der Bundeswahlbehörde verlautbarte Ergebnis.";

    public const string Wahlkartenhinweis =
        "Wahlkarten, die im Bezirk ausgezählt wurden, sind keiner Gemeinde zugeordnet; Stimmen und Anteile der Gemeinde sind ohne sie.";

    public const string Datensatz = "Ergebnisse der Nationalratswahl 2024 (BMI)";

    /// <summary>Kein Wortlaut vorgeschrieben; genannt wird der Herausgeber laut data.gv.at.</summary>
    public const string Namensnennung = "Datenquelle: Bundesministerium für Inneres (BMI)";

    private const double Mindestanteil = 1.0;
    private const int MaxParteienInZusammenfassung = 8;

    private static readonly NumberFormatInfo Zahlen = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public Quellenvermerk Vermerk => new(
        Quelle: "Bundesministerium für Inneres",
        Lizenz: Quellenvermerk.CcBy40,
        LizenzLink: Quellenvermerk.CcBy40Link,
        Vermerk: Namensnennung,
        Link: daten.Quelle,
        Datensatz: Datensatz,
        Stand: "2024-10-04",
        Bearbeitung: "Ergebnisse nach Gemeinde ausgewählt, Anteile in Prozent der gültigen Stimmen berechnet; "
            + "bei Statutarstädten und Wiener Bezirken die Bezirkszeile samt Wahlkarten verwendet; "
            + "Gemeinden, die nach der Wahl zusammengelegt wurden, zusammengezählt; "
            + "Nationalratswahl 2019 aus dem Vergleichswahlfile des BMI (Gemeindestand 2024).")
    {
        BearbeitungKurz = "nach Gemeinde ausgewählt, Anteile berechnet",
    };

    public IEnumerable<Quellenvermerk> Quellen() => [Vermerk];

    /// <summary>Tool <c>wahlergebnis</c>.</summary>
    public Teilantwort Ergebnis(string ort, string? wahl = null)
    {
        var gewaehlt = WaehleWahl(wahl);
        if (gewaehlt is null)
        {
            return new Teilantwort(
                $"Wahl \"{wahl}\" ist nicht eingebunden. Verfügbar: {string.Join(", ", daten.Wahlen.Select(w => w.Name))}. "
                + "Ergebnisse der EU-Wahl 2024 und der Bundespräsidentenwahl 2022 veröffentlicht das BMI ohne offene Lizenz; "
                + "Landtags- und Gemeinderatswahlen sind Sache der Länder.",
                new { Verfuegbar = daten.Wahlen.Select(w => new { w.Id, w.Name }).ToList() },
                [Vermerk],
                [Hinweis]);
        }

        var aufloesung = orte.Loese(ort);
        if (!aufloesung.Eindeutig)
        {
            return Teilantwort.OrtUnklar(aufloesung, statistik.Vermerk, Hinweis);
        }

        var gemeinde = aufloesung.Gemeinde!;
        var ergebnis = gewaehlt.Fuer(gemeinde.Gkz, daten.Fusionen);
        var hinweise = new List<string>();
        if (aufloesung.Hinweis is not null)
        {
            hinweise.Add(aufloesung.Hinweis);
        }

        if (ergebnis is null)
        {
            hinweise.Add(Hinweis);
            return new Teilantwort(
                $"Für {gemeinde.Name} ({gemeinde.Bundesland}) enthält der Datensatz zur {gewaehlt.Name} kein Gemeindeergebnis.",
                new { Ort = new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland } },
                [Vermerk],
                hinweise);
        }

        var vorwahl = daten.Wahlen.SkipWhile(w => w != gewaehlt).Skip(1).FirstOrDefault();
        var vorher = vorwahl?.Fuer(gemeinde.Gkz, daten.Fusionen);
        var e = ergebnis.Ergebnis;
        var parteien = gewaehlt.Parteien
            .Select((p, i) => (Partei: p, Stimmen: e.Stimmen[i]))
            .Where(p => p.Stimmen is not null)
            .OrderByDescending(p => p.Stimmen)
            .Select(p => new
            {
                p.Partei.Kurz,
                p.Partei.Name,
                Stimmen = p.Stimmen!.Value,
                Prozent = Anteil(p.Stimmen.Value, e.Gueltig),
                ProzentBundesland = AnteilVon(gewaehlt, ergebnis.Land, p.Partei.Kurz),
                ProzentOesterreich = AnteilVon(gewaehlt, ergebnis.Oesterreich, p.Partei.Kurz),
                ProzentVorwahl = vorwahl is null || vorher is null ? null : AnteilVon(vorwahl, vorher.Ergebnis, p.Partei.Kurz),
            })
            .ToList();

        var genannt = parteien.Where(p => p.Prozent >= Mindestanteil).Take(MaxParteienInZusammenfassung).ToList();
        var teile = genannt.Select(p =>
            $"{p.Kurz} {Prozent(p.Prozent)}" + (p.ProzentVorwahl is { } v ? $" ({vorwahl!.Wahltag.Year}: {Prozent(v)})" : ""));
        var uebrige = parteien.Except(genannt).Sum(p => p.Stimmen);
        var text = $"{gemeinde.Name} ({gemeinde.Bundesland}), {gewaehlt.Name}: {string.Join(", ", teile)}";
        if (uebrige > 0)
        {
            text += $", übrige zusammen {Prozent(Anteil(uebrige, e.Gueltig))}";
        }

        double? beteiligung = null;
        if (ergebnis.Vollstaendig)
        {
            beteiligung = Anteil(e.Abgegeben, e.Wahlberechtigte);
            text += $". Wahlbeteiligung {Prozent(beteiligung.Value)} ({Zahl(e.Abgegeben)} von {Zahl(e.Wahlberechtigte)} Wahlberechtigten).";
        }
        else
        {
            text += $". {Zahl(e.Abgegeben)} in der Gemeinde abgegebene Stimmen bei {Zahl(e.Wahlberechtigte)} Wahlberechtigten";
            text += ergebnis.WahlkartenBezirk is { } wk
                ? $"; dazu {Zahl(wk.Abgegeben)} im Bezirk {ergebnis.Bezirk?.Name ?? gemeinde.Bezirk} ausgezählte Wahlkartenstimmen, die keiner Gemeinde zugeordnet sind."
                : ".";
            hinweise.Add(Wahlkartenhinweis);
        }

        if (ergebnis.Fusion is not null)
        {
            hinweise.Add($"{gemeinde.Name} entstand nach der Wahl aus den Gemeinden {ergebnis.Fusion.Replace(" + ", " und ", StringComparison.Ordinal)}; deren Ergebnisse sind zusammengezählt.");
        }

        hinweise.Add(Hinweis);
        return new Teilantwort(
            text,
            new
            {
                Ort = new { gemeinde.Name, gemeinde.Gkz, gemeinde.Bezirk, gemeinde.Bundesland },
                Wahl = new { gewaehlt.Id, gewaehlt.Name, Wahltag = gewaehlt.Wahltag.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
                Gebiet = e.Name,
                WahlkartenEnthalten = ergebnis.Vollstaendig,
                e.Wahlberechtigte,
                Abgegeben = e.Abgegeben,
                e.Ungueltig,
                e.Gueltig,
                WahlbeteiligungProzent = beteiligung,
                Parteien = parteien,
                WahlkartenBezirk = ergebnis.WahlkartenBezirk is { } w
                    ? new { Bezirk = ergebnis.Bezirk?.Name, w.Abgegeben, w.Gueltig }
                    : null,
                Vorwahl = vorwahl?.Name,
            },
            [Vermerk],
            hinweise);
    }

    /// <summary>Wörter, die eine andere Wahl als die Nationalratswahl meinen (Wortanfang, nicht irgendwo im Text).</summary>
    private static readonly string[] AndereWahlen =
        ["eu", "ep", "europa", "bundespräsident", "bundespraesident", "bp", "bpw", "landtag", "gemeinderat", "bürgermeister", "buergermeister"];

    /// <summary>
    /// Leer oder ohne Jahreszahl ("neueste", "Nationalratswahl"): neueste Wahl; "vorige" o. ä.: die davor.
    /// Sonst nach Jahreszahl, nur Nationalratswahlen.
    /// </summary>
    public Wahl? WaehleWahl(string? wahl)
    {
        if (string.IsNullOrWhiteSpace(wahl))
        {
            return daten.Wahlen[0];
        }

        var text = wahl.Trim().ToLowerInvariant();
        if (daten.NachId(text.Replace(" ", "", StringComparison.Ordinal)) is { } genau)
        {
            return genau;
        }

        var woerter = text.Split(text.Where(z => !char.IsLetterOrDigit(z)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries);
        var istAndereWahl = woerter.Any(w => AndereWahlen.Any(a => a.Length <= 3 ? w == a || w == a + "wahl" : w.StartsWith(a, StringComparison.Ordinal)));
        if (istAndereWahl)
        {
            return null;
        }

        var jahr = new string(text.Where(char.IsDigit).ToArray());
        if (jahr.Length == 0)
        {
            var vorige = woerter.Any(w => w.StartsWith("vorig", StringComparison.Ordinal) || w.StartsWith("vorletzt", StringComparison.Ordinal) || w.StartsWith("vorherig", StringComparison.Ordinal));
            return vorige ? daten.Wahlen.ElementAtOrDefault(1) : daten.Wahlen[0];
        }

        return daten.Wahlen.FirstOrDefault(w => w.Wahltag.Year.ToString(CultureInfo.InvariantCulture) == jahr);
    }

    private static double Anteil(long teil, long ganzes) => ganzes == 0 ? 0 : Math.Round(100.0 * teil / ganzes, 1);

    private static double? AnteilVon(Wahl wahl, Gebietsergebnis gebiet, string kurz)
    {
        var index = wahl.Parteien.ToList().FindIndex(p => p.Kurz == kurz);
        return index < 0 || gebiet.Stimmen[index] is not { } stimmen ? null : Anteil(stimmen, gebiet.Gueltig);
    }

    private static string Prozent(double wert) => wert.ToString("0.0", Zahlen) + " %";

    private static string Zahl(long wert) => wert.ToString("#,0", Zahlen);
}
