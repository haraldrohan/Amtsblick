# Vorab-Prüfung der Quellen

Stand: 2. Oktober 2026. Geprüft vor dem ersten Einbau der jeweiligen Quelle.

## Name „Amtsblick"

| Ort | Ergebnis |
|---|---|
| NuGet | kein Paket `Amtsblick`, 0 Suchtreffer |
| GitHub | 0 Repositories, kein Benutzer und keine Organisation dieses Namens |
| `amtsblick.at` | nicht registriert (Whois nic.at: „nothing found") |
| Österreichisches Patentamt (Markenregister) | kein Treffer (geprüft vom Projektinhaber am 3. Oktober 2026) |
| TMview (Unionsmarken des EUIPO und nationale Register) | kein Treffer (geprüft vom Projektinhaber am 3. Oktober 2026) |

Keine Kollision. Weil „Amt" nach Behörde klingt, stellt der Haftungshinweis in der README klar, dass
Amtsblick kein amtlicher Dienst ist; behördliche Logos oder Wappen werden nicht verwendet.

## MCP C#-SDK

- NuGet `ModelContextProtocol` 2.2.0 (Hosting, stdio) und `ModelContextProtocol.AspNetCore` 2.2.0
  (Streamable HTTP).
- stdio: `AddMcpServer().WithStdioServerTransport()`; Logs müssen nach stderr.
- HTTP: `WithHttpTransport()` und `MapMcp()`; zustandsloser Betrieb ist Standard und für Server ohne
  Rückfragen an den Client empfohlen. Der ältere SSE-Transport wird nicht verwendet.
- Empfehlung des SDK für lokale HTTP-Server: `AllowedHosts` auf Loopback-Namen begrenzen.

## GeoSphere Austria – Dataset API

Gelesen: OpenAPI unter `https://dataset.api.hub.geosphere.at/v1/openapi.json`
(`/v1/openapi-docs` ist die Swagger-Oberfläche dazu).

- Punkt-Zeitreihen: `GET /timeseries/forecast/{resource_id}`.
- Koordinaten-Parameter: `lat_lon`, Wert `"LAT,LON"`. Der Parameter ist ein Array, **mehrere Punkte pro
  Anfrage sind erlaubt** (Parameter wiederholen). Amtsblick fragt einen Punkt je Anfrage ab.
- `parameters` ist Pflicht, kommagetrennt möglich.
- Antwortformat: GeoJSON (Standard, `output_format=geojson`), alternativ CSV. Aufbau: `reference_time`,
  `timestamps[]`, `features[].properties.parameters.<name>.data[]`.
- Die Antwort enthält nur Zeitpunkte ab jetzt; beim Abruf waren es 54 von 61 Stunden bzw. 11 von 13 Schritten.
- Alle Mengen (`tp`, `rain`, `sf`, `sund`, `10fg`) gelten laut Metadaten „in the last forecast interval",
  sind also keine aufsummierten Werte.
- Antwort-Header: `X-RateLimit-Remaining-Hour`, `X-RateLimit-Limit-Hour` (240),
  `X-RateLimit-Remaining-Second`, `X-RateLimit-Limit-Second` (5).
- Laufzeiten am Prüftag: Der jüngste Prognoselauf war mehrere Stunden alt (um 19:05 UTC der Lauf von
  12:00 UTC). Antwortzeiten schwankten zwischen unter 1 s und 14 s.
- **Code-Tabellen:** Für das Wettersymbol `sy` und den Niederschlagstyp `pt` wurde keine amtlich
  veröffentlichte Code-Tabelle gefunden. `sy` wird deshalb nicht abgerufen, `pt` nur als Rohwert
  weitergegeben.

## eHYD – Aktuelle Pegelstände

Endpunkt: `https://gis.lfrz.gv.at/api/geodata/i000501/ogc/features/v1` (OGC API Features).

**robots.txt** (`https://gis.lfrz.gv.at/robots.txt`, zuletzt geändert 4. August 2026):

```
User-agent: *
Disallow: /
```

`https://ehyd.gv.at/robots.txt` existiert nicht (404).

Einordnung (Entscheidung des Projektinhabers vom 3. Oktober 2026): Die `robots.txt` regelt das
Crawlen der Website, nicht die Nutzung der API. Diese regelt die Lizenz, die der Betreiber für genau
diesen Dienst veröffentlicht hat: Der Endpunkt ist im INSPIRE-Geoportal als Downloaddienst „Aktuelle
Pegelstände Österreich" unter CC BY 4.0 ausgewiesen, frei für private und kommerzielle Nutzung, mit dem
Vermerk „Datenquelle: ehyd.gv.at". Das entspricht dem Zweck des Standards (RFC 9309), der den Zugriff
von Crawlern auf Inhalte regelt. Amtsblick crawlt nicht: Es folgt keinen Links und ruft nur den
dokumentierten Endpunkt ab, höchstens einmal pro Stunde und mit Kontaktadresse im User-Agent
(Abrufmuster siehe README).

**Antwortverhalten** (am Prüftag von Hand mit Projekt-URL im User-Agent: zweimal `/collections`,
einmal `items`; dazu ein Abnahmelauf des Servers mit je einem Abruf):

| Anfrage | Ergebnis |
|---|---|
| `/collections?f=json` | 200, rund 390 KB, wird vom vorgelagerten Cache ausgeliefert (`age` > 0) |
| `/collections/i000501:pegel_aktuell/items?f=json&limit=5000` | 200 in 0,13 s, rund 150 KB, 300 Messstellen in einer Seite |

- Collection-ID: `i000501:pegel_aktuell` (neben sechs weiteren Collections für Grundwasser,
  Niederschlag und Stammdaten).
- `numberMatched` = `numberReturned` = 300; geblättert werden müsste über `startIndex`.
- Keine Kontingent-Header.
- **Felder:** Die OGC-API-Ausgabe enthält `hzbnr`, `messstelle`, `gewaesser`, `hydrodienst`, `internet`,
  `parameter`, `wert`, `einheit`, `zeitpunkt`, `gesamtcode`. Die im Auftrag ebenfalls genannten Felder
  `wertw_cm`, `lat`, `lon`, `prognose` und `land` kommen darin **nicht** vor; die Position steht in der
  Geometrie. Der Parser liest sie, falls eine Ausgabe sie liefert (etwa der WFS-Layer).
- Am Prüftag kamen nur die Codes 130, 131, 230 und 930 vor; fünf Messstellen hatten keinen Wert.
- Der WFS-Fallback wurde nicht live abgerufen, um den Host nicht zusätzlich zu belasten. Er ist nur
  gegen eine nachgestellte Antwort getestet.

## Statistik Austria – Gemeinden

- Datensätze `OGDEXT_GEM_1` (Gemeinden) und `OGDEXT_POLBEZ_1` (Politische Bezirke) auf
  data.statistik.gv.at, CC BY 4.0, Gebietsstand 1. Jänner 2026. Keine `robots.txt`-Einschränkung.
- Die OGD-Metadaten nennen je Gebietsstand einen WFS-Layer. Derselbe Layer lässt sich als GeoJSON in
  WGS84 anfordern (`outputFormat=application/json&srsName=EPSG:4326`), was eine Umprojektion aus
  MGI Lambert erspart. Der Import ermittelt den neuesten Layer aus den Metadaten.
- Attribute: `g_id` (GKZ bzw. Bezirkskennziffer) und `g_name`. Eine eigene Gemeindeliste ist nicht
  nötig: Bundesland ergibt sich aus der ersten Ziffer der GKZ, der Bezirk aus den ersten drei.
- 2114 Einträge; Wien ist in 23 Gemeindebezirke geteilt (GKZ 90101 bis 92301).

## Lizenzen und Namensnennung

Geprüft am 3. Oktober 2026 bei den Quellen selbst.

| Quelle | Lizenz | Verlangter Vermerk | Fundstelle |
|---|---|---|---|
| Statistik Austria | CC BY 4.0 | „Datenquelle: Statistik Austria — data.statistik.gv.at" | [Nutzungsbedingungen](https://data.statistik.gv.at/web/?page=terms) |
| GeoSphere Austria | CC BY 4.0 (Datensatzseiten von `nwp-v2-1h-1km` und `nowcast-v1-15min-1km`) | „Datenquelle: GeoSphere Austria - https://data.hub.geosphere.at" | [Nutzungsbedingungen](https://data.hub.geosphere.at/legal) |
| eHYD | CC BY 4.0, „sowohl für private als auch kommerzielle Zwecke frei sowie entgeltfrei nutzbar" | „Datenquelle: ehyd.gv.at", „ehyd.gv.at" als Link auf https://ehyd.gv.at | [INSPIRE-Metadaten](https://geoportal.inspire.gv.at/metadatensuche/inspire/api/records/6a67faa7-3ad7-4faf-91e9-17a518d10685) |

Befunde und Folgen:

- **GeoSphere:** Der Auftrag nannte die Kurzform „Datenquelle: GeoSphere Austria". Die
  Nutzungsbedingungen verlangen den Wortlaut mit Adresse; Amtsblick verwendet seit 3. Oktober 2026
  diesen. Die API selbst liefert keine Lizenzangabe; die Lizenz steht auf den Datensatzseiten, die
  auch je eine DOI nennen. Die DOIs sind in den Antworten enthalten.
- **CC BY 4.0, Abschnitt 3(a)(1):** Verlangt sind Namensnennung, Hinweis auf die Lizenz mit Link auf
  ihren Text und die Angabe, ob das Material verändert wurde. Jeder Quellenvermerk in den Antworten
  enthält deshalb `lizenz_link` und `bearbeitung`.
- **Keine Billigung:** CC BY 4.0 erlaubt nicht, den Eindruck zu erwecken, die Datengeber unterstützten
  die Weiterverwendung. README, NOTICE und das Tool `quellen` stellen das klar.
- **eHYD, Rechteinhaber:** Laut Metadaten liegen die Rechte beim BMLUK und den Bundesländern. Im
  Bestand kommen auch Messstellen von Unternehmen und Bundesstellen vor (TIWAG, Verbund Hydro Power,
  Salzburg AG, E-Werk Reutte, viaDonau). Da der Dienst als Ganzes unter CC BY 4.0 veröffentlicht ist,
  wird davon ausgegangen, dass die Lizenz auch diese Werte umfasst; eine Bestätigung ist in der
  Anfrage an das Ministerium erbeten.
- **Haftung:** Alle drei Quellen schließen die Haftung für Richtigkeit, Vollständigkeit und
  Verfügbarkeit aus. Der Haftungshinweis der README folgt dem.
- **GeoSphere, Nutzungsverbote:** Die Nutzungsbedingungen untersagen die Verwendung für rechtswidrige
  und diskriminierende Zwecke; für Amtsblick ohne Folgen.
- **robots.txt von gis.lfrz.gv.at:** regelt das Crawlen der Website, nicht die Nutzung der API; diese
  regelt die Lizenz (siehe oben).

## Lawinenberichte (Phase 2)

Geprüft am 13. Dezember 2026, vor dem Einbau des Moduls Lawinen.

| Quelle | Lizenz | Verlangter Vermerk | Fundstelle |
|---|---|---|---|
| Lawinenwarndienst Tirol (lawinen.report) | CC BY 4.0, auch kommerziell | „Lawinenwarndienst des Landes Tirol" | [Open Data, lawinen.report](https://lawinen.report/more/open-data), Stand 19. November 2026; data.gv.at „Lawinen.report deutsch Tirol" (CC BY) |
| Lawinenwarndienst Kärnten (lawinen.report) | CC BY 4.0, auch kommerziell | „Lawinenwarndienst Kärnten, Amt der Kärntner Landesregierung" | wie oben |
| EAWS-Mikroregionen | CC0 1.0 | – | [gitlab.com/eaws/eaws-regions](https://gitlab.com/eaws/eaws-regions) |

Befunde und Folgen:

- **Integrität der Originaldaten:** Die Open-Data-Bedingungen verlangen, den Bericht unverändert
  wiederzugeben, Änderungen kenntlich zu machen, eigene Inhalte klar zu trennen und keinen Anschein
  einer offiziellen Veröffentlichung oder Billigung zu erwecken. Amtsblick gibt die Texte des
  Berichts unverändert im Feld `originaltext` aus, kennzeichnet Stufen, Probleme und Zusammenfassung
  als eigene Übertragung, verlinkt den Originalbericht und trägt den Hinweis „Kein amtlicher
  Lawinenbericht von Amtsblick".
- **Fair Use:** eindeutiger User-Agent und regelmäßig erneuerter Cache. Amtsblick fragt den
  aktuellen Bericht höchstens alle 10 Minuten bedingt per ETag nach (siehe README, Abrufmuster).
- **Abruf:** `https://avalanche.report/bulletins/latest/{AT-07|AT-02}_de_CAAMLv6.json`
  (`static.avalanche.report` leitet dorthin um); Archiv unter `/bulletins/{Datum}/`. Die Datei
  `AT-07` enthält auch Regionen Südtirols (IT-32); Amtsblick wertet nur die österreichischen aus.
- **Regionen:** Die 40 Tiroler und 28 Kärntner Mikroregionen stimmen genau mit den Regionen der
  Berichte überein. Einzelne Gemeinden, etwa Klagenfurt am Wörthersee, liegen in keiner Region; für sie
  gibt es keinen Lawinenbericht.
- **Nicht eingebunden:** Vorarlberg (lawinen-warnung.eu ist eine veraltete Kopie der Euregio-Seite),
  Salzburg, Steiermark, Oberösterreich und Niederösterreich: Für deren Lawinenberichte ist keine
  offene Lizenz ausgewiesen. Das Tool sagt das für Orte dort und verweist auf https://www.avalanches.org.

## Schneelage (Vorab-Prüfung)

Geprüft am 13. Dezember 2026, vor einem möglichen Modul Schnee. Eingebaut als Tool `schneelage` im Modul Wetter.

| Datensatz | Inhalt | Aktualisierung | Lizenz |
|---|---|---|---|
| `snowgrid_cl-v2-1d-1km` ([DOI](https://doi.org/10.60669/fsxx-6977)) | Schneehöhe und Wasserwert, Modell SNOWGRID-CL, 1-km-Raster | täglich, Stand bis Vortag | CC BY 4.0 |
| `klima-v2-1d` | Gesamtschneehöhe (Schneepegel `sh`, Handmessung `sh_manu`), Neuschnee 24 h (`shneu_manu`), Termin 06 UTC | alle 10 Minuten, rückwirkende Korrekturen möglich | CC BY 4.0 |
| `tawes-v1-10min` ([DOI](https://doi.org/10.60669/5ebv-gm29)) | Schneehöhe aus Schneepegel (`SCHNEE`), 10 Minuten | Echtzeit, ungeprüfte Rohdaten | CC BY 4.0 |

Befunde:

- **Lizenz und Vermerk** wie beim Modul Wetter (GeoSphere Austria, CC BY 4.0, Lizenz je Datensatzseite).
  Die Abfragen zählen zum selben Kontingent (240 pro Stunde, 5 pro Sekunde).
- **SNOWGRID:** ein Abruf je Punkt liefert eine Tagesreihe; Beispiel Sölden 12.12.2026: 23 cm. Es ist ein
  Modellwert für die Rasterzelle des Gemeindemittelpunkts, keine Messung; die Seehöhe der Zelle liefert
  die API nicht mit.
- **Klimastationen:** 493 aktive Einträge, jede Station mit langer Reihe doppelt (`COMBINED` und
  `INDIVIDUAL` mit gleichen Werten); nur `COMBINED` verwenden. Viele Stationen messen keinen Schnee.
  Schneepegel und Handmessung weichen stark voneinander ab (Pitztaler Gletscher 11.12.: 91 bzw. 162 cm),
  weil sie an verschiedenen Stellen messen; beide getrennt und benannt ausgeben, nicht vermischen.
  `-1` bedeutet „kein Schnee", nicht minus 1 cm. Die Handmessung von 7 Uhr liegt am selben Vormittag vor.
- **10-Minuten-Stationen:** 116 von 284 Stationen melden eine Schneehöhe (Kärnten 27, Tirol 28,
  Vorarlberg 12, Steiermark 19, Salzburg 10, Oberösterreich 10, Niederösterreich 6, Wien 2, Burgenland 2).
  Der jüngste Zeitpunkt der Antwort ist für Schnee oft noch leer, und einzelne Stationen hängen
  zurück; je Station ist der letzte vorhandene Wert samt eigenem Zeitpunkt zu nehmen. Die Werte sind
  ungeprüft (Dachstein-Gletscher meldete 440 cm); für eine erste Fassung besser weglassen.
- **Abweichung Schneepegel 10 Minuten zu Handmessung:** Pitztaler Gletscher 83 cm (TAWES) gegen 178 cm
  (Handmessung) am 13.12. Das bestätigt: Schneehöhen gelten nur für den Messpunkt.
- **Folgen für ein Tool:** Modellwert am Ort plus gemessene Werte der nächsten Stationen mit Seehöhe und
  Messart; Hinweis, dass Schneehöhen auf kurze Distanz und mit der Höhe stark schwanken und nichts über
  Lawinengefahr oder Befahrbarkeit aussagen. Cache: SNOWGRID bis zum nächsten Tag, Stationen 1 Stunde,
  Schlüssel Koordinate auf 0,01° wie beim Wetter.

## Wahlergebnisse und Parlament (Vorab-Prüfung)

Geprüft am 13. Dezember 2026, vor möglichen Tools `wahlergebnis(ort, wahl)`, `parlament_suche` und
`gesetzwerdung`. Eingebaut: `wahlergebnis` für die Nationalratswahlen 2024 und 2019 (Modul Wahlen).

### Wahlergebnisse (BMI)

| Wahl | Angebot | Lizenz |
|---|---|---|
| Nationalratswahl 2013, 2017, 2019, 2024 | data.gv.at, Herausgeber BMI, CSV/JSON/TXT | CC BY 4.0 je Ressource |
| EU-Wahl 2014, 2019 | data.gv.at, Herausgeber BMI | CC BY 4.0 |
| EU-Wahl 2024 | nur XLSX/PDF auf bmi.gv.at | keine Lizenzangabe, Fußzeile „© BUNDESMINISTERIUM FÜR INNERES" |
| Bundespräsidentenwahl 2022 | nur XLSX/PDF auf bmi.gv.at | keine Lizenzangabe |

- **Lizenz:** Für die Datensätze auf data.gv.at ist CC BY 4.0 je Ressource angegeben. Ein Wortlaut
  für die Namensnennung ist weder dort noch auf bmi.gv.at angegeben; zu nennen wäre der Herausgeber
  „Bundesministerium für Inneres". EU-Wahl 2024 und Bundespräsidentenwahl 2022 haben keine
  Lizenzangabe und kommen nach der Regel „klare Lizenz oder gar nicht" nicht in Frage.
- **Format NRW 2024** (`wahl_20241003_214746.csv`, 182 KB, ISO-8859-1, Semikolon): eine Zeile je Gebiet
  mit Kennzahl `G` + fünf Stellen, Wahlberechtigte, abgegebene, ungültige, gültige Stimmen und Stimmen je
  Partei. Endziffern `00` sind Bezirks- bzw. Länderzeilen, `99` die im Bezirk ausgezählten
  Wahlkarten, die keiner Gemeinde zugeordnet sind (Imst: 1.057 von 33.086 Stimmen); das Ergebnis je
  Gemeinde ist also ohne diese Wahlkarten und muss das sagen. Wien steht als `G90000` (für „Wien" 90001) und
  je Gemeindebezirk (`G90101` bis `G92301`), dazu Regionalwahlkreise.
- **Abgleich mit dem Gemeindeverzeichnis:** Von 2.115 Gemeinden passen alle bis auf eine Fusion:
  Fürstenfeld (62267) und Söchau (62252) sind heute Fürstenfeld (62280). Die Ergebnisse wären für
  diese Gemeinde zu summieren und das zu vermerken.
- **Abruf:** Dateien, keine API; die Ergebnisse ändern sich nicht mehr. Passt als beiliegende Daten
  wie die Lawinenregionen (per Skript erzeugt), ohne Abruf zur Laufzeit.
- **Nachprüfung beim Bau (13.12.2026):** Die Lizenz ist je Datensatz verschieden. NRW 2013, NRW 2017
  und EU-Wahl 2014 stehen unter CC BY 3.0 AT, NRW 2019 hat bei keiner Ressource eine Lizenzangabe,
  EU-Wahl 2019 ist als „Vorläufiges Ergebnis" beschrieben. NRW 2013 und EU-Wahl 2014 haben zudem den
  Gemeindestand vor der steirischen Strukturreform 2015, NRW 2017 mehrere seither zusammengelegte
  Gemeinden in Oberösterreich.
- **Eingebaut:** NRW 2024 (`wahl_20241003_214746.csv`) und NRW 2019 aus dem „Vergleichswahlfile NRW 2019 -
  2024 inkl. Wahlkarten (NEU)_V2.csv" – beide im Datensatz von 2024 unter CC BY 4.0, endgültig und
  auf dem Gemeindestand von 2024. Die CSV hat keine Kopfzeile; die Parteien stehen in der gleichnamigen
  XLSX. Bei der NRW 2019 wurden viele Wahlkarten im Bezirk ausgezählt (Innsbruck: 61.175 Stimmen in
  der Bezirkszeile, 46.195 in der Gemeindezeile); deshalb gilt bei Statutarstädten und Wiener Bezirken
  die Bezirkszeile, sonst nennt die Antwort die Wahlkartenstimmen des Bezirks gesondert.

### Parlament (Open Data der Parlamentsdirektion)

- **Lizenz:** Laut parlament.gv.at/recherchieren/open-data/daten-und-lizenz „25 Datensätze, die unter
  CC BY 4.0 lizenziert sind", mit Ausnahmen je Datensatz (etwa Stellungnahmen bei Anträgen
  „ausdrücklich davon ausgeschlossen"). Lizenziert sind die Ergebnislisten von Filter und API; die
  Dokumente selbst sind laut Seite „freie Werke". **Widerspruch:** data.gv.at nennt für Beschlüsse
  und Parlamentskorrespondenz CC BY 3.0 AT, für Regierungsvorlagen CC BY 4.0. Ein Wortlaut für die
  Namensnennung ist nicht angegeben.
- **Vorbehalte:** Die Parlamentsdirektion kann das Angebot einstellen und Nutzungen „untersagen, wenn
  dies zur Wahrung der Würde der parlamentarischen Körperschaften oder aus anderen berechtigten
  Gründen erfolgt"; Rechte Dritter sind selbst zu klären.
- **API:** ohne Anmeldung und ohne angegebene Limits. Filter per `POST
  /Filter/api/filter/data/101?js=eval&showAll=true` mit JSON (z. B. `{"NRBR":["NR"],"GP_CODE":["XXVIII"],
  "VHG":["BNR"]}`: 348 Beschlüsse), Themen über `THEMEN`, Schlagworte `SW`, EuroVoc. Detailseiten als
  JSON mit `?json=TRUE` (z. B. `/gegenstand/XXVIII/BNR/233`: Stufen „Beschluss im Nationalrat"
  18.11.2026, „Beschluss im Bundesrat" 26.11.2026). Getestet am 13.12.2026, beides HTTP 200.
- **Ortsbezug:** keiner. Die Daten sind nach Thema, Gesetzgebungsperiode, Gremium, Person und Klub
  geordnet, nicht nach Gemeinde oder Wahlkreis. Die Regel für neue Module verlangt Bezug zum Ort oder
  zu einem bestehenden Modul; das erfüllt Parlament nicht.
- **Folgen für ein Tool:** Technisch machbar. Vor dem Bau zu klären: welche Lizenzversion gilt
  (Seite des Parlaments 4.0, data.gv.at teils 3.0 AT) und ob ein Modul ohne Ortsbezug zu Amtsblick passt.

## Ansprechstellen der Datengeber

| Quelle | Kontakt |
|---|---|
| GeoSphere Austria Data Hub | datahub.feedback@geosphere.at |
| eHYD (BMLUK, Abteilung Wasserhaushalt) | wasserhaushalt@bmluk.gv.at |
| Statistik Austria open.data | open.data@statistik.gv.at |
