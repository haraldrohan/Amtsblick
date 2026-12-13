#!/usr/bin/env python3
"""
Erzeugt src/Amtsblick.Modules.Lawinen/Daten/lawinenregionen.json aus den EAWS-Mikroregionen
(https://gitlab.com/eaws/eaws-regions, Lizenz CC0 1.0).

Übernommen werden nur die derzeit gültigen Mikroregionen (ohne end_date) der Länder, deren
Lawinenberichte Amtsblick ausgibt, mit deutschem Namen. Koordinaten werden auf fünf
Nachkommastellen (rund 1 m) gerundet.

Aufruf aus dem Repository-Wurzelverzeichnis:  python scripts/lawinenregionen.py
Nur Standardbibliothek; lädt drei Dateien von gitlab.com.
"""

import json
import pathlib
import urllib.parse
import urllib.request

LAENDER = {"AT-02": "Kärnten", "AT-07": "Tirol"}
PROJEKT = "https://gitlab.com/api/v4/projects/" + urllib.parse.quote("eaws/eaws-regions", safe="")
ZIEL = pathlib.Path("src/Amtsblick.Modules.Lawinen/Daten/lawinenregionen.json")
USER_AGENT = "Amtsblick-Entwicklung (+https://github.com/haraldrohan/Amtsblick)"


def hole(pfad: str):
    anfrage = urllib.request.Request(PROJEKT + pfad, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(anfrage, timeout=60) as antwort:
        return json.load(antwort)


def datei(pfad: str):
    return hole("/repository/files/" + urllib.parse.quote(pfad, safe="") + "/raw?ref=master")


def runde(koordinaten):
    if isinstance(koordinaten[0], (int, float)):
        return [round(koordinaten[0], 5), round(koordinaten[1], 5)]
    return [runde(k) for k in koordinaten]


def main():
    commit = hole("/repository/commits?ref_name=master&path=public/micro-regions&per_page=1")[0]
    namen = datei("public/micro-regions_names/de.json")
    regionen = []
    for code, land in LAENDER.items():
        sammlung = datei(f"public/micro-regions/{code}_micro-regions.geojson.json")
        for feature in sammlung["features"]:
            eigenschaften = feature["properties"]
            if eigenschaften.get("end_date"):
                continue
            geometrie = feature["geometry"]
            polygone = geometrie["coordinates"] if geometrie["type"] == "MultiPolygon" else [geometrie["coordinates"]]
            regionen.append({
                "id": eigenschaften["id"],
                "name": namen.get(eigenschaften["id"], eigenschaften["id"]),
                "land": land,
                "gueltig_ab": eigenschaften.get("start_date"),
                "geometrie": {"type": "MultiPolygon", "coordinates": runde(polygone)},
            })

    regionen.sort(key=lambda r: r["id"])
    ergebnis = {
        "quelle": "EAWS Micro Regions, https://gitlab.com/eaws/eaws-regions",
        "lizenz": "CC0 1.0",
        "stand": commit["committed_date"][:10],
        "commit": commit["id"],
        "regionen": regionen,
    }
    ZIEL.parent.mkdir(parents=True, exist_ok=True)
    ZIEL.write_text(json.dumps(ergebnis, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    print(f"{len(regionen)} Mikroregionen, Stand {ergebnis['stand']}, {ZIEL.stat().st_size // 1024} KB -> {ZIEL}")


if __name__ == "__main__":
    main()
