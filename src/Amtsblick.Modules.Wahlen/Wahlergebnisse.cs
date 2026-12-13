using System.Text.Json;

namespace Amtsblick.Modules.Wahlen;

public sealed record Partei(string Kurz, string Name);

/// <summary>Ergebnis eines Gebiets (Österreich, Land, Bezirk, Gemeinde oder Wahlkartenzeile eines Bezirks).</summary>
/// <param name="Stimmen">Stimmen je Partei in der Reihenfolge von <see cref="Wahl.Parteien"/>; null, wenn die Partei dort nicht kandidierte.</param>
public sealed record Gebietsergebnis(
    string Kennung,
    string Name,
    long Wahlberechtigte,
    long Abgegeben,
    long Ungueltig,
    long Gueltig,
    IReadOnlyList<long?> Stimmen);

/// <summary>Ergebnis für eine heutige Gemeinde samt Angaben, die zum Verständnis nötig sind.</summary>
/// <param name="Vollstaendig">True, wenn die Wahlkartenstimmen enthalten sind (Statutarstädte, Wiener Bezirke, Wien).</param>
/// <param name="WahlkartenBezirk">Im Bezirk ausgezählte Wahlkartenstimmen, die keiner Gemeinde zugeordnet sind.</param>
/// <param name="Fusion">Namen der früheren Gemeinden, wenn die heutige Gemeinde aus ihnen zusammengezählt wurde.</param>
public sealed record Gemeindeergebnis(
    Gebietsergebnis Ergebnis,
    bool Vollstaendig,
    Gebietsergebnis? WahlkartenBezirk,
    Gebietsergebnis? Bezirk,
    Gebietsergebnis Land,
    Gebietsergebnis Oesterreich,
    string? Fusion);

public sealed class Wahl(string id, string name, DateOnly wahltag, string datei, IReadOnlyList<Partei> parteien, IReadOnlyDictionary<string, Gebietsergebnis> gebiete)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public DateOnly Wahltag { get; } = wahltag;
    public string Datei { get; } = datei;
    public IReadOnlyList<Partei> Parteien { get; } = parteien;
    public IReadOnlyDictionary<string, Gebietsergebnis> Gebiete { get; } = gebiete;

    /// <summary>
    /// Ergebnis einer Gemeinde nach heutiger Gemeindekennzahl. Hat der Bezirk nur diese eine Gemeinde
    /// (Statutarstadt, Wiener Gemeindebezirk), gilt die Bezirkszeile, weil sie die Wahlkarten enthält.
    /// Wien als Ganzes (90001) ist die Landeszeile.
    /// </summary>
    public Gemeindeergebnis? Fuer(string gkz, IReadOnlyDictionary<string, string[]> fusionen)
    {
        if (gkz.Length != 5 || !Gebiete.TryGetValue("00000", out var oesterreich)
            || !Gebiete.TryGetValue($"{gkz[0]}0000", out var land))
        {
            return null;
        }

        if (gkz == "90001")
        {
            return new Gemeindeergebnis(land, true, null, null, land, oesterreich, null);
        }

        if (!Gebiete.TryGetValue(gkz, out var ergebnis))
        {
            return null;
        }

        var prefix = gkz[..3];
        Gebiete.TryGetValue(prefix + "00", out var bezirk);
        var gemeindenImBezirk = Gebiete.Keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal) && !k.EndsWith("00", StringComparison.Ordinal) && !k.EndsWith("99", StringComparison.Ordinal));
        var fusion = fusionen.ContainsKey(gkz) ? ergebnis.Name : null;
        if (gemeindenImBezirk == 1 && bezirk is not null)
        {
            return new Gemeindeergebnis(bezirk, true, null, null, land, oesterreich, fusion);
        }

        Gebiete.TryGetValue(prefix + "99", out var wahlkarten);
        return new Gemeindeergebnis(ergebnis, false, wahlkarten is { Abgegeben: > 0 } ? wahlkarten : null, bezirk, land, oesterreich, fusion);
    }
}

/// <summary>
/// Die eingebundenen Wahlergebnisse des BMI. Sie liegen fest im Modul (CC BY 4.0, erzeugt mit
/// <c>scripts/wahlergebnisse.py</c>), weil sie sich nach der Wahl nicht mehr ändern.
/// </summary>
public sealed class Wahlergebnisse(IReadOnlyList<Wahl> wahlen, IReadOnlyDictionary<string, string[]> fusionen, string quelle)
{
    private static readonly Lazy<Wahlergebnisse> EingebetteteDaten = new(LadeEingebettet);

    public static Wahlergebnisse Eingebettet => EingebetteteDaten.Value;

    /// <summary>Neueste Wahl zuerst.</summary>
    public IReadOnlyList<Wahl> Wahlen { get; } = wahlen;

    public IReadOnlyDictionary<string, string[]> Fusionen { get; } = fusionen;

    /// <summary>Seite des Datensatzes auf data.gv.at.</summary>
    public string Quelle { get; } = quelle;

    public Wahl? NachId(string id) => Wahlen.FirstOrDefault(w => w.Id == id);

    public static Wahlergebnisse Lies(Stream json)
    {
        using var dokument = JsonDocument.Parse(json);
        var wurzel = dokument.RootElement;
        var wahlen = wurzel.GetProperty("wahlen").EnumerateArray().Select(w =>
        {
            var parteien = w.GetProperty("parteien").EnumerateArray()
                .Select(p => new Partei(p.GetProperty("kurz").GetString()!, p.GetProperty("name").GetString()!))
                .ToList();
            var gebiete = new Dictionary<string, Gebietsergebnis>();
            foreach (var g in w.GetProperty("gebiete").EnumerateObject())
            {
                var werte = g.Value.EnumerateArray().ToList();
                long Zahl(int i) => werte[i].ValueKind == JsonValueKind.Number ? werte[i].GetInt64() : 0;
                gebiete[g.Name] = new Gebietsergebnis(
                    g.Name,
                    werte[0].GetString()!,
                    Zahl(1),
                    Zahl(2),
                    Zahl(3),
                    Zahl(4),
                    werte.Skip(5).Select(v => v.ValueKind == JsonValueKind.Number ? v.GetInt64() : (long?)null).ToList());
            }

            return new Wahl(
                w.GetProperty("id").GetString()!,
                w.GetProperty("name").GetString()!,
                DateOnly.Parse(w.GetProperty("wahltag").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
                w.GetProperty("datei").GetString()!,
                parteien,
                gebiete);
        }).ToList();
        var fusionen = wurzel.GetProperty("fusionen").EnumerateObject()
            .ToDictionary(f => f.Name, f => f.Value.EnumerateArray().Select(a => a.GetString()!).ToArray());
        return new Wahlergebnisse(wahlen, fusionen, wurzel.GetProperty("quelle").GetString()!);
    }

    private static Wahlergebnisse LadeEingebettet()
    {
        using var stream = typeof(Wahlergebnisse).Assembly.GetManifestResourceStream("wahlergebnisse.json")
            ?? throw new InvalidOperationException("Eingebettete Wahlergebnisse fehlen.");
        return Lies(stream);
    }
}
