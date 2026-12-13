using System.Collections.Concurrent;
using Amtsblick.Core.Cache;
using Amtsblick.Modules.Lawinen.Caaml;
using Microsoft.Extensions.Logging;

namespace Amtsblick.Modules.Lawinen;

/// <summary>Berichte eines Landes für den aktuellen Stand oder einen Archivtag.</summary>
/// <param name="Abgerufen">Letzter erfolgreicher Abruf; null, wenn es noch keinen gab.</param>
/// <param name="Veraltet">Der letzte Abrufversuch ist gescheitert; die Berichte sind der Stand davor.</param>
/// <param name="NichtVorhanden">Der Warndienst hat für diesen Tag keine Datei (z. B. außerhalb der Saison).</param>
public sealed record Berichtsstand(
    IReadOnlyList<Lawinenbericht> Berichte,
    DateTimeOffset? Abgerufen,
    string? ETag,
    string? Fehler,
    bool Veraltet,
    bool NichtVorhanden,
    bool Abgeschaltet = false);

/// <summary>
/// Hält die Lawinenberichte je Land und Tag. Abgerufen wird nur auf einen Tool-Aufruf hin, für den
/// aktuellen Bericht höchstens alle 10 Minuten, für Archivtage höchstens alle 6 Stunden; gleichzeitige
/// Aufrufe teilen sich einen Abruf. Nach Ablauf wird mit dem ETag bedingt nachgefragt, denn
/// Lawinenberichte können jederzeit aktualisiert werden (Fair-Use-Richtlinie von lawinen.report).
/// </summary>
public sealed class LawinenDienst(LawinenClient client, TimeProvider zeit, Func<bool>? istAktiv = null, ILogger<LawinenDienst>? log = null)
{
    public static readonly TimeSpan AbstandAktuell = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AbstandArchiv = TimeSpan.FromHours(6);
    public static readonly TimeSpan Fehlerpause = TimeSpan.FromMinutes(2);

    private readonly TtlCache<(string Land, DateOnly? Tag), Berichtsstand> _cache = new(zeit, maxEintraege: 200);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _letzterAbruf = new();

    /// <summary>Letzter erfolgreicher Abruf je Landescode, für das Tool <c>quellen</c> und /health.</summary>
    public DateTimeOffset? LetzterAbruf(string landcode) =>
        _letzterAbruf.TryGetValue(landcode, out var z) ? z : null;

    public async Task<Berichtsstand> HoleAsync(string landcode, DateOnly? tag, CancellationToken ct = default)
    {
        if (istAktiv is not null && !istAktiv())
        {
            return new Berichtsstand([], null, null, "Das Modul Lawinen ist per Konfiguration abgeschaltet.", false, false, Abgeschaltet: true);
        }

        var schluessel = (landcode, tag);
        var eintrag = await _cache.HoleAsync(schluessel, async _ =>
        {
            var alt = _cache.Lies(schluessel)?.Wert;
            var abstand = tag is null ? AbstandAktuell : AbstandArchiv;
            try
            {
                var abruf = await client.HoleAsync(landcode, tag, alt?.ETag, CancellationToken.None);
                var jetzt = zeit.GetUtcNow();
                _letzterAbruf[landcode] = jetzt;
                var stand = abruf switch
                {
                    { NichtGeaendert: true } when alt is not null => alt with { Abgerufen = jetzt, Fehler = null, Veraltet = false },
                    { NichtVorhanden: true } => new Berichtsstand([], jetzt, null, null, false, NichtVorhanden: true),
                    _ => new Berichtsstand(abruf.Berichte, jetzt, abruf.ETag, null, false, false),
                };
                return (stand, abstand);
            }
            catch (Exception fehler) when (LawinenClient.IstAbruffehler(fehler))
            {
                log?.LogWarning("Abruf des Lawinenberichts {Land} gescheitert: {Fehler}", landcode, fehler.Message);
                var meldung = $"Abruf des Lawinenberichts fehlgeschlagen ({fehler.Message}).";
                var stand = alt is { Abgerufen: not null }
                    ? alt with { Fehler = meldung, Veraltet = true }
                    : new Berichtsstand([], null, null, meldung, false, false);
                return (stand, Fehlerpause);
            }
        }, ct);

        return eintrag.Wert;
    }
}
