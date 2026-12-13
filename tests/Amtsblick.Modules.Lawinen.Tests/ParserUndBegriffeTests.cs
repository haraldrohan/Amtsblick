using System.Text.Json;
using Amtsblick.Modules.Lawinen.Caaml;
using Amtsblick.Tests;

namespace Amtsblick.Modules.Lawinen.Tests;

public class ParserUndBegriffeTests
{
    [Fact]
    public void Liest_die_Berichte_von_Tirol_samt_Gueltigkeit_Stufen_und_Problemen()
    {
        var berichte = LawinenberichtParser.Lies(Fixture.Json("AT-07_de_CAAMLv6.json"));

        Assert.Equal(5, berichte.Count);
        Assert.All(berichte, b => Assert.Equal(Lawinenumgebung.Berichtstag, b.Tag));
        Assert.All(berichte, b => Assert.True(b.Unplanmaessig));
        var stubai = Assert.Single(berichte, b => b.Gilt("AT-07-22"));
        Assert.Equal(
            "3 – erheblich oberhalb der Waldgrenze, 2 – mäßig unterhalb der Waldgrenze",
            Begriffe.Stufentext(stubai.Gefahrenstufen));
        Assert.Equal("Altschnee", Begriffe.Problem(Assert.Single(stubai.Probleme).Typ));
        Assert.Contains(berichte, b => b.Gilt("IT-32-BZ-10"));
    }

    [Fact]
    public void Hoehengrenzen_in_Metern_und_Berichte_ohne_Hoehe()
    {
        var berichte = LawinenberichtParser.Lies(Fixture.Json("AT-02_de_CAAMLv6.json"));

        var glockner = Assert.Single(berichte, b => b.Gilt("AT-02-01-01"));
        Assert.Equal("3 – erheblich oberhalb 2400 m, 2 – mäßig unterhalb 2400 m", Begriffe.Stufentext(glockner.Gefahrenstufen));
        var karawanken = Assert.Single(berichte, b => b.Gilt("AT-02-09"));
        Assert.Equal("1 – gering", Begriffe.Stufentext(karawanken.Gefahrenstufen));
        Assert.Empty(Assert.Single(berichte, b => b.Gilt("AT-02-19")).Probleme);
    }

    [Fact]
    public void Texte_bleiben_bis_auf_die_Zeilenumbrueche_unveraendert()
    {
        var wurzel = Fixture.Json("AT-07_de_CAAMLv6.json");
        var roh = wurzel.GetProperty("bulletins")[0].GetProperty("snowpackStructure").GetProperty("comment").GetString()!;
        var bericht = LawinenberichtParser.Lies(wurzel)[0];

        Assert.Contains("<br/>", roh);
        Assert.DoesNotContain("<br", bericht.Schneedecke);
        Assert.Equal(
            Normalisiert(roh.Replace("<br/>", " ")),
            Normalisiert(bericht.Schneedecke!));

        static string Normalisiert(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Ohne_bulletins_ist_die_Antwort_kein_Lawinenbericht()
    {
        using var dokument = JsonDocument.Parse("""{"type":"FeatureCollection"}""");
        Assert.Throws<FormatException>(() => LawinenberichtParser.Lies(dokument.RootElement));
    }

    [Fact]
    public void Hoehenangaben_als_Zahl_werden_gelesen()
    {
        using var dokument = JsonDocument.Parse("""
            {"bulletins":[{"bulletinID":"x","publicationTime":"2026-12-12T16:00:00Z",
              "validTime":{"startTime":"2026-12-12T16:00:00Z","endTime":"2026-12-13T16:00:00Z"},
              "regions":[{"regionID":"AT-07-01","name":"Allgäuer Alpen Ost"}],
              "dangerRatings":[{"mainValue":"high","elevation":{"lowerBound":2000},"validTimePeriod":"later"}]}]}
            """);

        var stufe = Assert.Single(LawinenberichtParser.Lies(dokument.RootElement)[0].Gefahrenstufen);
        Assert.Equal("2000", stufe.Untergrenze);
        Assert.Equal("4 – groß oberhalb 2000 m nachmittags", Begriffe.Stufentext([stufe]));
    }

    [Theory]
    [InlineData("low", 1, "gering")]
    [InlineData("moderate", 2, "mäßig")]
    [InlineData("considerable", 3, "erheblich")]
    [InlineData("high", 4, "groß")]
    [InlineData("very_high", 5, "sehr groß")]
    [InlineData("no_snow", 0, "kein Schnee")]
    [InlineData("no_rating", 0, "keine Beurteilung")]
    public void Gefahrenstufen(string code, int stufe, string name)
    {
        Assert.Equal(stufe, Begriffe.Stufe(code));
        Assert.Equal(name, Begriffe.Stufenname(code));
    }

    [Theory]
    [InlineData("new_snow", "Neuschnee")]
    [InlineData("wind_slab", "Triebschnee")]
    [InlineData("persistent_weak_layers", "Altschnee")]
    [InlineData("wet_snow", "Nassschnee")]
    [InlineData("gliding_snow", "Gleitschnee")]
    public void Lawinenprobleme(string code, string name) => Assert.Equal(name, Begriffe.Problem(code));

    [Theory]
    [InlineData("N", "N")]
    [InlineData("NE", "NO")]
    [InlineData("E", "O")]
    [InlineData("SE", "SO")]
    [InlineData("SW", "SW")]
    public void Expositionen_auf_Deutsch(string code, string deutsch) => Assert.Equal(deutsch, Begriffe.Exposition(code));

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("treeline", null, "oberhalb der Waldgrenze")]
    [InlineData(null, "2400", "unterhalb 2400 m")]
    [InlineData("2000", "2600", "2000 bis 2600 m")]
    [InlineData("treeline", "2600", "zwischen Waldgrenze und 2600 m")]
    public void Hoehenbereiche(string? unten, string? oben, string? text) => Assert.Equal(text, Begriffe.Hoehenbereich(unten, oben));
}
