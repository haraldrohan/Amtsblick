using System.Text.Json;
using Amtsblick.Core;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;

namespace Amtsblick.Modules.Wahlen.Tests;

/// <summary>Prüft das Tool gegen die eingebetteten Daten (ohne Netz). Die Zahlen stammen aus den BMI-Dateien.</summary>
public class WahlTests
{
    private static readonly WahlAuskunft Auskunft = Erzeuge();

    private static WahlAuskunft Erzeuge()
    {
        Gemeinde G(string gkz, string name, string bezirk, string land, double lat, double lon) =>
            new(gkz, name, bezirk, land, new Koordinate(lat, lon));
        var verzeichnis = new GemeindeVerzeichnis(
            [
                G("70220", "Sölden", "Imst", "Tirol", 46.97, 11.01),
                G("70101", "Innsbruck", "Innsbruck-Stadt", "Tirol", 47.26, 11.39),
                G("62280", "Fürstenfeld", "Hartberg-Fürstenfeld", "Steiermark", 47.05, 16.08),
                G("90001", "Wien", "Wien", "Wien", 48.21, 16.37),
                G("91001", "Wien-Favoriten", "Wien", "Wien", 48.16, 16.38),
                G("50101", "Salzburg", "Salzburg-Stadt", "Salzburg", 47.80, 13.04),
                G("31801", "St. Pölten", "St. Pölten-Stadt", "Niederösterreich", 48.20, 15.62),
                G("99901", "Neudorf", "Erfunden", "Niederösterreich", 47.5, 15.5),
                G("99902", "Neudorf", "Erfunden", "Steiermark", 47.1, 15.0),
            ],
            new DateOnly(2026, 1, 1));
        return new WahlAuskunft(Wahlergebnisse.Eingebettet, new OrtResolver(verzeichnis), new StatistikAustriaQuelle(verzeichnis));
    }

    private static JsonElement Json(Teilantwort antwort)
    {
        using var dokument = JsonDocument.Parse(antwort.AlsJson());
        return dokument.RootElement.Clone();
    }

    [Fact]
    public void Gemeinde_ohne_Wahlkarten_nennt_die_Wahlkarten_des_Bezirks()
    {
        var antwort = Auskunft.Ergebnis("Sölden");

        Assert.StartsWith(
            "Sölden (Tirol), Nationalratswahl 2024: ÖVP 48,0 % (2019: 69,4 %), FPÖ 24,7 % (2019: 13,9 %), NEOS 14,1 % (2019: 7,4 %), "
            + "SPÖ 5,0 % (2019: 2,5 %), GRÜNE 3,7 % (2019: 5,0 %), BIER 2,0 %, KPÖ 1,4 % (2019: 0,2 %), übrige zusammen 1,0 %. ",
            antwort.Zusammenfassung);
        Assert.Contains("1.480 in der Gemeinde abgegebene Stimmen bei 2.106 Wahlberechtigten; dazu 1.057 im Bezirk Imst ausgezählte Wahlkartenstimmen", antwort.Zusammenfassung);
        Assert.Contains(WahlAuskunft.Wahlkartenhinweis, antwort.Hinweise);

        var json = Json(antwort);
        Assert.False(json.GetProperty("wahlkarten_enthalten").GetBoolean());
        Assert.False(json.TryGetProperty("wahlbeteiligung_prozent", out _));
        var oevp = json.GetProperty("parteien")[0];
        Assert.Equal("ÖVP", oevp.GetProperty("kurz").GetString());
        Assert.Equal("Karl Nehammer - Die Volkspartei", oevp.GetProperty("name").GetString());
        Assert.Equal(706, oevp.GetProperty("stimmen").GetInt64());
        Assert.Equal(26.3, oevp.GetProperty("prozent_oesterreich").GetDouble());
        Assert.Equal(1057, json.GetProperty("wahlkarten_bezirk").GetProperty("abgegeben").GetInt64());
        Assert.DoesNotContain(json.GetProperty("parteien").EnumerateArray(), p => p.GetProperty("kurz").GetString() == "BGE");
    }

    [Fact]
    public void Statutarstadt_nimmt_die_Bezirkszeile_samt_Wahlkarten()
    {
        var antwort = Auskunft.Ergebnis("Innsbruck", "2019");

        Assert.Contains("Nationalratswahl 2019", antwort.Zusammenfassung);
        Assert.Contains("Wahlbeteiligung 70,6 % (61.175 von 86.625 Wahlberechtigten)", antwort.Zusammenfassung);
        Assert.DoesNotContain(WahlAuskunft.Wahlkartenhinweis, antwort.Hinweise);
        var json = Json(antwort);
        Assert.True(json.GetProperty("wahlkarten_enthalten").GetBoolean());
        Assert.Equal(70.6, json.GetProperty("wahlbeteiligung_prozent").GetDouble());
        Assert.False(json.TryGetProperty("vorwahl", out _));
        Assert.False(json.TryGetProperty("wahlkarten_bezirk", out _));
        Assert.False(json.GetProperty("parteien")[0].TryGetProperty("prozent_vorwahl", out _));
    }

    [Fact]
    public void Wien_als_Ganzes_und_ein_Gemeindebezirk()
    {
        var wien = Json(Auskunft.Ergebnis("Wien"));
        Assert.Equal(1127929, wien.GetProperty("wahlberechtigte").GetInt64());
        Assert.True(wien.GetProperty("wahlkarten_enthalten").GetBoolean());

        var favoriten = Auskunft.Ergebnis("Wien-Favoriten");
        Assert.StartsWith("Wien-Favoriten (Wien), Nationalratswahl 2024: SPÖ", favoriten.Zusammenfassung);
        Assert.Contains("Wahlbeteiligung", favoriten.Zusammenfassung);
    }

    [Fact]
    public void Zusammengelegte_Gemeinde_wird_summiert_und_benannt()
    {
        var antwort = Auskunft.Ergebnis("Fürstenfeld");

        var json = Json(antwort);
        Assert.Equal(8106, json.GetProperty("wahlberechtigte").GetInt64());
        Assert.Contains(antwort.Hinweise, h => h == "Fürstenfeld entstand nach der Wahl aus den Gemeinden Söchau und Fürstenfeld; deren Ergebnisse sind zusammengezählt.");
    }

    [Theory]
    [InlineData(null, "nrw2024")]
    [InlineData("", "nrw2024")]
    [InlineData("2019", "nrw2019")]
    [InlineData("NRW 2019", "nrw2019")]
    [InlineData("Nationalratswahl 2024", "nrw2024")]
    [InlineData("nrw2019", "nrw2019")]
    [InlineData("neueste", "nrw2024")]
    [InlineData("die letzte", "nrw2024")]
    [InlineData("Nationalratswahl", "nrw2024")]
    [InlineData("vorige", "nrw2019")]
    [InlineData("vorletzte Nationalratswahl", "nrw2019")]
    public void Wahl_wird_erkannt(string? eingabe, string id) =>
        Assert.Equal(id, Auskunft.WaehleWahl(eingabe)?.Id);

    [Theory]
    [InlineData("EU-Wahl 2019")]
    [InlineData("Europawahl 2024")]
    [InlineData("Bundespräsidentenwahl 2022")]
    [InlineData("Landtagswahl 2023")]
    [InlineData("Europawahl")]
    [InlineData("EU")]
    [InlineData("BP-Wahl")]
    [InlineData("Gemeinderatswahl")]
    [InlineData("2017")]
    public void Andere_Wahlen_werden_mit_Begruendung_abgelehnt(string wahl)
    {
        var antwort = Auskunft.Ergebnis("Sölden", wahl);

        Assert.StartsWith($"Wahl \"{wahl}\" ist nicht eingebunden. Verfügbar: Nationalratswahl 2024, Nationalratswahl 2019.", antwort.Zusammenfassung);
        Assert.Contains("ohne offene Lizenz", antwort.Zusammenfassung);
    }

    [Fact]
    public void Mehrdeutiger_Ort_liefert_Kandidaten()
    {
        var antwort = Json(Auskunft.Ergebnis("Neudorf"));

        Assert.Equal(2, antwort.GetProperty("kandidaten").GetArrayLength());
        Assert.Equal("Statistik Austria", antwort.GetProperty("quellen")[0].GetProperty("quelle").GetString());
    }

    [Fact]
    public void Quellenvermerk_mit_Lizenz_und_Datensatz()
    {
        var antwort = Json(Auskunft.Ergebnis("Sölden"));

        var quelle = antwort.GetProperty("quellen")[0];
        Assert.Equal("Datenquelle: Bundesministerium für Inneres (BMI)", quelle.GetProperty("vermerk").GetString());
        Assert.Equal("CC BY 4.0", quelle.GetProperty("lizenz").GetString());
        Assert.Equal("https://www.data.gv.at/katalog/dataset/e40e3b00-1a98-4338-acb7-42547e6fee55", quelle.GetProperty("link").GetString());
        Assert.Contains("Datenquelle: Bundesministerium für Inneres (BMI) (CC BY 4.0", antwort.GetProperty("zusammenfassung").GetString());
        Assert.Contains(WahlAuskunft.Hinweis, antwort.GetProperty("hinweise").EnumerateArray().Select(h => h.GetString()));
    }

    [Fact]
    public void Eingebettete_Daten_sind_vollstaendig_und_stimmig()
    {
        var daten = Wahlergebnisse.Eingebettet;

        Assert.Equal(["nrw2024", "nrw2019"], daten.Wahlen.Select(w => w.Id));
        foreach (var wahl in daten.Wahlen)
        {
            var oesterreich = wahl.Gebiete["00000"];
            Assert.Equal(oesterreich.Gueltig, oesterreich.Stimmen.Sum(s => s ?? 0));
            Assert.Equal(oesterreich.Abgegeben, oesterreich.Gueltig + oesterreich.Ungueltig);
            Assert.False(wahl.Gebiete.ContainsKey("62252"));
            Assert.Equal(wahl.Parteien.Count, oesterreich.Stimmen.Count);
        }

        Assert.Equal(1408514, daten.Wahlen[0].Gebiete["00000"].Stimmen[2]);
        Assert.Equal(1789417, daten.Wahlen[1].Gebiete["00000"].Stimmen[0]);
    }
}
