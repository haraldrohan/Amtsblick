using static Amtsblick.Modules.Lawinen.Tests.Lawinenumgebung;

namespace Amtsblick.Modules.Lawinen.Tests;

public class LawinenAuskunftTests
{
    [Fact]
    public async Task Gemeinde_in_Tirol_mit_Stufen_Problemen_Originaltext_Link_und_Quellenvermerk()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("Sölden"));

        var zusammenfassung = antwort.GetProperty("zusammenfassung").GetString()!;
        Assert.StartsWith(
            "Sölden: Lawinengefahr 3 – erheblich oberhalb der Waldgrenze, 2 – mäßig unterhalb der Waldgrenze; "
            + "Lawinenproblem: Altschnee (Lawinenwarndienst des Landes Tirol, Bericht für 13.12.).",
            zusammenfassung);
        Assert.EndsWith(
            "Lawinenwarndienst des Landes Tirol (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/deed.de; "
            + "nach Ort ausgewählt, Codes übertragen, Texte unverändert)",
            zusammenfassung);

        var bericht = antwort.GetProperty("berichte")[0];
        Assert.Equal("3 – erheblich", bericht.GetProperty("hoechste_stufe").GetString());
        var problem = bericht.GetProperty("lawinenprobleme")[0];
        Assert.Equal("Altschnee", problem.GetProperty("problem").GetString());
        Assert.All(problem.GetProperty("expositionen").EnumerateArray(), e => Assert.DoesNotContain("E", e.GetString()));
        Assert.False(string.IsNullOrWhiteSpace(bericht.GetProperty("originaltext").GetProperty("kernaussage").GetString()));
        Assert.StartsWith("https://lawinen.report/bulletin/2026-12-13?region=AT-07-", bericht.GetProperty("link").GetString());

        var quelle = antwort.GetProperty("quellen")[0];
        Assert.Equal("Lawinenwarndienst des Landes Tirol", quelle.GetProperty("vermerk").GetString());
        Assert.Equal("https://lawinen.report", quelle.GetProperty("link").GetString());
        Assert.Equal("CC BY 4.0", quelle.GetProperty("lizenz").GetString());

        var hinweise = Hinweise(antwort);
        Assert.Contains(LawinenAuskunft.Hinweis, hinweise);
        Assert.Contains(LawinenAuskunft.Regionshinweis, hinweise);
        Assert.Contains(hinweise, h => h.Contains("weder erstellt noch geprüft") && h.Contains("https://lawinen.report/bulletin/2026-12-13?region="));
    }

    [Fact]
    public async Task Gemeinde_in_mehreren_Regionen_mit_verschiedenen_Berichten()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("Heiligenblut"));

        Assert.StartsWith(
            "Heiligenblut am Großglockner, Bericht für 13.12.: Goldberggruppe Süd, Glocknergruppe Pasterze: 3 – erheblich",
            antwort.GetProperty("zusammenfassung").GetString());
        Assert.Equal(2, antwort.GetProperty("berichte").GetArrayLength());
        var regionen = antwort.GetProperty("berichte").EnumerateArray()
            .SelectMany(b => b.GetProperty("regionen").EnumerateArray()).ToList();
        Assert.All(regionen, r => Assert.True(r.GetProperty("anteil_prozent").GetDouble() >= 5));
        Assert.Contains(Hinweise(antwort), h => h.Contains("mehreren Lawinenregionen"));
        Assert.Equal("Lawinenwarndienst Kärnten, Amt der Kärntner Landesregierung", antwort.GetProperty("quellen")[0].GetProperty("vermerk").GetString());
    }

    [Fact]
    public async Task Koordinate_ergibt_die_Region_am_Punkt()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("47.0, 11.0"));

        Assert.StartsWith("Punkt 47.0, 11.0 (Gemeinde Sölden): Lawinengefahr", antwort.GetProperty("zusammenfassung").GetString());
        var region = Assert.Single(antwort.GetProperty("berichte")[0].GetProperty("regionen").EnumerateArray());
        Assert.Equal("AT-07-14-02", region.GetProperty("id").GetString());
        Assert.False(region.TryGetProperty("anteil_prozent", out _));
    }

    [Fact]
    public async Task Regionsname_statt_Gemeinde()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync("Karawanken");

        Assert.StartsWith(
            "3 Regionen \"Karawanken\": Lawinengefahr 1 – gering (Lawinenwarndienst Kärnten, Amt der Kärntner Landesregierung, Bericht für 13.12.).",
            antwort.Zusammenfassung);
    }

    [Fact]
    public async Task Glocknergruppe_umfasst_beide_Warndienste_mit_beiden_Quellenvermerken()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync("Glocknergruppe");

        Assert.Equal(
            ["Lawinenwarndienst Kärnten, Amt der Kärntner Landesregierung", "Lawinenwarndienst des Landes Tirol"],
            antwort.Quellen.Select(q => q.Vermerk).Order(StringComparer.Ordinal));
        Assert.StartsWith("2 Regionen \"Glocknergruppe\", Bericht für 13.12.: Glocknergruppe Pasterze: 3 – erheblich", antwort.Zusammenfassung);
    }

    [Theory]
    [InlineData("Saalbach", "Salzburg", true)]
    public async Task Bundesland_ohne_freigegebene_Berichte(string ort, string land, bool mitHinweis)
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync(ort);

        Assert.Contains($"({land}) gibt Amtsblick keine Lawinenberichte aus", antwort.Zusammenfassung);
        Assert.Contains("Abgedeckt sind Tirol und Kärnten", antwort.Zusammenfassung);
        Assert.Equal(mitHinweis, antwort.Hinweise.Any(h => h.Contains("https://www.avalanches.org")));
        Assert.Empty(umgebung.Netz.Anfragen);
        Assert.Null(await umgebung.Auskunft.KurzAsync(umgebung.Orte.Loese(ort)));
    }

    [Fact]
    public async Task Gemeinde_in_Kaernten_ausserhalb_der_Lawinenregionen()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync("Klagenfurt");

        Assert.StartsWith("Klagenfurt am Wörthersee (Kärnten) liegt in keiner Lawinenregion", antwort.Zusammenfassung);
        Assert.Empty(umgebung.Netz.Anfragen);
        Assert.Null(await umgebung.Auskunft.KurzAsync(umgebung.Orte.Loese("Klagenfurt")));
    }

    [Fact]
    public async Task Gestern_kommt_aus_dem_Archiv()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("Sölden", "gestern"));

        Assert.Equal("2026-12-12", antwort.GetProperty("bericht_fuer").GetString());
        Assert.Equal(1, umgebung.Netz.Anzahl("/2026-12-12/2026-12-12_AT-07_de_CAAMLv6.json"));
        Assert.StartsWith("https://lawinen.report/bulletin/2026-12-12?region=", antwort.GetProperty("berichte")[0].GetProperty("link").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("heute")]
    [InlineData("aktuell")]
    [InlineData("2026-12-13")]
    public async Task Heute_ist_der_aktuelle_Bericht_ohne_Archivabruf(string? datum)
    {
        var umgebung = new Lawinenumgebung();

        var antwort = Json(await umgebung.Auskunft.LageAsync("Innsbruck", datum));

        Assert.Equal("2026-12-13", antwort.GetProperty("bericht_fuer").GetString());
        Assert.Single(umgebung.Netz.Anfragen);
    }

    [Theory]
    [InlineData("morgen", "14.12.2026")]
    [InlineData("2027-01-05", "05.01.2027")]
    public async Task Kuenftige_Tage_sind_noch_nicht_veroeffentlicht(string datum, string tag)
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync("Sölden", datum);

        Assert.Contains($"Der Bericht für {tag} ist noch nicht veröffentlicht", antwort.Zusammenfassung);
        Assert.Contains("17 Uhr", antwort.Zusammenfassung);
        Assert.Single(umgebung.Netz.Anfragen);
    }

    [Fact]
    public async Task Unverstaendliches_Datum()
    {
        var umgebung = new Lawinenumgebung();

        var antwort = await umgebung.Auskunft.LageAsync("Sölden", "übermorgen");

        Assert.StartsWith("Datum \"übermorgen\" nicht verstanden.", antwort.Zusammenfassung);
        Assert.Empty(umgebung.Netz.Anfragen);
    }

    [Fact]
    public async Task Ausserhalb_der_Saison_nennt_die_Antwort_den_letzten_Bericht()
    {
        var umgebung = new Lawinenumgebung();
        umgebung.Zeit.Advance(TimeSpan.FromDays(150));

        var antwort = await umgebung.Auskunft.LageAsync("Sölden");

        Assert.Contains("Derzeit kein aktueller Lawinenbericht; der letzte galt für 13.12.2026.", antwort.Zusammenfassung);
        Assert.Null(await umgebung.Auskunft.KurzAsync(umgebung.Orte.Loese("Sölden")));
    }

    [Fact]
    public async Task Kurzangabe_fuer_lage_am_ort_nennt_die_hoechste_Stufe_der_Gemeinde()
    {
        var umgebung = new Lawinenumgebung();

        var kurz = await umgebung.Auskunft.KurzAsync(umgebung.Orte.Loese("Heiligenblut"));

        Assert.NotNull(kurz);
        Assert.Equal(
            "Lawinengefahr 3 – erheblich oberhalb 2400 m, 2 – mäßig unterhalb 2400 m (höchste Stufe in der Gemeinde, Region Goldberggruppe Süd), Bericht für 13.12.",
            kurz.Zusammenfassung);
        Assert.Contains(LawinenAuskunft.Hinweis, kurz.Hinweise);
        Assert.Single(kurz.Quellen);
    }

    [Fact]
    public async Task Quellen_nennen_beide_Warndienste_mit_letztem_Abruf()
    {
        var umgebung = new Lawinenumgebung();
        await umgebung.Auskunft.LageAsync("Sölden");

        var quellen = umgebung.Auskunft.Quellen().ToList();

        Assert.Equal(2, quellen.Count);
        Assert.Equal("2026-12-13T10:04+01:00", quellen.Single(q => q.Vermerk.Contains("Tirol")).LetzterAbruf);
        Assert.Null(quellen.Single(q => q.Vermerk.Contains("Kärnten")).LetzterAbruf);
    }
}
