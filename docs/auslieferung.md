
# Auslieferung bis zum Nutzer

Stand: 13. Dezember 2026 (zuerst 3. Oktober 2026). Dieses Dokument hält fest, was für die Auslieferung vorbereitet ist, was
noch eine Entscheidung braucht und wie die Erstveröffentlichung abläuft.

**Seit 4. Oktober 2026 veröffentlicht:** das NuGet-Paket `Amtsblick`, der Eintrag
`io.github.haraldrohan/amtsblick` in der MCP Registry, das GitHub-Release mit Programmdateien und
MCP Bundles und der gehostete Server unter `https://amtsblick.aicodelabs.dev` (Azure Container Apps,
Region Österreich). Der Connector ist in claude.ai mit den Fragen zu Steyr geprüft. Seit 13. Dezember
2026 steht er im Connectors-Verzeichnis von Claude. Aktuell ist `0.1.7-beta` mit elf Tools (dazu
Lawinenberichte, Schneelage und Wahlergebnisse). Offen ist die Installation des Bundles in Claude Desktop.

## Stand je Schritt

| Schritt | Stand | Geprüft durch |
|---|---|---|
| 1 Tool-Metadaten | fertig | Tests am HTTP-Server: Titel, `readOnlyHint`, `destructiveHint`, `openWorldHint`, Server-Info, Quellenvermerk in der Zusammenfassung |
| 2 Gehosteter Server | läuft unter `https://amtsblick.aicodelabs.dev`; als Connector in claude.ai geprüft | Tests (Rate-Limit, Origin, Health); Workflow „Container prüfen" baut das Image und fragt den laufenden Container ab |
| 3 Datenschutz und Projektseite | `DATENSCHUTZ.md` (deutsch und englisch) im Repository; der Server liefert sie unter `/datenschutz` und eine Startseite unter `/` | Tests am HTTP-Server |
| 4 NuGet-Paket | auf NuGet.org veröffentlicht | `dnx Amtsblick@0.1.0-beta --yes` startet den Server von NuGet.org, acht Tools |
| 5 Programmdateien und MCP Bundle | gebaut für vier Plattformen | Windows-Datei über stdio abgefragt; Installation in Claude Desktop per Doppelklick noch nicht geprüft |
| 6 Einbindung dokumentiert | README | – |
| 7 Release-Automatik | Workflow `release.yml` samt Deployment nach Azure | Lauf für `v0.1.0-beta`: alle neun Schritte erfolgreich, zwei davon nach Korrektur der Einrichtung |
| 8 Erstveröffentlichung | erfolgt am 4. Oktober 2026 mit `v0.1.0-beta` | Nachprüfung im Workflow: Registry-Eintrag abrufbar |
| 9 Connectors-Verzeichnis | eingereicht am 4. Oktober 2026, nach „Änderungen angefordert" (fehlendes Logo) neu eingereicht am 13. Dezember 2026, genehmigt und vom Projektinhaber veröffentlicht am 13. Dezember 2026 (Stand des Eintrags: `0.1.4-beta`, acht Tools); Bearbeitung für `0.1.5-beta` vorbereitet, Texte unten | Prüfung durch Anthropic |

## Abweichungen vom Zusatzauftrag

- **Keine Bitte ans Modell in den Tool-Beschreibungen:** Der Zusatzauftrag sah vor, dass jede
  Beschreibung das Modell bittet, die Quelle zu nennen. Die Verzeichnisrichtlinie von Claude lässt
  in Beschreibungen keine Anweisungen zum Modellverhalten zu. Seit `0.1.3-beta` steht dort nur, dass
  die Antwort mit dem Quellenvermerk endet; der Vermerk selbst steht weiterhin in jeder Antwort.
- **GitHub Pages entfällt** (Entscheidung des Projektinhabers vom 3. Oktober 2026): Die README ist
  die Projektseite, die Datenschutzerklärung liegt als `DATENSCHUTZ.md` im Repository, und der
  gehostete Server liefert Startseite und Erklärung selbst aus. Ein Impressum entfällt damit als
  eigene Seite; ob eines nötig ist, klärt der Projektinhaber.
- **Registry-Beschreibung:** Das Schema begrenzt `description` auf 100 Zeichen. Der Pflichthinweis hat
  allein 91. In `server.json` steht deshalb die Kurzform „Privates Projekt, kein offizielles
  Behördenangebot"; der volle Wortlaut steht in der Paket-README, die der Eintrag verlinkt.
- **Ein MCP Bundle je Plattform:** Das Manifest unterscheidet nur Betriebssysteme, nicht Prozessoren.
  Ein gemeinsames Bundle könnte Apple Silicon und Intel-Mac nicht trennen und wäre rund 180 MB groß.
  Es gibt deshalb vier Bundles zu je rund 45 MB.
- **Vermerk-Zusatz:** „Daten umgerechnet und zusammengefasst" steht bei GeoSphere. Bei eHYD heißt es
  „Daten aufbereitet und zusammengefasst", bei der Statistik Austria „Daten aufbereitet", weil dort
  nichts umgerechnet wird und die Angabe nach CC BY 4.0 stimmen muss.
- **NuGet-Paket ist nicht eigenständig:** Es braucht die .NET-Laufzeit, die mit `dnx` ohnehin
  vorhanden ist, und bleibt dadurch bei 18 MB statt rund 180 MB für vier Plattformen.
- **Referenzdaten:** Bundle und NuGet-Paket laden die Gemeinden beim ersten Start (rund 90 MB
  Download, 60 MB auf der Platte, ein bis zwei Minuten). Der Container enthält sie bereits.
- **stdio ist Standard:** Der Server startet ohne Argument über stdio, damit `dnx Amtsblick --yes`
  genügt; HTTP braucht `--http`.

## Hosting-Optionen

Anforderung: ein kleiner .NET-Container (Image 331 MB, rund 180 MB Arbeitsspeicher), dauerhaft
laufend wegen des stündlichen Vorladens, HTTPS mit eigener Domain, Rechenzentrum in der EU.
Preise aus öffentlichen Quellen vom Oktober 2026, vor der Bestellung beim Anbieter zu prüfen.

| | Azure Container Apps | Hetzner Cloud (VPS) | Fly.io |
|---|---|---|---|
| Region | Westeuropa (Niederlande) oder Deutschland; Österreich-Region prüfen | Deutschland oder Finnland | Frankfurt |
| Anbieter | Microsoft (USA, EU-Vertragspartner in Irland) | Hetzner (Deutschland) | Fly.io (USA) |
| Kosten pro Monat | rund 3–6 USD bei 0,25 vCPU und 0,5 GB dauerhaft; Freikontingent von 180 000 vCPU-Sekunden und 360 000 GiB-Sekunden angerechnet | rund 6–7 EUR pauschal (CX23 mit 2 vCPU, 4 GB, plus IPv4) | rund 4–8 USD (shared-cpu-1x, 512 MB bis 1 GB, Frankfurt mit Aufschlag) |
| HTTPS und Domain | verwaltetes Zertifikat kostenlos, eigene Domain per DNS-Eintrag | selbst: Caddy oder ähnlicher Proxy mit Let's Encrypt | Zertifikat inklusive, eigene Domain per DNS-Eintrag |
| Aufwand Einrichtung | mittel: Ressourcengruppe, Umgebung, App, Domain | hoch: Server, Docker, Proxy, Firewall, Updates | gering: eine Konfigurationsdatei |
| Aufwand Betrieb | gering, keine Serverpflege | laufend: Sicherheitsupdates, Überwachung | gering |
| Deployment aus GitHub Actions | fertige Action, Anmeldung per OIDC | per SSH und `docker compose pull` | `flyctl deploy` mit Token |
| Protokolle | Log Analytics, Aufbewahrung einstellbar | vollständig in eigener Hand | beim Anbieter, kurze Aufbewahrung |
| Datenschutz | Auftragsverarbeitung über Microsoft-Vertrag, EU-Region | EU-Anbieter, Auftragsverarbeitungsvertrag online | US-Anbieter, EU-Region; Vertrag und Drittlandbezug prüfen |

**Gewählt am 3. Oktober 2026: Azure Container Apps**, Region Österreich („Austria East"). Vorbereitet
sind `infra/azure/main.bicep` (Umgebung und Container App: 0,25 vCPU, 0,5 GB, genau eine Instanz,
kein Protokollspeicher), `infra/azure/einrichten.sh` (einmalig: Ressourcengruppe und eine Identität,
der GitHub Actions über OIDC vertraut) und der Deployment-Schritt im Release-Workflow. In Azure ist
noch nichts angelegt.

Einschätzung vor der Wahl: Am wenigsten Arbeit im Betrieb machen Azure Container Apps und Fly.io. Am klarsten
für die Datenschutzerklärung ist Hetzner, kostet aber laufende Serverpflege. Die Azure-Kommandozeile
ist auf dem Entwicklungsrechner bereits installiert.

Zusätzlich nötig: eine Domain (zum Beispiel `amtsblick.at`, am 2. Oktober 2026 frei) und die
Kontaktadresse als Einstellung `Amtsblick__Kontakt` beim Anbieter.

Quellen der Preise:
[Azure Container Apps](https://www.devzero.io/blog/azure-container-apps-pricing),
[Hetzner](https://comparedge.com/tools/hetzner/pricing),
[Fly.io](https://fly.io/docs/about/pricing/).

## Ablauf der Erstveröffentlichung

Erste öffentliche Version ist `0.1.0-beta`, weil NuGet-Versionen unveränderlich sind.

1. `infra/azure/einrichten.sh <kontaktadresse> [domain]` ausführen und in GitHub die Umgebung
   `produktion` anlegen. Das Container-Image liegt nach dem ersten Lauf unter `ghcr.io`; das Paket
   dort einmalig auf „öffentlich" stellen, damit Azure es laden kann. Für die eigene Domain einen
   DNS-Eintrag setzen und sie mit `az containerapp hostname add` und `bind` samt verwaltetem
   Zertifikat anbinden.
2. Hosting-Abschnitt in `DATENSCHUTZ.md` nach der Inbetriebnahme bestätigen.
3. Gehosteten Server deployen und in claude.ai als eigenen Connector per URL prüfen: acht Tools,
   die Beispielfragen zu Steyr.
4. Adresse des Servers als `remotes` in `.mcp/server.json` und in der README eintragen; im
   Bundle-Manifest die Datenschutz-Adresse auf `<Adresse>/datenschutz` umstellen.
5. Testlauf: `dotnet pack`, `dnx` gegen den lokalen Ordner, `mcp-publisher validate`.
6. NuGet: auf nuget.org eine Regel für Trusted Publishing anlegen (Repository `haraldrohan/Amtsblick`,
   Workflow `release.yml`, Umgebung `produktion`) und den Benutzernamen als Secret `NUGET_USER`
   hinterlegen. Ein API-Schlüssel wird nicht gespeichert. Adresse des
   Servers als Variable `SERVER_URL`.
7. Tag `v0.1.0-beta` setzen. Der Workflow veröffentlicht Release, Paket, Image und Registry-Eintrag.
8. Nachprüfung: Paket auf NuGet.org als MCP-Server sichtbar, Eintrag in der Registry abrufbar,
   `.mcpb` in Claude Desktop per Doppelklick installierbar.

Offen aus Phase 1: Im Repository gibt es bereits ein GitHub-Release `v0.1.0` ohne Dateien. Nach den
Regeln für Versionsnummern liegt `0.1.0-beta` davor. Vor dem ersten Tag ist zu entscheiden, ob
dieses Release gelöscht oder die erste Paketversion höher angesetzt wird.

## Betrieb und Wartung

- **Überwachung:** Der Workflow `betrieb.yml` fragt den gehosteten Server alle sechs Stunden ab:
  `/health` mit Status `bereit`, ein Pegelstand von eHYD, der höchstens drei Stunden alt ist,
  mindestens acht Tools und eine Wetterprognose für Wien mit Quellenvermerk. Schlägt das auch beim
  zweiten Versuch zwei Minuten später fehl, eröffnet er ein Issue mit dem Label `betrieb`, über das
  GitHub per Mail benachrichtigt. Läuft wieder alles, schließt er das Issue. Über „Run workflow“
  lässt sich eine andere Adresse eintragen, um die Meldung zu testen.
- **Updates:** Dependabot schlägt montags Updates für NuGet-Pakete, GitHub Actions und das
  Basis-Image als Pull Request vor. Hauptversionen der Microsoft-Pakete und des Images bleiben
  außen vor, Amtsblick bleibt auf .NET 10 (LTS).
- **Sicherheitspatches der Laufzeit:** Das Image baut auf `mcr.microsoft.com/dotnet/aspnet:10.0` auf.
  Microsoft liefert Patches meist am zweiten Dienstag im Monat. Der laufende Container erhält sie
  erst mit einem neuen Release, weil nur der Release-Workflow das Image baut und deployt.
- **Hinweis:** GitHub schaltet zeitgesteuerte Workflows in öffentlichen Repositories nach 60 Tagen
  ohne Aktivität im Repository ab und schickt vorher eine Mail. Ein Commit oder das erneute
  Einschalten unter „Actions“ stellt die Überwachung wieder her.

## Connectors-Verzeichnis von Claude

Anforderungen laut [Einreichungsseite](https://claude.com/docs/connectors/building/submission),
gelesen am 3. Oktober 2026. Die Einreichung selbst macht der Projektinhaber über
[claude.ai/directory/manage](https://claude.ai/directory/manage).

| Anforderung | Ist-Stand |
|---|---|
| Server entfernt erreichbar über HTTPS | erfüllt: `https://amtsblick.aicodelabs.dev/mcp` |
| Authentifizierung: OAuth 2.0 oder keine bei öffentlichen Daten | erfüllt: keine Anmeldung, nur öffentliche Daten |
| Jedes Tool mit `title` und `readOnlyHint` bzw. `destructiveHint` | erfüllt, durch Test abgesichert |
| Tool-Beschreibungen ohne Anweisungen ans Modell und ohne Verweise auf andere Tools | erfüllt seit `0.1.3-beta`, durch Test abgesichert |
| Eigene oder legitim eingebundene Schnittstellen | bei der Einreichung offengelegt: öffentliche Open-Data-Dienste unter CC BY 4.0, keine Partnerschaft |
| In Claude als eigener Connector getestet, jedes Tool aufgerufen | teilweise: am 4. Oktober 2026 in claude.ai mit den beiden Fragen zu Steyr geprüft (`wetter_prognose`, `pegel_an_gewaesser`); die übrigen Tools stehen noch aus |
| Dokumentations-URL | vorbereitet: README im Repository |
| URL der Datenschutzerklärung | erfüllt: `https://amtsblick.aicodelabs.dev/datenschutz` |
| Support-Kontakt | haraldrohan@outlook.de oder GitHub Issues |
| Icon | vorhanden: `assets/icon-512.png` und `assets/icon.png` (transparent), Vorlage `assets/icon.svg` |
| Testzugang für Prüfer | entfällt: keine Anmeldung; Testanleitung unten |
| Konto, das einreichen darf | offen: bezahlter Claude-Tarif des Projektinhabers |
| Verzeichnisbedingungen und -richtlinie akzeptiert, sieben Bestätigungen | bei der Einreichung |

Lokale Server als MCP Bundle nimmt das Verzeichnis nicht mehr an; das Bundle wird über das
GitHub-Release verteilt.

### Texte für die Einreichung

**Name** (höchstens 100 Zeichen): Amtsblick

**Einzeiler** (höchstens 200 Zeichen; Stand `0.1.5-beta`):
Weather, river gauges, snow depth, avalanche bulletins and election results for Austrian municipalities,
from official open data. Private open-source project, not a government service.

**Beschreibung** (höchstens 2000 Zeichen; Stand `0.1.5-beta`):

> Amtsblick connects official Austrian open data by place. Ask about a municipality and get the
> weather forecast, a 15-minute precipitation nowcast, current river gauge levels, snow depth, the
> avalanche bulletin (Tyrol and Carinthia) and results of the National Council elections, each with
> its source, licence and timestamp.
>
> Data sources: GeoSphere Austria (forecast, nowcast, SNOWGRID snow model and climate stations), eHYD,
> the Austrian hydrographic service (current gauge levels with the flood stage assigned by the
> authority), the avalanche warning services of Tyrol and Carinthia via lawinen.report (bulletin texts
> unchanged, with a link to the original), the Federal Ministry of the Interior (National Council
> elections 2024 and 2019 by municipality) and Statistik Austria (municipal boundaries). All data is
> licensed under CC BY 4.0, avalanche region boundaries under CC0; every answer names the source and
> states how the data was processed.
>
> Amtsblick is a private open-source project and not an official service of any public authority.
> Its answers are not official weather or flood warnings and not an official avalanche bulletin.
> The tools respond in German.
>
> No account is required. The connector only reads public data and stores no requests.

**Kategorien:** Wetter, Daten, Behörden und öffentlicher Sektor (je nach Auswahl im Portal)

**Anwendungsfälle:** Wetter für eine Gemeinde abfragen; Niederschlag der nächsten Stunden; Pegel in
der Nähe eines Ortes oder an einem Fluss; Überblick über die Hochwasserlage; Lawinengefahr für einen
Ort in Tirol oder Kärnten; Schneehöhe an einem Ort; Ergebnis der Nationalratswahl in einer Gemeinde;
Gemeinde, Bezirk und Bundesland zu einem Namen oder einer Koordinate finden.

**Tools im Eintrag:** `ort_finden`, `quellen`, `wetter_prognose`, `niederschlag_jetzt`, `lage_am_ort`,
`pegel_in_der_naehe`, `pegel_an_gewaesser`, `hochwasserlage`, `lawinenlage`, `schneelage`, `wahlergebnis`.

**Liest oder schreibt:** nur lesend.

**Datenverarbeitung:** Schnittstellen Dritter, die der Betreiber nicht kontrolliert (öffentliche
Open-Data-Dienste unter CC BY 4.0); keine Gesundheitsdaten, keine gesponserten Inhalte.

### Testanleitung für Prüfer (fünfzehn Minuten; Stand `0.1.5-beta`)

1. Add the connector by URL; no sign-in is needed.
2. Ask: "Regnet es heute Abend in Steyr?" Expect `wetter_prognose` with temperatures, precipitation
   and the note "Datenquelle: GeoSphere Austria".
3. Ask: "Wie hoch ist die Enns in Steyr?" Expect `pegel_in_der_naehe` with the gauge "Steyr
   (Ortskai)", a value, the stage and the note "Datenquelle: ehyd.gv.at".
4. Ask: "Wie wird das Wetter in St. Johann?" Expect a list of eight municipalities to choose from.
5. Ask: "Gibt es gerade irgendwo Hochwasser?" Expect `hochwasserlage`.
6. Ask: "Wie ist die Lawinengefahr in Sölden?" Expect `lawinenlage` with the danger level by
   elevation, the avalanche problems, the bulletin texts unchanged, a link to the original bulletin
   and the note "Lawinenwarndienst des Landes Tirol". Outside the avalanche season (roughly
   December to April) the answer says that no current bulletin is available.
7. Ask: "Wie viel Schnee liegt in St. Anton am Arlberg?" Expect `schneelage` with the modelled snow
   depth at the municipality, measurements from up to three nearby stations with altitude and date,
   and the note "Datenquelle: GeoSphere Austria".
8. Ask: "Wie hat Graz bei der Nationalratswahl 2024 gewählt?" Expect `wahlergebnis` with the share of
   each party, the 2019 comparison, the turnout and the note "Datenquelle: Bundesministerium für
   Inneres (BMI)". Asking for "EU-Wahl 2024" returns an explanation that this election is not
   included because it is published without an open licence.
9. Ask: "Woher stammen die Daten?" Expect `quellen` with six sources, their datasets and licences.
10. The remaining tools are `ort_finden`, `niederschlag_jetzt`, `lage_am_ort` and `pegel_an_gewaesser`;
    example questions are in each tool description.

All tools are read-only. Gauge data is refreshed at most once per hour; election results are
included in the server and need no request to a third party.
