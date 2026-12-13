using System.Net;
using System.Text.Json;
using Amtsblick.Core;
using Amtsblick.Core.Http;
using Amtsblick.Core.Kontingent;
using Amtsblick.Core.Ort;
using Amtsblick.Core.Quellen;
using Amtsblick.Modules.Wetter.GeoSphere;
using Amtsblick.Tests;
using Microsoft.Extensions.Time.Testing;

namespace Amtsblick.Modules.Wetter.Tests;

/// <summary>
/// Schneelage mit gespeicherten Antworten der GeoSphere (geholt am 13. Dezember 2026). Die Uhr steht auf
/// 13.12.2026, 14:30 UTC. Das Modell liefert die Reihe von Sölden für jeden Punkt; die Stationsliste
/// enthält nur Tirol, die Messungen nur Stationen rund um Sölden und Innsbruck.
/// </summary>
public sealed class Schneeumgebung
{
    public const string Modell = "snowgrid_cl-v2-1d-1km?";
    public const string Stationen = "klima-v2-1d/metadata";
    public const string Messungen = "klima-v2-1d?";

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

    public Schneeumgebung()
    {
        Netz = new AufzeichnenderHandler(Antworte);
        Kontingent = new KontingentRegister(Zeit);
        var takt = new Anfragetakt(Zeit, proSekunde: 100);
        var client = new GeoSphereClient(
            new FesteFabrik(new KontingentHandler(Kontingent, GeoSphereClient.Quelle) { InnerHandler = Netz }), takt);
        var verzeichnis = new GemeindeVerzeichnis(
            GemeindeImport.LiesGemeinden(Fixture.Json("gemeinden-lawinen.geojson"), Bezirke), new DateOnly(2026, 1, 1));
        Dienst = new SchneeDienst(client, new WetterDienst(client, Kontingent, takt, Zeit), Zeit);
        Auskunft = new SchneeAuskunft(new OrtResolver(verzeichnis), Dienst, new StatistikAustriaQuelle(verzeichnis));
    }

    public FakeTimeProvider Zeit { get; } = new(new DateTimeOffset(2026, 12, 13, 14, 30, 0, TimeSpan.Zero));
    public AufzeichnenderHandler Netz { get; }
    public KontingentRegister Kontingent { get; }
    public SchneeDienst Dienst { get; }
    public SchneeAuskunft Auskunft { get; }

    public HttpStatusCode ModellStatus { get; set; } = HttpStatusCode.OK;
    public HttpStatusCode MessStatus { get; set; } = HttpStatusCode.OK;
    public int? RestStunde { get; set; }

    public static JsonElement Json(Teilantwort antwort)
    {
        using var dokument = JsonDocument.Parse(antwort.AlsJson());
        return dokument.RootElement.Clone();
    }

    private HttpResponseMessage Antworte(HttpRequestMessage anfrage)
    {
        var url = anfrage.RequestUri!.ToString();
        var (status, datei) = url switch
        {
            _ when url.Contains(Modell) => (ModellStatus, "snowgrid_cl-v2-1d-1km.soelden.json"),
            _ when url.Contains(Stationen) => (MessStatus, "klima-v2-1d.metadata.json"),
            _ when url.Contains(Messungen) => (MessStatus, "klima-v2-1d.tirol.json"),
            _ => throw new InvalidOperationException($"Unerwartete Anfrage: {url}"),
        };
        if (status != HttpStatusCode.OK)
        {
            return new HttpResponseMessage(status);
        }

        var antwort = Fixture.Antwort(Fixture.Text(datei));
        if (RestStunde is { } rest)
        {
            antwort.Headers.Add("x-ratelimit-remaining-hour", rest.ToString());
            antwort.Headers.Add("x-ratelimit-limit-hour", "240");
            antwort.Headers.Add("x-ratelimit-remaining-second", "4");
        }

        return antwort;
    }
}
