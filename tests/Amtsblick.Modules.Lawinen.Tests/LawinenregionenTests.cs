using Amtsblick.Core.Ort;
using Amtsblick.Modules.Lawinen.Caaml;
using Amtsblick.Tests;

namespace Amtsblick.Modules.Lawinen.Tests;

public class LawinenregionenTests
{
    private static readonly Lawinenregionen Regionen = Lawinenregionen.Eingebettet;

    private static Gemeinde Gemeinde(string gkz) => Lawinenumgebung.Gemeinden().Single(g => g.Gkz == gkz);

    [Theory]
    [InlineData("Tirol", Lawinenumgebung.Tirol, 40)]
    [InlineData("Kärnten", Lawinenumgebung.Kaernten, 28)]
    public void Regionen_passen_genau_zu_den_Berichten_des_Landes(string land, string code, int anzahl)
    {
        var imLand = Regionen.Alle.Where(r => r.Land == land).Select(r => r.Id).ToHashSet();
        var inBerichten = LawinenberichtParser.Lies(Fixture.Json($"{code}_de_CAAMLv6.json"))
            .SelectMany(b => b.Regionen)
            .Select(r => r.Id)
            .Where(id => id.StartsWith(code, StringComparison.Ordinal))
            .ToHashSet();

        Assert.Equal(anzahl, imLand.Count);
        Assert.Equal(imLand.Order(), inBerichten.Order());
        Assert.Equal(code, Lawinenregionen.Landcode(land));
    }

    [Theory]
    [InlineData("70101", "AT-07-04-01")]
    [InlineData("70220", "AT-07-21")]
    [InlineData("70621", "AT-07-10")]
    [InlineData("70716", "AT-07-27")]
    public void Groesster_Anteil_und_alle_Regionen_im_eigenen_Land(string gkz, string groesste)
    {
        var anteile = Regionen.Fuer(Gemeinde(gkz));

        Assert.Equal(groesste, anteile[0].Region.Id);
        Assert.All(anteile, a => Assert.StartsWith("AT-07-", a.Region.Id));
        Assert.InRange(anteile.Sum(a => a.Anteil), 0.9, 1.0001);
    }

    [Theory]
    [InlineData("20101")]
    [InlineData("50618")]
    public void Gemeinden_ausserhalb_der_Lawinenregionen(string gkz) => Assert.Empty(Regionen.Fuer(Gemeinde(gkz)));

    [Fact]
    public void Heiligenblut_liegt_in_mehreren_Regionen_mit_geschaetzten_Anteilen()
    {
        var anteile = Regionen.Fuer(Gemeinde("20610"));

        Assert.True(anteile.Count >= 2);
        Assert.All(anteile, a => Assert.StartsWith("AT-02-", a.Region.Id));
        Assert.Equal(anteile.OrderByDescending(a => a.Anteil), anteile);
        Assert.InRange(anteile.Sum(a => a.Anteil), 0.9, 1.0001);
        Assert.All(anteile, a => Assert.True(a.Anteil >= 0.05));
    }

    [Fact]
    public void Koordinate_liegt_in_genau_einer_Region()
    {
        Assert.Equal("AT-07-14-02", Regionen.An(new Koordinate(47.0, 11.0))?.Id);
        Assert.Null(Regionen.An(new Koordinate(48.2, 16.37)));
    }

    [Fact]
    public void Suche_nach_Regionsnamen()
    {
        Assert.Equal("AT-07-22", Assert.Single(Regionen.Suche("Stubaier Alpen Mitte")).Id);
        Assert.Equal(3, Regionen.Suche("Karawanken").Count);
        Assert.Equal(["Kärnten", "Tirol"], Regionen.Suche("Glocknergruppe").Select(r => r.Land).Order());

        // Genauer Name geht vor Teiltreffer ("Kreuzeckgruppe Osttirol").
        Assert.Equal("AT-02-09", Assert.Single(Regionen.Suche("Kreuzeckgruppe")).Id);
        Assert.Empty(Regionen.Suche("Al"));
        Assert.Empty(Regionen.Suche("Wienerwald"));
    }
}
