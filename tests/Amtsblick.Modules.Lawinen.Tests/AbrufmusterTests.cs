using System.Net;
using static Amtsblick.Modules.Lawinen.Tests.Lawinenumgebung;

namespace Amtsblick.Modules.Lawinen.Tests;

public class AbrufmusterTests
{
    [Fact]
    public async Task Gleichzeitige_Aufrufe_teilen_sich_einen_Abruf_je_Land()
    {
        var umgebung = new Lawinenumgebung { Sperre = new TaskCompletionSource() };

        var aufrufe = Enumerable.Range(0, 20)
            .SelectMany(_ => new[] { umgebung.Auskunft.LageAsync("Sölden"), umgebung.Auskunft.LageAsync("Heiligenblut") })
            .ToList();
        umgebung.Sperre.SetResult();
        await Task.WhenAll(aufrufe);

        Assert.Equal(1, umgebung.Netz.Anzahl($"latest/{Tirol}"));
        Assert.Equal(1, umgebung.Netz.Anzahl($"latest/{Kaernten}"));
        Assert.Equal(2, umgebung.Netz.Anfragen.Count);
    }

    [Fact]
    public async Task Aktueller_Bericht_hoechstens_alle_10_Minuten_dann_bedingt_mit_ETag()
    {
        var umgebung = new Lawinenumgebung();
        await umgebung.Auskunft.LageAsync("Sölden");

        umgebung.Zeit.Advance(TimeSpan.FromMinutes(9));
        await umgebung.Auskunft.LageAsync("Innsbruck");
        Assert.Single(umgebung.Netz.Anfragen);

        umgebung.Zeit.Advance(TimeSpan.FromMinutes(2));
        var antwort = Json(await umgebung.Auskunft.LageAsync("Sölden"));

        // Das ETag passt: 304, die Berichte bleiben, der Abrufzeitpunkt wird erneuert.
        Assert.Equal(2, umgebung.Netz.Anfragen.Count);
        Assert.Equal("2026-12-13T10:15+01:00", antwort.GetProperty("stand_abruf").GetString());
        Assert.True(antwort.GetProperty("berichte").GetArrayLength() > 0);
        Assert.Equal(umgebung.Zeit.GetUtcNow(), umgebung.Dienst.LetzterAbruf(Tirol));
    }

    [Fact]
    public async Task Bei_Fehler_bleibt_der_letzte_Stand_mit_Hinweis_und_es_wird_nach_2_Minuten_erneut_versucht()
    {
        var umgebung = new Lawinenumgebung();
        await umgebung.Auskunft.LageAsync("Sölden");

        umgebung.Status[Tirol] = HttpStatusCode.ServiceUnavailable;
        umgebung.Zeit.Advance(TimeSpan.FromMinutes(11));
        var antwort = Json(await umgebung.Auskunft.LageAsync("Sölden"));

        Assert.True(antwort.GetProperty("veraltet").GetBoolean());
        Assert.Contains(Hinweise(antwort), h => h.StartsWith("Veraltet:") && h.Contains("13.12. 10:04"));
        Assert.Contains("Lawinengefahr 3 – erheblich", antwort.GetProperty("zusammenfassung").GetString());

        var anfragen = umgebung.Netz.Anfragen.Count;
        await umgebung.Auskunft.LageAsync("Sölden");
        Assert.Equal(anfragen, umgebung.Netz.Anfragen.Count);

        umgebung.Status.Clear();
        umgebung.ETag = "\"neu\"";
        umgebung.Zeit.Advance(TimeSpan.FromMinutes(2));
        antwort = Json(await umgebung.Auskunft.LageAsync("Sölden"));
        Assert.False(antwort.GetProperty("veraltet").GetBoolean());
    }

    [Fact]
    public async Task Ohne_jeden_Stand_meldet_die_Antwort_den_Ausfall()
    {
        var umgebung = new Lawinenumgebung();
        umgebung.Status[Kaernten] = HttpStatusCode.InternalServerError;

        var antwort = await umgebung.Auskunft.LageAsync("Heiligenblut");

        Assert.Contains("Lawinenbericht derzeit nicht verfügbar", antwort.Zusammenfassung);
        Assert.Contains(LawinenAuskunft.Hinweis, antwort.Hinweise);
    }

    [Fact]
    public async Task Abgeschaltetes_Modul_ruft_nichts_ab()
    {
        var umgebung = new Lawinenumgebung(istAktiv: () => false);

        var antwort = await umgebung.Auskunft.LageAsync("Sölden");

        Assert.Empty(umgebung.Netz.Anfragen);
        Assert.Contains("abgeschaltet", antwort.Zusammenfassung);
    }

    [Fact]
    public async Task Archivtage_werden_einzeln_geholt_und_6_Stunden_gehalten()
    {
        var umgebung = new Lawinenumgebung();

        await umgebung.Auskunft.LageAsync("Sölden", "2026-12-10");
        umgebung.Zeit.Advance(TimeSpan.FromHours(5));
        await umgebung.Auskunft.LageAsync("Innsbruck", "10.12.2026");

        Assert.Equal(1, umgebung.Netz.Anzahl("/2026-12-10/2026-12-10_AT-07_de_CAAMLv6.json"));
    }
}
