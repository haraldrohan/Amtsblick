using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Amtsblick.Modules.Lawinen.Caaml;

/// <summary>Ergebnis eines Abrufs. <see cref="NichtGeaendert"/>: der Server meldet 304 auf das ETag.</summary>
public sealed record LawinenAbruf(IReadOnlyList<Lawinenbericht> Berichte, string? ETag, bool NichtGeaendert, bool NichtVorhanden);

/// <summary>
/// Holt die Lawinenberichte im Format CAAML v6 (JSON, deutsch) von avalanche.report, je Land eine
/// Datei. Angesprochen werden nur die hier festgelegten Adressen. Mit dem ETag des letzten Abrufs
/// fragt der Client bedingt an, sodass unveränderte Berichte nicht erneut übertragen werden.
/// Wann abgerufen wird, entscheidet der <see cref="LawinenDienst"/>.
/// </summary>
public sealed class LawinenClient(IHttpClientFactory fabrik)
{
    /// <summary>Name des HttpClients und der Quelle im Kontingent-Register.</summary>
    public const string Quelle = "lawinen";

    public const string Basis = "https://avalanche.report/bulletins";

    /// <summary>Aktueller Bericht (<paramref name="tag"/> null) oder Archiv eines Tages.</summary>
    public static string Url(string landcode, DateOnly? tag) => tag is { } t
        ? $"{Basis}/{t:yyyy-MM-dd}/{t:yyyy-MM-dd}_{landcode}_de_CAAMLv6.json"
        : $"{Basis}/latest/{landcode}_de_CAAMLv6.json";

    public async Task<LawinenAbruf> HoleAsync(string landcode, DateOnly? tag, string? etag, CancellationToken ct)
    {
        using var http = fabrik.CreateClient(Quelle);
        using var anfrage = new HttpRequestMessage(HttpMethod.Get, Url(landcode, tag));
        if (etag is not null && EntityTagHeaderValue.TryParse(etag, out var wert))
        {
            anfrage.Headers.IfNoneMatch.Add(wert);
        }

        using var antwort = await http.SendAsync(anfrage, ct);
        if (antwort.StatusCode == HttpStatusCode.NotModified)
        {
            return new LawinenAbruf([], etag, NichtGeaendert: true, NichtVorhanden: false);
        }

        if (antwort.StatusCode == HttpStatusCode.NotFound)
        {
            return new LawinenAbruf([], null, NichtGeaendert: false, NichtVorhanden: true);
        }

        antwort.EnsureSuccessStatusCode();
        await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
        using var dokument = await JsonDocument.ParseAsync(strom, cancellationToken: ct);
        return new LawinenAbruf(
            LawinenberichtParser.Lies(dokument.RootElement),
            antwort.Headers.ETag?.ToString(),
            NichtGeaendert: false,
            NichtVorhanden: false);
    }

    public static bool IstAbruffehler(Exception fehler) =>
        fehler is HttpRequestException or TaskCanceledException or JsonException
            or KeyNotFoundException or FormatException or InvalidOperationException;
}
