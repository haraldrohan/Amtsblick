using Amtsblick.Core.Ort;
using static Amtsblick.Modules.Lawinen.Tests.Lawinenumgebung;

namespace Amtsblick.Modules.Lawinen.Tests;

/// <summary>Fälle aus dem Code-Review vom 13. Dezember 2026.</summary>
public class BefundeTests
{
    [Fact]
    public async Task Vergangener_Tag_ausserhalb_der_Saison_ist_nicht_noch_nicht_veroeffentlicht()
    {
        var umgebung = new Lawinenumgebung();
        umgebung.Zeit.Advance(TimeSpan.FromDays(30)); // 12.01.2027; der letzte Bericht galt für 13.12.2026

        var antwort = await umgebung.Auskunft.LageAsync("Sölden", "gestern");

        Assert.Contains("Für 11.01.2027 gibt es keinen Lawinenbericht; außerhalb der Lawinensaison erscheinen keine täglichen Berichte. Der letzte galt für 13.12.2026.", antwort.Zusammenfassung);
        Assert.DoesNotContain("noch nicht veröffentlicht", antwort.Zusammenfassung);
        Assert.Equal(0, umgebung.Netz.Anzahl("/2027-01-11/"));
    }

    [Fact]
    public async Task Archivdatei_mit_Berichten_eines_anderen_Tages_liefert_keine_fremden_Berichte()
    {
        var umgebung = new Lawinenumgebung { ArchivVersatz = 1 }; // Ordner 12.12. enthält den Bericht für 13.12.

        var antwort = Json(await umgebung.Auskunft.LageAsync("Sölden", "gestern"));

        Assert.Contains("Für 12.12.2026 gibt es keinen Lawinenbericht.", antwort.GetProperty("zusammenfassung").GetString());
        Assert.False(antwort.TryGetProperty("berichte", out _));
    }

    [Fact]
    public async Task Regionen_beider_Laender_nennen_beide_Warndienste_fuer_die_Originaltexte()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("Glocknergruppe"));

        var hinweise = Hinweise(antwort);
        Assert.Contains(hinweise, h => h.Contains("unverändert vom Lawinenwarndienst des Landes Tirol", StringComparison.Ordinal) && h.Contains("region=AT-07", StringComparison.Ordinal));
        Assert.Contains(hinweise, h => h.Contains("unverändert vom Lawinenwarndienst Kärnten", StringComparison.Ordinal) && h.Contains("region=AT-02", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Gekuerzte_Ausgabe_wird_angezeigt()
    {
        // Die Testberichte haben je Land nur 5 Gruppen; deshalb eine kleine Grenze.
        var umgebung = new Lawinenumgebung();
        var verzeichnis = new GemeindeVerzeichnis(Gemeinden(), new DateOnly(2026, 1, 1));
        var auskunft = new LawinenAuskunft(umgebung.Dienst, Lawinenregionen.Eingebettet, umgebung.Orte, new Amtsblick.Core.Quellen.StatistikAustriaQuelle(verzeichnis), umgebung.Zeit)
        {
            MaxBerichte = 2,
        };

        var antwort = Json(await auskunft.LageAsync("Alpen"));

        Assert.Equal(2, antwort.GetProperty("berichte").GetArrayLength());
        Assert.Contains(Hinweise(antwort), h => h.StartsWith("Ausgegeben sind die ersten 2 von ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Lage_am_ort_mit_Koordinate_nimmt_die_Region_am_Punkt()
    {
        var umgebung = new Lawinenumgebung();
        var gemeinde = Gemeinden().Single(g => g.Name == "Sölden");
        var regionen = Lawinenregionen.Eingebettet.Fuer(gemeinde);
        Assert.True(regionen.Count > 1);

        foreach (var anteil in regionen)
        {
            // Ein Punkt der Gemeinde in genau dieser Region.
            var punkt = Punkte(gemeinde).First(p => Lawinenregionen.Eingebettet.An(p) == anteil.Region);
            var aufloesung = umgebung.Orte.Loese(FormattableString.Invariant($"{punkt.Lat}, {punkt.Lon}"));

            var kurz = Json((await umgebung.Auskunft.KurzAsync(aufloesung))!);
            var lage = Json(await umgebung.Auskunft.LageAsync(FormattableString.Invariant($"{punkt.Lat}, {punkt.Lon}")));

            var regionKurz = kurz.GetProperty("regionen");
            Assert.Equal(1, regionKurz.GetArrayLength());
            Assert.Equal(anteil.Region.Id, regionKurz[0].GetProperty("id").GetString());
            Assert.Equal(anteil.Region.Id, lage.GetProperty("berichte")[0].GetProperty("regionen")[0].GetProperty("id").GetString());
        }
    }

    [Fact]
    public async Task Abgeschaltetes_Modul_fehlt_in_lage_am_ort_statt_als_Ausfall()
    {
        var umgebung = new Lawinenumgebung(istAktiv: () => false);

        Assert.Null(await umgebung.Auskunft.KurzAsync(umgebung.Orte.Loese("Sölden")));
        Assert.Empty(umgebung.Netz.Anfragen);
    }

    [Fact]
    public void Region_des_Mittelpunkts_bleibt_auch_ohne_Rasterpunkt()
    {
        // Gemeinde: Quadrat 0..1; Region B ist ein schmaler Streifen um den Mittelpunkt (Breite 0,49 bis 0,51),
        // in dem keiner der 24 x 24 Rasterpunkte liegt; Region A ist der Rest.
        static Koordinate[] Ring(double lat1, double lat2) =>
            [new(lat1, 0), new(lat1, 1), new(lat2, 1), new(lat2, 0), new(lat1, 0)];
        var a = new Lawinenregion("A", "Region A", "Tirol", new Flaeche([[Ring(0, 0.49)], [Ring(0.51, 1)]]));
        var b = new Lawinenregion("B", "Region B", "Tirol", new Flaeche([[Ring(0.49, 0.51)]]));
        var regionen = new Lawinenregionen([a, b], "test");
        var gemeinde = new Gemeinde("99999", "Test", "Test", "Tirol", new Koordinate(0.5, 0.5), new Flaeche([[Ring(0, 1)]]));

        var anteile = regionen.Fuer(gemeinde);

        Assert.Equal(["A", "B"], anteile.Select(x => x.Region.Id));
        Assert.True(anteile[1].Anteil > 0);
    }

    private static IEnumerable<Koordinate> Punkte(Gemeinde gemeinde)
    {
        var f = gemeinde.Flaeche!;
        for (var i = 0; i < 40; i++)
        {
            for (var j = 0; j < 40; j++)
            {
                var p = new Koordinate(
                    Math.Round(f.MinLat + (i + 0.5) * (f.MaxLat - f.MinLat) / 40, 4),
                    Math.Round(f.MinLon + (j + 0.5) * (f.MaxLon - f.MinLon) / 40, 4));
                if (f.Enthaelt(p))
                {
                    yield return p;
                }
            }
        }
    }
}
