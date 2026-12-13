using System.Collections.Concurrent;
using System.Text.Json;
using Amtsblick.Core;
using Amtsblick.Core.Cache;
using Amtsblick.Core.Ort;
using Amtsblick.Modules.Wetter.GeoSphere;
using Microsoft.Extensions.Logging;

namespace Amtsblick.Modules.Wetter;

/// <summary>Ergebnis eines Schnee-Abrufs.</summary>
/// <param name="Wert">Null, wenn weder Upstream noch Cache etwas liefern.</param>
/// <param name="Veraltet">Der letzte Abruf ist gescheitert; der Wert ist der Stand davor.</param>
/// <param name="NurCache">Kontingent fast ausgeschöpft: es wurde bewusst nicht angefragt.</param>
public sealed record Schneestand<T>(T? Wert, DateTimeOffset? Abgerufen, string? Fehler, bool Veraltet, bool NurCache)
    where T : class;

/// <summary>
/// Schneedaten der GeoSphere: Modell SNOWGRID je Punkt (auf 0,01° gerundet) und Messungen der
/// Klimastationen. Teilt Client, Anfragetakt und Kontingentschutz mit dem <see cref="WetterDienst"/>;
/// abgerufen wird nur auf einen Tool-Aufruf hin.
/// </summary>
public sealed class SchneeDienst(GeoSphereClient client, WetterDienst wetter, TimeProvider zeit, ILogger<SchneeDienst>? log = null)
{
    /// <summary>Tage SNOWGRID rückwärts ab heute; der jüngste Modellwert ist meist der des Vortags.</summary>
    public const int ModellTage = 7;

    /// <summary>Tage Stationsmessungen rückwärts ab heute.</summary>
    public const int MessTage = 3;

    public static readonly TimeSpan StationenTtl = TimeSpan.FromHours(24);
    public static readonly TimeSpan Fehlerpause = TimeSpan.FromMinutes(2);

    private readonly TtlCache<(Koordinate Punkt, DateOnly Heute), Schneestand<Schneemodell>> _modell = new(zeit, maxEintraege: 2000);
    private readonly TtlCache<(string Stationen, DateOnly Heute), Schneestand<IReadOnlyDictionary<string, IReadOnlyList<SchneemessungTag>>>> _messungen = new(zeit, maxEintraege: 2000);
    private readonly TtlCache<string, Schneestand<IReadOnlyList<Messstation>>> _stationen = new(zeit, maxEintraege: 1);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _letzterAbruf = new();

    public DateTimeOffset? LetzterAbruf(Ressource ressource) =>
        _letzterAbruf.TryGetValue(ressource.Id, out var z) ? z : null;

    public DateOnly Heute => DateOnly.FromDateTime(Zeit.Lokal(zeit.GetUtcNow()).DateTime);

    public Task<Schneestand<Schneemodell>> ModellAsync(Koordinate punkt, CancellationToken ct = default)
    {
        punkt = punkt.Gerundet(2);
        var heute = Heute;
        return HoleAsync(
            _modell, (punkt, heute), Ressource.Schneemodell, Ressource.Schneemodell.Ttl,
            abbruch => client.HoleSchneemodellAsync(punkt, heute.AddDays(-ModellTage), heute, abbruch), ct);
    }

    public Task<Schneestand<IReadOnlyList<Messstation>>> StationenAsync(CancellationToken ct = default) =>
        HoleAsync(_stationen, "alle", Ressource.Klimastationen, StationenTtl, client.HoleKlimastationenAsync, ct);

    public Task<Schneestand<IReadOnlyDictionary<string, IReadOnlyList<SchneemessungTag>>>> MessungenAsync(
        IReadOnlyCollection<string> stationen, CancellationToken ct = default)
    {
        var heute = Heute;
        var schluessel = string.Join(',', stationen.Order(StringComparer.Ordinal));
        return HoleAsync(
            _messungen, (schluessel, heute), Ressource.Klimastationen, Ressource.Klimastationen.Ttl,
            abbruch => client.HoleSchneemessungenAsync(stationen, heute.AddDays(-MessTage), heute, abbruch), ct);
    }

    private async Task<Schneestand<T>> HoleAsync<TKey, T>(
        TtlCache<TKey, Schneestand<T>> cache, TKey schluessel, Ressource ressource, TimeSpan ttl,
        Func<CancellationToken, Task<T>> laden, CancellationToken ct)
        where TKey : notnull
        where T : class
    {
        var alt = cache.Lies(schluessel);
        if (wetter.KontingentKnapp && (alt is null || !cache.IstFrisch(alt)))
        {
            return alt?.Wert is { Wert: not null } stand
                ? stand with { NurCache = true, Veraltet = true }
                : new Schneestand<T>(null, null, "Anfragekontingent fast ausgeschöpft und kein Stand im Cache.", false, NurCache: true);
        }

        var eintrag = await cache.HoleAsync(schluessel, async abbruch =>
        {
            var vorher = cache.Lies(schluessel)?.Wert;
            try
            {
                var wert = await laden(abbruch);
                var jetzt = zeit.GetUtcNow();
                _letzterAbruf[ressource.Id] = jetzt;
                return (new Schneestand<T>(wert, jetzt, null, false, false), ttl);
            }
            catch (Exception fehler) when (IstAbruffehler(fehler))
            {
                // Ohne Koordinate: Logs sollen keine abgefragten Orte enthalten.
                log?.LogWarning("Abruf von {Ressource} gescheitert: {Fehler}", ressource.Id, fehler.Message);
                return (vorher is { Wert: not null }
                    ? vorher with { Fehler = fehler.Message, Veraltet = true }
                    : new Schneestand<T>(null, null, $"GeoSphere nicht erreichbar ({fehler.Message}).", false, false), Fehlerpause);
            }
        }, ct);

        return eintrag.Wert;
    }

    private static bool IstAbruffehler(Exception fehler) =>
        fehler is HttpRequestException or TaskCanceledException or JsonException
            or KeyNotFoundException or FormatException or InvalidOperationException or IndexOutOfRangeException;
}
