using System.Text.Json;
using Amtsblick.Core.Kontingent;
using Amtsblick.Core.Ort;

namespace Amtsblick.Modules.Wetter.GeoSphere;

/// <summary>HTTP-Zugriff auf die GeoSphere Dataset API. Jede Anfrage läuft durch den <see cref="Anfragetakt"/>.</summary>
public sealed class GeoSphereClient(IHttpClientFactory fabrik, Anfragetakt takt)
{
    /// <summary>Name des HttpClients und zugleich der Quelle im Kontingent-Register.</summary>
    public const string Quelle = "geosphere";

    public const string Basis = "https://dataset.api.hub.geosphere.at/v1/";

    public Anfragetakt Takt => takt;

    public async Task<Metadaten> HoleMetadatenAsync(Ressource ressource, CancellationToken ct)
    {
        using var dokument = await HoleAsync($"{Basis}{ressource.Pfad}/metadata", ct);
        return GeoSphereParser.LiesMetadaten(dokument.RootElement);
    }

    public async Task<Zeitreihe> HoleZeitreiheAsync(Ressource ressource, Koordinate punkt, CancellationToken ct)
    {
        var url = $"{Basis}{ressource.Pfad}?lat_lon={punkt}&parameters={string.Join(',', ressource.Parameter)}&output_format=geojson";
        using var dokument = await HoleAsync(url, ct);
        return GeoSphereParser.LiesZeitreihe(dokument.RootElement);
    }

    /// <summary>Tageswerte von SNOWGRID-CL am Rasterpunkt der Koordinate, von bis einschließlich bis.</summary>
    public async Task<Schneemodell> HoleSchneemodellAsync(Koordinate punkt, DateOnly von, DateOnly bis, CancellationToken ct)
    {
        var url = $"{Basis}{Ressource.Schneemodell.Pfad}?lat_lon={punkt}&parameters={string.Join(',', Ressource.Schneemodell.Parameter)}"
            + $"&start={von:yyyy-MM-dd}&end={bis:yyyy-MM-dd}&output_format=geojson";
        using var dokument = await HoleAsync(url, ct);
        return SchneeParser.LiesModell(dokument.RootElement);
    }

    public async Task<IReadOnlyList<Messstation>> HoleKlimastationenAsync(CancellationToken ct)
    {
        using var dokument = await HoleAsync($"{Basis}{Ressource.Klimastationen.Pfad}/metadata", ct);
        return SchneeParser.LiesStationen(dokument.RootElement);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<SchneemessungTag>>> HoleSchneemessungenAsync(
        IEnumerable<string> stationen, DateOnly von, DateOnly bis, CancellationToken ct)
    {
        var url = $"{Basis}{Ressource.Klimastationen.Pfad}?parameters={string.Join(',', Ressource.Klimastationen.Parameter)}"
            + $"&station_ids={string.Join(',', stationen)}&start={von:yyyy-MM-dd}&end={bis:yyyy-MM-dd}&output_format=geojson";
        using var dokument = await HoleAsync(url, ct);
        return SchneeParser.LiesMessungen(dokument.RootElement);
    }

    private async Task<JsonDocument> HoleAsync(string url, CancellationToken ct)
    {
        await takt.WarteAsync(ct);
        using var http = fabrik.CreateClient(Quelle);
        using var antwort = await http.GetAsync(url, ct);
        antwort.EnsureSuccessStatusCode();
        await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(strom, cancellationToken: ct);
    }
}
