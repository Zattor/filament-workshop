# Herstellerkataloge für Filamente

Recherche zu Ticket [#3](https://github.com/Zattor/filament-workshop/issues/3). Stand der Daten: 18.12.2026. Zahlen ohne Quellenangabe sind an diesem Tag selbst aus den veröffentlichten Dateien gezählt (siehe „Methode“).

## Kurzantwort

Es gibt zwei offene, aktiv gepflegte Kataloge, die sich für Vorschläge bei der Handeingabe eignen, beide unter MIT-Lizenz:

- **Open Filament Database (OFD)**, betrieben von SimplyPrint: der größere Katalog, mit einer Hierarchie Marke → Material → Filament (Produktlinie) → Variante (Farbe) → Größe (Spule), täglichem Build und Massendownloads als JSON, NDJSON, CSV und SQLite.
- **SpoolmanDB**, der Katalog hinter Spoolman: kleiner, flach, eine einzige JSON-Datei, dafür mit deutlich besserer Abdeckung beim Leergewicht der Spule.

**Empfehlung:** OFD als Hauptquelle, als Snapshot auf dem Server der Instanz eingespielt und von dort für die Vorschläge abgefragt; nicht zur Tippzeit aus dem Browser nachladen. SpoolmanDB ist die Ausweichquelle und kann das Leergewicht der Spule ergänzen. Freitext bleibt immer möglich, weil kein Katalog vollständig ist.

## Vergleich

| | Open Filament Database | SpoolmanDB | OpenPrintTag Database | FilamentColors.xyz |
|---|---|---|---|---|
| Träger | SimplyPrint ApS und Community | Einzelner Maintainer (Donkie) und Community | OpenPrintTag-Initiative (Prusa-Umfeld) | Einzelner Hobby-Maintainer |
| Lizenz | MIT (Logos ausgenommen) | MIT | MIT | Daten CC BY 4.0, Code MIT |
| Format | Quelle: JSON-Dateien je Entität; Export: statische REST-API, `all.json(.gz)`, NDJSON, CSV, SQLite, Spoolman-Format | Quelle: JSON je Hersteller; Export: eine `filaments.json` und `materials.json` | YAML-Dateien je Marke, Material, Packung, Spule; kein fertiger Sammelexport gefunden | REST-API (paginiert, mit Rate-Limit) |
| Marken | 192 | 89 | 146 | 329 |
| Einträge | 2.300 Filamente, 16.506 Varianten (Farben), 26.171 Größen | 10.128 Einträge (Kombination aus Farbe, Gewicht, Durchmesser); 6.706 unterschiedliche Hersteller/Name/Material | 16.775 Materialien, 19.382 Packungen | 2.258 Farbmuster |
| Hex-Farbe | Pflichtfeld je Variante; 1.158 Varianten mit mehreren Farben | 9.851 mit einer Farbe, 277 mehrfarbig | `primary_color.color_rgba` je Material | gemessen (Kolorimeter), dazu Lab-Werte, nächste RAL/Pantone |
| Spulengewicht | Füllgewicht bei allen Größen; Leergewicht bei 5.161 von 26.171 (ca. 20 %) | Füllgewicht bei allen; Leergewicht bei 9.259 von 10.128 (ca. 91 %) | über verknüpfte Spulendefinitionen (120 Stück) | nicht enthalten |
| GTIN/Barcode | bei 6.732 von 26.171 Größen, eigener `gtin-index.json` | nicht enthalten | `gtin` je Packung | nicht enthalten |
| Aktivität (Commits 18.11.–18.12.2026) | 467 (inkl. automatischer Commits) | 19 | 40 | letzter Push 14.12.2026 |

### Open Filament Database

- Repository: <https://github.com/SimplyPrint/open-filament-database> (MIT, angelegt 01/2025, 87 Mitwirkende, 871 gemergte Pull Requests). Editor: <https://openfilamentdatabase.org/>. API und Downloads: <https://api.openfilamentdatabase.org/>.
- **Lizenz:** MIT. Rechtlich verlangt ist nur, den Copyright- und Lizenzhinweis („Copyright © 2025 SimplyPrint ApS and the Open Filament Database contributors“) bei Kopien der Daten mitzuführen. Ein sichtbarer Hinweis „Filament data from Open Filament Database“ wird erbeten, ist aber keine Lizenzpflicht ([ATTRIBUTION.md](https://github.com/SimplyPrint/open-filament-database/blob/main/ATTRIBUTION.md)). Logos und Markennamen sind von der Lizenz ausgenommen ([README, Abschnitt License](https://github.com/SimplyPrint/open-filament-database#-license)).
- **Datenmodell** ([Schemas](https://github.com/SimplyPrint/open-filament-database/tree/main/schemas)):
  - Marke: Name, Website, Herkunftsland, Logo.
  - Material: Typ (PLA, PETG, …) je Marke.
  - Filament: Name der Produktlinie, Dichte, Durchmessertoleranz, Temperaturbereiche, Trocknung, Datenblatt-Links.
  - Variante: Farbname des Herstellers, `color_hex` (Pflicht; einzelner Wert oder Liste), Eigenschaften wie Glow oder Transluzenz, `discontinued`.
  - Größe: `filament_weight` und `diameter` (Pflicht), `empty_spool_weight`, Spulenmaße, `gtin`, Artikelnummer, Kauflinks.
- **Veröffentlichung:** statische Dateien, täglich neu gebaut, mit Datumsversion (`2026.12.18`) und einem `manifest.json` mit SHA-256 je Datei. Massendownloads: `json/all.json`, `json/all.json.gz` (3,6 MB), `json/all.ndjson`, `csv/*.csv` (brands, materials, filaments, variants, sizes, stores, purchase_links), `sqlite/filaments.db(.xz)` (4,0 MB komprimiert), dazu `spoolman/filaments.json` im Spoolman-Format und ein `api/v1/search-index.json`. Die Antworten tragen `Access-Control-Allow-Origin: *`.
- **Abdeckung:** 192 Marken, darunter Prusament, Bambu Lab, eSUN, Polymaker, SUNLU, extrudr, Das Filament, 3DJAKE, Fiberlogy, Spectrum, ELEGOO, Creality, Overture, JAYO, Kingroon, Anycubic, Geeetech, colorFabb, Fillamentum, FormFutura, Recreus, Filamentworld, Bavaria Filaments, Renkforce, Verbatim. 95 der 192 Marken sind laut Feld `source` aus der OpenPrintTag Database übernommen.
- **Schwächen:** Das Leergewicht der Spule fehlt bei rund 80 % der Größen. 1.190 Varianten tragen `#000000`, 674 `#ffffff`; wie viele davon Platzhalter statt echter Farbwerte sind, lässt sich aus den Daten nicht ablesen. Die Hex-Werte stammen überwiegend aus Herstellerangaben und Community-Beiträgen und sind nicht gemessen.

### SpoolmanDB

- Repository: <https://github.com/Donkie/SpoolmanDB> (MIT, „Copyright (c) 2024 Donkie“, angelegt 01/2024, 273 gemergte Pull Requests, letzter Commit 15.12.2026). Veröffentlicht über GitHub Pages: <https://donkie.github.io/SpoolmanDB/filaments.json> (6,4 MB unkomprimiert, `Access-Control-Allow-Origin: *`) und `materials.json`.
- **Datenmodell** ([README](https://github.com/Donkie/SpoolmanDB#filaments)): Die Quelldateien beschreiben je Hersteller Filamente mit Listen von Farben, Gewichten und Durchmessern; der Build multipliziert sie zu flachen Einträgen aus. Felder je Eintrag: `id`, `manufacturer`, `name`, `material`, `density`, `weight`, `spool_weight`, `spool_type`, `diameter`, `color_hex` oder `color_hexes`, `extruder_temp`, `bed_temp`, `finish`, `pattern`, `translucent`, `glow`, `multi_color_direction`, `transmission_distance`, `country_of_origin`.
- **Abdeckung:** 89 Hersteller, 90 Materialbezeichnungen, 10.128 Einträge. Größte Bestände: Polymaker (1.305), Extrudr (1.063), Formfutura (1.056), NOVTAU (513), eSun (322), Bambu Lab (312), Sunlu (295), Prusament (201). Auch Das Filament (115), 3DJAKE (81), R3D (105) und AmazonBasics sind enthalten; Fiberlogy (14) und Spectrum (9) nur dünn.
- **Schwächen:** Das README räumt ein, dass das Ausmultiplizieren ungültige Kombinationen erzeugen kann (eine Farbe, die es in einer Größe gar nicht gibt). Produktlinie und Farbe stecken gemeinsam im Feld `name`. Keine Versionsnummern, kein GTIN.
- **Nutzung im Vorbild:** Spoolman lädt die Datei vom Server aus von `EXTERNAL_DB_URL` (Standard: SpoolmanDB) und gleicht standardmäßig alle 3.600 Sekunden ab ([`spoolman/externaldb.py`](https://github.com/Donkie/Spoolman/blob/master/spoolman/externaldb.py), [`.env.example`](https://github.com/Donkie/Spoolman/blob/master/.env.example)). OFD bietet seine Daten im selben Format an ([docs/spoolman.md](https://github.com/SimplyPrint/open-filament-database/blob/main/docs/spoolman.md)).

### OpenPrintTag Database

- Repository: <https://github.com/OpenPrintTag/openprinttag-database> (MIT, angelegt 12/2025, 343 gemergte Pull Requests, letzter Commit 07.12.2026).
- YAML-Dateien: Marken, Materialien (eine Datei je Farbe, mit `primary_color.color_rgba`, Dichte, Temperaturen), Packungen (mit `gtin`, Nenngewicht, Durchmesser) und Spulendefinitionen. Laut README 146 Marken, 16.775 Materialien, 19.382 Packungen, 120 Spulen.
- Gedacht als Datenbasis für den NFC-Standard OpenPrintTag. Für dieses Projekt kein eigener Mehrwert, weil OFD diese Daten bereits übernimmt und zusätzlich fertige Sammelexporte anbietet. Interessant wird sie erst mit dem späteren Scannen.

### FilamentColors.xyz

- Website <https://filamentcolors.xyz/>, Code <https://github.com/itsthejoker/filamentcolors.xyz> (MIT). Laut [About-Seite](https://filamentcolors.xyz/about/) stehen Bilder, Texte und Daten unter CC BY 4.0.
- Öffentliche API unter `/api/` mit 2.258 Farbmustern von 329 Herstellern. Die Farben sind an gedruckten Mustern gemessen, also genauer als Herstellerangaben.
- Kein Produktkatalog: keine Spulengewichte, keine Größen. Der Betreiber bittet im README, die Daten einmal zu holen und selbst vorzuhalten, statt die API laufend abzufragen; `/api/version/` zeigt, ob sich etwas geändert hat. CC BY 4.0 verlangt eine Namensnennung.
- Für die erste Version nicht nötig; höchstens später als Quelle für genauere Farbwerte.

### Nicht geeignet

- **Slicer-Profile** (OrcaSlicer, PrusaSlicer, Bambu Studio; SimplyPrints `slicer-profiles-db` ohne Lizenzangabe im Repository): beschreiben Druckparameter je Material, keine Farben und keine Spulen.
- **3D Filament Profiles** (3dfilamentprofiles.com) und Shop-Kataloge der Hersteller: keine offene Lizenz gefunden, nicht weiter untersucht.
- **tronyx/rollcalldb**: sehr junges Ergänzungsprojekt zu OFD und SpoolmanDB für eine einzelne App, ohne nennenswerte Verbreitung.

## Nutzung für Vorschläge bei der Handeingabe

### Einbinden

Drei Wege kommen in Frage:

1. **Snapshot auf dem Server der Instanz (empfohlen).** Die Katalogdaten liegen in eigenen Tabellen der App-Datenbank. Die PWA fragt die Vorschläge bei der eigenen Instanz ab (Hersteller → Material → Produktlinie → Farbe → Größe). Die App ist laut Map ohnehin nur online nutzbar; die Vorschläge hängen so aber nicht an der Erreichbarkeit eines fremden Dienstes, und es gehen keine Eingaben der Nutzer an Dritte.
2. **Snapshot im Client.** Die Gesamtdatei ist dafür zu groß (OFD 3,6 MB komprimiert, SpoolmanDB 6,4 MB unkomprimiert), vor allem auf dem Smartphone. Nicht empfohlen.
3. **Direktabruf aus dem Browser.** Technisch möglich (beide Quellen senden CORS-Header, OFD bietet Pfade je Marke und Material), macht die Eingabe aber von fremden Servern abhängig und überträgt das Tippverhalten dorthin. Nicht empfohlen.

Für Weg 1 passt die Hierarchie der OFD am besten zum Begriff Filament = Hersteller/Material/Farbe: Marke, Materialtyp und Farbvariante sind getrennte Entitäten, die Produktlinie („PLA Silk“, „Galaxy“) liegt dazwischen. Als Importformat bieten sich die CSV-Dateien oder `sqlite/filaments.db` an, weil sie bereits relational vorliegen.

Übernommen werden sollten pro Vorschlag mindestens: Hersteller, Materialtyp, Produktlinie, Farbname, Hex-Wert (bei mehrfarbigen Filamenten die Liste), Füllgewicht, Durchmesser und, wo vorhanden, das Leergewicht der Spule. Die stabile UUID der OFD (Variante und Größe) sollte als Katalogbezug mitgespeichert werden; sie überlebt Umbenennungen, und `gtin` je Größe wäre später der Anknüpfungspunkt für das Scannen.

Wichtig für das Domänenmodell: Ein Vorschlag wird beim Anlegen in den eigenen Datensatz **kopiert**, nicht nur referenziert. Sonst ändern spätere Katalogkorrekturen rückwirkend den Bestand, und Filamente außerhalb des Katalogs wären nicht abbildbar.

### Aktualisieren

- **Mit dem Image ausliefern:** Ein Snapshot wird beim Bau des Docker-Images eingepackt und beim Start eingespielt. Einfach und ohne ausgehende Verbindungen, aber der Katalog ist so alt wie das Image.
- **Periodisch nachladen:** Ein Job auf dem Server holt den aktuellen Export. Bei OFD genügt ein Blick in `manifest.json` oder `api/v1/index.json` (Version, Commit, Prüfsummen), um Änderungen zu erkennen; die Daten ändern sich höchstens täglich. Spoolman macht es für SpoolmanDB stündlich; für einen privaten Kreis reicht täglich oder wöchentlich.
- **Empfehlung:** beides kombinieren. Ein gebündelter Snapshot als Grundbestand, damit eine frische Instanz ohne Netzabruf Vorschläge hat, und ein abschaltbarer Aktualisierungsjob. Der Import ersetzt die Katalogtabellen vollständig; weil Bestandsdaten Kopien sind, ist das gefahrlos.

### Lizenzpflichten in der App

- Den MIT-Lizenztext der OFD (und von SpoolmanDB, falls genutzt) mit ausliefern, etwa in einer Datei mit Drittlizenzen im Image.
- Einen Hinweis „Filament data from Open Filament Database“ mit Link in der Oberfläche anzeigen. Das ist erbeten, nicht verpflichtend, und kostet nichts.
- Markenlogos nicht übernehmen; sie sind von der MIT-Lizenz ausgenommen.

## Offen und nicht verifiziert

- **Qualität der Hex-Werte:** nicht stichprobenartig gegen Herstellerseiten geprüft. Der Anteil an Platzhalterfarben in OFD ist unbekannt.
- **Abdeckung für den konkreten Freundeskreis:** Welche Marken dort tatsächlich im Regal stehen, ist nicht bekannt. Geprüft wurde nur eine Liste verbreiteter Marken; in OFD nicht unter diesen Namen gefunden wurden unter anderem Amazon Basics, R3D, Material4Print, QIDI, Sovol, Ultimaker und BASF (R3D und AmazonBasics sind in SpoolmanDB enthalten).
- **Betriebsgarantien:** Für die Downloads der OFD sind weder Rate-Limits noch eine Verfügbarkeitszusage dokumentiert. Die OFD hängt an einem Unternehmen (SimplyPrint), SpoolmanDB an einer Einzelperson. Die MIT-Lizenz erlaubt in beiden Fällen, mit einem alten Snapshot weiterzuarbeiten.
- **Innere Struktur von `json/all.json`** der OFD wurde nicht im Detail gelesen; die Aussagen zum Datenmodell stützen sich auf die Schemas und die CSV-Exporte.
- **Überschneidung der Kataloge:** Wie viele Einträge von SpoolmanDB in OFD fehlen und umgekehrt, wurde nicht abgeglichen; die Herstellernamen sind unterschiedlich geschrieben („eSun“ und „eSUN 3D“, „Sunlu“ und „SUNLU“), ein Zusammenführen bräuchte eine Zuordnungstabelle.
- **Lizenz von FilamentColors.xyz:** CC BY 4.0 ist der About-Seite entnommen; ein eigener Lizenztext für die Daten im Repository wurde nicht gesucht.
- **Rechtliche Einordnung** (Datenbankherstellerrecht, Markenrecht an Hersteller- und Farbnamen) wurde nicht geprüft; die Aussagen beschränken sich auf die Lizenztexte der Projekte.

## Methode

- Repository-Metadaten, READMEs, Lizenzdateien, Schemas und Commit-Zahlen über die GitHub-API der jeweiligen Projekte.
- Zählungen am 18.12.2026 aus den veröffentlichten Dateien: `https://donkie.github.io/SpoolmanDB/filaments.json`, `https://api.openfilamentdatabase.org/csv/{brands,variants,sizes}.csv`, `https://api.openfilamentdatabase.org/api/v1/index.json`, `https://api.openfilamentdatabase.org/spoolman/filaments.json`, `https://filamentcolors.xyz/api/swatch/` und `/api/manufacturer/` (Feld `count`).
- Zahlen der OpenPrintTag Database aus deren README (automatisch gepflegt); die Dateizahlen im Repository liegen geringfügig darüber.
