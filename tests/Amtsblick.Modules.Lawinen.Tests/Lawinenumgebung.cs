using System.Net;
using System.Text.Json;
using Amtsblick.Core;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;
using Amtsblick.Modules.Lawinen.Caaml;
using Amtsblick.Tests;
using Microsoft.Extensions.Time.Testing;

namespace Amtsblick.Modules.Lawinen.Tests;

/// <summary>
/// Lawinen-Modul mit den gespeicherten Berichten von lawinen.report statt Netz. Die Uhr steht auf dem
/// Zeitpunkt, zu dem die Fixtures geholt wurden (13. Dezember 2026, 09:04 UTC = 10:04 Ortszeit); die
/// Berichte gelten für den 13. Dezember.
/// </summary>
public sealed class Lawinenumgebung
{
    public const string Tirol = "AT-07";
    public const string Kaernten = "AT-02";
    public static readonly DateOnly Berichtstag = new(2026, 12, 13);

    private static readonly Dictionary<string, string> Bezirke = new()
    {
        ["201"] = "Klagenfurt Stadt",
        ["206"] = "Spittal an der Drau",
        ["506"] = "Zell am See",
        ["701"] = "Innsbruck-Stadt",
        ["702"] = "Imst",
        ["706"] = "Landeck",
        ["707"] = "Lienz",
    };

    public Lawinenumgebung(Func<bool>? istAktiv = null)
    {
        Zeit = new FakeTimeProvider(new DateTimeOffset(2026, 12, 13, 9, 4, 0, TimeSpan.Zero));
        Netz = new AufzeichnenderHandler(AntworteAsync);
        var verzeichnis = new GemeindeVerzeichnis(Gemeinden(), new DateOnly(2026, 1, 1));
        Dienst = new LawinenDienst(new LawinenClient(new FesteFabrik(Netz)), Zeit, istAktiv);
        Auskunft = new LawinenAuskunft(Dienst, Lawinenregionen.Eingebettet, new OrtResolver(verzeichnis), new StatistikAustriaQuelle(verzeichnis), Zeit);
        Orte = new OrtResolver(verzeichnis);
    }

    public FakeTimeProvider Zeit { get; }
    public AufzeichnenderHandler Netz { get; }
    public LawinenDienst Dienst { get; }
    public LawinenAuskunft Auskunft { get; }
    public OrtResolver Orte { get; }

    /// <summary>Antwortstatus je Landescode; Standard 200 mit der Fixture.</summary>
    public Dictionary<string, HttpStatusCode> Status { get; } = [];

    /// <summary>Antwortet auf If-None-Match mit 304, wenn das ETag passt.</summary>
    public string ETag { get; set; } = "\"abc\"";

    /// <summary>Verschiebt die Berichte in Archivdateien um so viele Tage gegenüber dem Ordnerdatum.</summary>
    public int ArchivVersatz { get; set; }

    /// <summary>Hält die Antwort zurück, bis die Aufgabe abgeschlossen wird.</summary>
    public TaskCompletionSource? Sperre { get; set; }

    public static List<Gemeinde> Gemeinden() =>
        GemeindeImport.LiesGemeinden(Fixture.Json("gemeinden-lawinen.geojson"), Bezirke);

    public static JsonElement Json(Teilantwort antwort)
    {
        using var dokument = JsonDocument.Parse(antwort.AlsJson());
        return dokument.RootElement.Clone();
    }

    public static List<string> Hinweise(JsonElement antwort) =>
        antwort.GetProperty("hinweise").EnumerateArray().Select(h => h.GetString()!).ToList();

    /// <summary>Die Fixture eines Landes, um <paramref name="tage"/> Tage verschoben (für Archivtage).</summary>
    public static string Bericht(string land, int tage = 0)
    {
        var json = Fixture.Text($"{land}_de_CAAMLv6.json");
        if (tage == 0)
        {
            return json;
        }

        return System.Text.RegularExpressions.Regex.Replace(
            json,
            @"2026-12-1[23]",
            m => DateOnly.Parse(m.Value).AddDays(tage).ToString("yyyy-MM-dd"));
    }

    private async Task<HttpResponseMessage> AntworteAsync(HttpRequestMessage anfrage)
    {
        var url = anfrage.RequestUri!.ToString();
        var land = url.Contains(Tirol) ? Tirol : url.Contains(Kaernten) ? Kaernten : throw new InvalidOperationException(url);
        if (Sperre is { } sperre)
        {
            await sperre.Task;
        }

        if (Status.TryGetValue(land, out var status) && status != HttpStatusCode.OK)
        {
            return new HttpResponseMessage(status);
        }

        if (anfrage.Headers.IfNoneMatch.Any(e => e.Tag == ETag))
        {
            return new HttpResponseMessage(HttpStatusCode.NotModified);
        }

        string json;
        if (url.Contains("/latest/"))
        {
            json = Bericht(land);
        }
        else
        {
            var tag = DateOnly.Parse(url.Split('/')[^2]);
            var abstand = tag.DayNumber - Berichtstag.DayNumber;
            if (abstand > 0)
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            json = Bericht(land, abstand + ArchivVersatz);
        }

        var antwort = Fixture.Antwort(json);
        antwort.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(ETag);
        return antwort;
    }
}
