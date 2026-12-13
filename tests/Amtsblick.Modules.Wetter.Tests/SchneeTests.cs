using System.Net;
using Amtsblick.Modules.Wetter.GeoSphere;
using Amtsblick.Tests;
using static Amtsblick.Modules.Wetter.Tests.Schneeumgebung;

namespace Amtsblick.Modules.Wetter.Tests;

public class SchneeTests
{
    [Fact]
    public async Task Soelden_mit_Modellwert_und_den_naechsten_Stationen_mit_Messung()
    {
        var umgebung = new Schneeumgebung();

        var antwort = Json(await umgebung.Auskunft.SchneelageAsync("Sölden"));

        Assert.StartsWith(
            "Sölden (Tirol): Schneehöhe laut Modell SNOWGRID am Gemeindemittelpunkt 23 cm (12.12.); gemessen: "
            + "Obergurgl (1941 m, 5 km) 74 cm (Handmessung, davon 16 cm Neuschnee) am 12.12.; "
            + "Pitztaler Gletscher (2864 m, 9 km) 178 cm (Handmessung) am 13.12.; "
            + "Umhausen (1035 m, 29 km) 3 cm (Schneepegel) am 13.12. Datenquelle: GeoSphere Austria - https://data.hub.geosphere.at (CC BY 4.0",
            antwort.GetProperty("zusammenfassung").GetString());

        var modell = antwort.GetProperty("modell");
        Assert.Equal(23, modell.GetProperty("schneehoehe_cm").GetDouble());
        Assert.Equal(7, modell.GetProperty("verlauf").GetArrayLength());

        var stationen = antwort.GetProperty("stationen").EnumerateArray().ToList();
        Assert.Equal(["Obergurgl", "Pitztaler Gletscher", "Umhausen"], stationen.Select(s => s.GetProperty("name").GetString()));
        Assert.Equal(1941, stationen[0].GetProperty("seehoehe_m").GetDouble());
        Assert.False(stationen[2].TryGetProperty("handmessung_cm", out _));

        var quellen = antwort.GetProperty("quellen").EnumerateArray().ToList();
        Assert.Equal(["snowgrid_cl-v2-1d-1km", "klima-v2-1d"], quellen.Select(q => q.GetProperty("datensatz").GetString()));
        Assert.Equal("https://doi.org/10.60669/gs6w-jd70", quellen[1].GetProperty("doi").GetString());

        var hinweise = antwort.GetProperty("hinweise").EnumerateArray().Select(h => h.GetString()).ToList();
        Assert.Contains(SchneeAuskunft.Hinweis, hinweise);
        Assert.Contains(SchneeAuskunft.Schwankungshinweis, hinweise);
        Assert.Contains(SchneeAuskunft.Messarthinweis, hinweise);
    }

    [Fact]
    public async Task Kein_Schnee_wird_als_solcher_benannt_nicht_als_minus_1()
    {
        var umgebung = new Schneeumgebung();

        var antwort = Json(await umgebung.Auskunft.SchneelageAsync("Innsbruck"));

        Assert.Contains("Innsbruck Universität (578 m, 3 km) kein Schnee (Handmessung) am 12.12.", antwort.GetProperty("zusammenfassung").GetString());
        var uni = antwort.GetProperty("stationen")[0];
        Assert.Equal(0, uni.GetProperty("handmessung_cm").GetDouble());
        Assert.Equal(0, uni.GetProperty("neuschnee_cm").GetDouble());
    }

    [Fact]
    public async Task Koordinate_nutzt_den_Punkt_statt_des_Gemeindemittelpunkts()
    {
        var umgebung = new Schneeumgebung();

        var antwort = await umgebung.Auskunft.SchneelageAsync("46.90, 10.98");

        Assert.StartsWith("Punkt 46.9, 10.98 (Gemeinde Sölden): Schneehöhe laut Modell SNOWGRID am Punkt 23 cm", antwort.Zusammenfassung);
        Assert.Contains(umgebung.Netz.Anfragen, a => a.Contains("lat_lon=46.9,10.98"));
    }

    [Fact]
    public async Task Ohne_Station_im_Umkreis_nur_der_Modellwert_und_kein_Messabruf()
    {
        var umgebung = new Schneeumgebung();

        var antwort = await umgebung.Auskunft.SchneelageAsync("Klagenfurt");

        Assert.Contains("keine Station im Umkreis von 30 km meldet eine Schneehöhe", antwort.Zusammenfassung);
        Assert.Equal(0, umgebung.Netz.Anzahl(Messungen));
        Assert.Single(antwort.Quellen);
        Assert.DoesNotContain(SchneeAuskunft.Messarthinweis, antwort.Hinweise);
    }

    [Fact]
    public async Task Wiederholte_Aufrufe_nutzen_den_Cache_die_Stationsliste_gilt_einen_Tag()
    {
        var umgebung = new Schneeumgebung();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => umgebung.Auskunft.SchneelageAsync("Sölden")));
        umgebung.Zeit.Advance(TimeSpan.FromMinutes(50));
        await umgebung.Auskunft.SchneelageAsync("Sölden");
        Assert.Equal(1, umgebung.Netz.Anzahl(Modell));
        Assert.Equal(1, umgebung.Netz.Anzahl(Messungen));
        Assert.Equal(1, umgebung.Netz.Anzahl(Stationen));

        // Nach Ablauf der Stunde werden die Messungen erneuert, Modell (3 h) und Stationsliste (24 h) nicht.
        umgebung.Zeit.Advance(TimeSpan.FromMinutes(15));
        await umgebung.Auskunft.SchneelageAsync("Sölden");
        Assert.Equal(1, umgebung.Netz.Anzahl(Modell));
        Assert.Equal(2, umgebung.Netz.Anzahl(Messungen));
        Assert.Equal(1, umgebung.Netz.Anzahl(Stationen));

        await umgebung.Auskunft.SchneelageAsync("Innsbruck");
        Assert.Equal(2, umgebung.Netz.Anzahl(Modell));
        Assert.Equal(1, umgebung.Netz.Anzahl(Stationen));
    }

    [Fact]
    public async Task Bei_Ausfall_bleibt_der_letzte_Stand_mit_Hinweis()
    {
        var umgebung = new Schneeumgebung();
        await umgebung.Auskunft.SchneelageAsync("Sölden");

        umgebung.ModellStatus = HttpStatusCode.ServiceUnavailable;
        umgebung.Zeit.Advance(TimeSpan.FromHours(4));
        var antwort = await umgebung.Auskunft.SchneelageAsync("Sölden");

        Assert.Contains("Modell SNOWGRID am Gemeindemittelpunkt 23 cm", antwort.Zusammenfassung);
        Assert.Contains(antwort.Hinweise, h => h.StartsWith("Veraltet: GeoSphere derzeit nicht abrufbar; es gilt der Stand vom 13.12. 15:30"));
    }

    [Fact]
    public async Task Ohne_jeden_Stand_meldet_die_Antwort_den_Ausfall()
    {
        var umgebung = new Schneeumgebung { ModellStatus = HttpStatusCode.InternalServerError, MessStatus = HttpStatusCode.InternalServerError };

        var antwort = await umgebung.Auskunft.SchneelageAsync("Sölden");

        Assert.Contains("Modellwert derzeit nicht verfügbar (GeoSphere nicht erreichbar", antwort.Zusammenfassung);
        Assert.Contains("Stationsmessungen derzeit nicht verfügbar", antwort.Zusammenfassung);
    }

    [Fact]
    public async Task Bei_knappem_Kontingent_wird_nicht_angefragt()
    {
        var umgebung = new Schneeumgebung { RestStunde = 10 };
        await umgebung.Auskunft.SchneelageAsync("Sölden");
        var anfragen = umgebung.Netz.Anfragen.Count;

        var antwort = await umgebung.Auskunft.SchneelageAsync("Innsbruck");

        Assert.Equal(anfragen, umgebung.Netz.Anfragen.Count);
        Assert.Contains("Anfragekontingent fast ausgeschöpft", antwort.Zusammenfassung);
    }

    [Fact]
    public async Task Mehrdeutiger_Ort_liefert_Kandidaten_ohne_Abruf()
    {
        var umgebung = new Schneeumgebung();

        var antwort = await umgebung.Auskunft.SchneelageAsync("Atlantis");

        Assert.Empty(umgebung.Netz.Anfragen);
        Assert.Contains(SchneeAuskunft.Hinweis, antwort.Hinweise);
    }

    [Fact]
    public void Stationsliste_nur_aktive_Hauptreihen_Lage_aus_den_Metadaten()
    {
        var stationen = SchneeParser.LiesStationen(Fixture.Json("klima-v2-1d.metadata.json"));

        Assert.Contains(stationen, s => s.Id == "184");
        Assert.DoesNotContain(stationen, s => s.Id == "17315");
        var gletscher = stationen.Single(s => s.Id == "184");
        Assert.Equal(46.927, gletscher.Lage.Lat, 2);
        Assert.Equal(10.879, gletscher.Lage.Lon, 2);
    }

    [Fact]
    public void Messungen_minus_1_ist_kein_Schnee()
    {
        var messungen = SchneeParser.LiesMessungen(Fixture.Json("klima-v2-1d.tirol.json"));

        var gletscher = messungen["184"];
        Assert.Equal(new DateOnly(2026, 12, 13), gletscher[^1].Tag);
        Assert.Equal(178, gletscher[^1].Handmessung);
        Assert.Equal(0, gletscher[^1].Neuschnee);
        Assert.All(messungen.Values.SelectMany(t => t), t =>
        {
            Assert.False(t.Handmessung < 0);
            Assert.False(t.Neuschnee < 0);
            Assert.False(t.Schneepegel < 0);
        });
    }
}
