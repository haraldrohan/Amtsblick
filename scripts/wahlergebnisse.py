#!/usr/bin/env python3
"""
Erzeugt src/Amtsblick.Modules.Wahlen/Daten/wahlergebnisse.json aus dem Datensatz
"Ergebnisse der Nationalratswahl 2024 (BMI)" auf data.gv.at (Lizenz CC BY 4.0):

- Nationalratswahl 2024: wahl_20241003_214746.csv (Ergebnis inklusive aller Wahlkartenstimmen)
- Nationalratswahl 2019: Vergleichswahlfile NRW 2019 - 2024 inkl. Wahlkarten (NEU)_V2.csv,
  vom BMI auf die Gemeindekennzahlen von 2024 umgelegt. Die Datei hat keine Kopfzeile; die
  Parteien stehen in der Kopfzeile der gleichnamigen XLSX-Datei und sind unten fest eingetragen.
- Langnamen der Parteien 2024: Parteien_Reihung_NRW2024.csv

Übernommen werden alle Zeilen (Österreich, Länder, Wahlkreise, Bezirke, Gemeinden und die
Wahlkartenzeilen je Bezirk). Gemeinden, die seit der Wahl zusammengelegt wurden, werden zur
heutigen Gemeindekennzahl summiert (FUSIONEN).

Aufruf aus dem Repository-Wurzelverzeichnis:  python scripts/wahlergebnisse.py
Nur Standardbibliothek; lädt drei Dateien von data.gv.at.
"""

import json
import pathlib
import urllib.request

DATENSATZ = "https://www.data.gv.at/katalog/dataset/e40e3b00-1a98-4338-acb7-42547e6fee55"
ZIEL = pathlib.Path("src/Amtsblick.Modules.Wahlen/Daten/wahlergebnisse.json")
USER_AGENT = "Amtsblick-Entwicklung (+https://github.com/haraldrohan/Amtsblick)"

NRW2024 = DATENSATZ + "/resource/ce85ad5c-e471-42c0-83e5-580dbb627717/download/wahl_20241003_214746.csv"
NRW2019 = DATENSATZ + "/resource/d25cc065-36e5-4877-b47f-46cf8ca0bf0b/download/vergleichswahlfile-nrw-2019-2024-inkl.-wahlkarten-neu_v2.csv"
REIHUNG2024 = DATENSATZ + "/resource/75e5129f-1fe6-4020-8454-22370c279a6a/download/parteien_reihung_nrw2024.csv"
PARTEIEN2019 = ["ÖVP", "SPÖ", "FPÖ", "NEOS", "JETZT", "GRÜNE", "KPÖ", "WANDL", "BZÖ", "BIER", "CPÖ", "GILT", "SLP"]

# Heutige Gemeinde ← frühere Gemeinden (Gemeindekennzahl), Stand Gemeindeverzeichnis 2026.
FUSIONEN = {"62280": ["62252", "62267"]}  # Fürstenfeld = Fürstenfeld + Söchau (2025)


def lade(url: str) -> list[list[str]]:
    anfrage = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(anfrage, timeout=60) as antwort:
        text = antwort.read().decode("cp1252")
    return [zeile.split(";") for zeile in text.splitlines() if zeile.strip()]


def zahl(wert: str):
    wert = wert.strip()
    return int(wert) if wert else None


def gebiete(zeilen: list[list[str]], parteien: int) -> dict:
    ergebnis = {}
    for z in zeilen:
        kennung = z[0].strip()
        if not (len(kennung) == 6 and kennung.startswith("G")):
            continue
        werte = [zahl(w) for w in (z[2:6 + parteien] + [""] * (4 + parteien))[: 4 + parteien]]
        ergebnis[kennung[1:]] = [z[1].strip().replace("  ", " ")] + werte
    for neu, alt in FUSIONEN.items():
        if neu in ergebnis or not all(a in ergebnis for a in alt):
            continue
        teile = [ergebnis.pop(a) for a in alt]
        summe = [None if all(t[i] is None for t in teile) else sum(t[i] or 0 for t in teile) for i in range(1, len(teile[0]))]
        ergebnis[neu] = [" + ".join(t[0] for t in teile)] + summe
    return ergebnis


def main():
    reihung = lade(REIHUNG2024)
    langnamen = {z[1]: z[12].strip() for z in reihung[1:] if len(z) > 12}

    z2024 = lade(NRW2024)
    kopf = [p.strip() for p in z2024[0][6:] if p.strip()]
    z2019 = lade(NRW2019)

    daten = {
        "quelle": DATENSATZ,
        "wahlen": [
            {
                "id": "nrw2024",
                "name": "Nationalratswahl 2024",
                "wahltag": "2024-09-29",
                "datei": "wahl_20241003_214746.csv",
                "parteien": [{"kurz": p, "name": langnamen.get(p, p)} for p in kopf],
                "gebiete": gebiete(z2024[1:], len(kopf)),
            },
            {
                "id": "nrw2019",
                "name": "Nationalratswahl 2019",
                "wahltag": "2019-09-29",
                "datei": "Vergleichswahlfile NRW 2019 - 2024 inkl. Wahlkarten (NEU)_V2.csv",
                "parteien": [{"kurz": p, "name": p} for p in PARTEIEN2019],
                "gebiete": gebiete(z2019, len(PARTEIEN2019)),
            },
        ],
        "fusionen": FUSIONEN,
    }
    for wahl in daten["wahlen"]:
        oesterreich = wahl["gebiete"]["00000"]
        assert oesterreich[4] == sum(v or 0 for v in oesterreich[5:]), wahl["id"]
        print(wahl["id"], len(wahl["gebiete"]), "Gebiete; gültig", oesterreich[4])
    ZIEL.write_text(json.dumps(daten, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    print(ZIEL, ZIEL.stat().st_size, "Bytes")


if __name__ == "__main__":
    main()
