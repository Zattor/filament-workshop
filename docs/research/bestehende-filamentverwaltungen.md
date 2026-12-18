# Bestehende Filamentverwaltungen

Recherche zu Ticket [#2](https://github.com/Zattor/filament-workshop/issues/2) der Map [#1](https://github.com/Zattor/filament-workshop/issues/1).
Stand: 18.12.2026. Alle Angaben stammen aus den Repositories und der offiziellen Dokumentation der Projekte (Quellen jeweils verlinkt); Sterne, Lizenz und letzter Push kommen aus der GitHub-API am Stichtag.

## Kurzantwort

- Es gibt viele selbst gehostete Filamentverwaltungen. Der Platzhirsch ist **Spoolman** (MIT, rund 3.200 Sterne, aktiv gepflegt). Fast das ganze Ökosystem (Drucker, Waagen, NFC, Home Assistant) dockt an dessen REST-API an.
- **Keines der gefundenen Projekte hat einen Freundeskreis**: Freundschaften zwischen Konten, gezielte Freigabe an Freunde und Anfragen nach Filament fehlen überall.
- Spoolman hat **bewusst keine Anmeldung und keine Konten**; im Datenmodell gibt es keinen Besitzer. Darauf aufzubauen hieße, Konten, Besitz und Sichtbarkeit in jede Abfrage nachzurüsten, gegen die erklärte Linie des Projekts.
- Am nächsten an unserem Ziel liegt **Filadex** (MIT): Bestand pro Konto und Freigabe per öffentlichem Link. Es ist aber klein (22 Sterne), kennt keine Freunde und keine Anfragen.
- **Empfehlung: eigene Anwendung bauen**, aber drei Dinge übernehmen: das bewährte Datenmodell Hersteller → Filament → Spule, einen offenen Herstellerkatalog (SpoolmanDB oder Open Filament Database, beide MIT) und später gegebenenfalls eine Spoolman-kompatible Schnittstelle für die Druckeranbindung.

## Überblick

| Projekt | Lizenz | Sterne | Letzter Push | Konten | Bestand gehört | Teilen | Docker |
| --- | --- | --- | --- | --- | --- | --- | --- |
| [Spoolman](https://github.com/Donkie/Spoolman) | MIT | 3.193 | 17.12.2026 | keine | der Instanz | nein | ja |
| [FilaMan](https://github.com/Fire-Devils/filaman-system) | MIT | 116 | 18.12.2026 | ja, Rollen, OIDC | der Instanz | nein (alle lesen alles) | ja |
| [Filadex](https://github.com/the-luap/filadex) | MIT | 22 | 24.10.2026 | ja, Admin legt an | dem Konto | öffentlicher Link, ganz oder je Material | ja |
| [SpoolBeacon](https://github.com/SytxLabs/SpoolBeacon) | MIT | 2 | 10.12.2026 | ja, Admin/Member/Viewer | der Instanz | nein | ja |
| [Bambuddy](https://github.com/maziggy/bambuddy) | AGPL-3.0 | 3.558 | 18.12.2026 | ja, Gruppen und Rechte | nicht geprüft | nein | ja |
| [Layerhouse](https://github.com/edheltzel/layerhouse) | MIT | 2 | 09.12.2026 | nicht geprüft | nicht geprüft | nein | nein (Cloudflare Worker) |
| [SpoolHub](https://github.com/spoolhub/spoolhub) | AGPL-3.0 | 8 | 29.07.2026 | nicht erwähnt | der Instanz | nein | ja |
| [Filatrack](https://github.com/MrDiamondDog/filatrack) | GPL-3.0 | 62 | 12.08.2026 | ja (Pocketbase) | dem Konto | nur auf der Roadmap | selbst hostbar |
| [OctoPrint-FilamentManager](https://github.com/malnvenshorn/OctoPrint-FilamentManager) | AGPL-3.0 | 132 | 15.11.2021 | über OctoPrint | der Instanz | nein | nein (Plugin) |

Nicht in der Tabelle, weil an Hardware oder einen Druckerhersteller gebunden: [SpoolEase](https://github.com/yanshay/SpoolEase) (ESP32 mit NFC und Waage, 603 Sterne), [OpenSpool](https://github.com/spuder/OpenSpool) (RFID, 804 Sterne), [OctoPrint-SpoolManager](https://github.com/OllisGit/OctoPrint-SpoolManager) (Plugin, keine Lizenzdatei von GitHub erkannt) sowie Dutzende Brücken und Begleit-Apps rund um Spoolman.

## Spoolman im Detail

**Was es kann** ([README](https://github.com/Donkie/Spoolman/blob/master/README.md)): Verwaltung von Herstellern, Filamenten und Spulen; Suche, Gruppierung und Filter; eigene Zusatzfelder; Etiketten mit QR-Code; Lagerorte; Websocket-Aktualisierung; Prometheus-Metriken; 18 Sprachen. Datenbanken: SQLite, PostgreSQL, MySQL, CockroachDB. Anbindungen an Moonraker/Klipper, OctoPrint, Home Assistant. Aktuelles Release: v0.27.1 vom 31.10.2026.

**Lizenz**: MIT ([LICENSE](https://github.com/Donkie/Spoolman/blob/master/LICENSE)). Ein Fork oder die Übernahme von Code wäre rechtlich unproblematisch.

**Betrieb**: Docker ist der empfohlene Weg, mit fertiger Compose-Vorlage ([Wiki: Installation](https://github.com/Donkie/Spoolman/wiki/Installation)).

**API**: REST unter `/api/v1/` mit OpenAPI-Dokumentation, dazu Websockets für Änderungen ([API-Dokumentation](https://donkie.github.io/Spoolman/)). Die API ist der De-facto-Standard, an den Drittwerkzeuge andocken.

**Datenmodell** ([`spoolman/database/models.py`](https://github.com/Donkie/Spoolman/blob/master/spoolman/database/models.py)):

- `Vendor`: Name, Leergewicht der Spule, Kommentar.
- `Filament`: gehört optional zu einem Vendor; Name, Material, Farbe (`color_hex`, auch mehrfarbig), Dichte, Durchmesser, Nettogewicht, Preis, Artikelnummer, Temperaturen.
- `Spool`: gehört zu genau einem Filament; `initial_weight`, `used_weight`, `spool_weight`, Lagerort als Freitext, Chargennummer, `archived`, Zeitstempel für erste und letzte Nutzung.
- Zusatzfelder als Schlüssel-Wert-Tabellen je Entität; `Tag` für NFC/RFID.

Das deckt sich mit unserem Vokabular: Filament = Hersteller/Material/Farbe, Spule = physisches Exemplar mit Restmenge. Die Restmenge ergibt sich dort aus Anfangsgewicht minus verbrauchtem Gewicht.

**Mehrbenutzer**: nicht vorhanden, und zwar absichtlich. Im Quelltext steht wörtlich: „Spoolman has no authentication by design; the boundary that protects a user's data is the network.“ ([`spoolman/security.py`](https://github.com/Donkie/Spoolman/blob/master/spoolman/security.py)). Keine Tabelle hat einen Besitzer oder Nutzerbezug. Die Wünsche danach sind seit 2024 offen ([#501 „Authentication and/or multi-tenancy“](https://github.com/Donkie/Spoolman/issues/501), [#852 „Multi-User Support“](https://github.com/Donkie/Spoolman/issues/852)); der Maintainer verweist in #501 auf Authentifizierung per Reverse Proxy. In #501 schreiben mehrere Nutzer, dass sie Spulen mit Freunden teilen und dafür getrennte Instanzen betreiben: der Bedarf, den wir abdecken wollen, ist dort also sichtbar und unbedient.

**Erweiterbarkeit**: Es gibt kein Plugin-System. Erweitern heißt: Zusatzfelder nutzen, per API von außen andocken oder forken.

**Herstellerkatalog**: Spoolman lädt Vorschläge aus [SpoolmanDB](https://github.com/Donkie/SpoolmanDB) (MIT, 223 Sterne), einer per GitHub Pages veröffentlichten JSON-Datei mit Herstellern, Filamenten (Material, Dichte, Gewichte, Durchmesser, Farben mit Hex-Code) und Materialien. Die Quelle ist per `EXTERNAL_DB_URL` austauschbar ([`.env.example`](https://github.com/Donkie/Spoolman/blob/master/.env.example)).

## Die übrigen Kandidaten

**FilaMan** ([README](https://github.com/Fire-Devils/filaman-system/blob/main/README.md), MIT): FastAPI-Backend, Astro-Frontend, Docker. Sehr großer Funktionsumfang (Druckaufträge, Etiketten, Plugins, ESP32-Waage, MCP-Server, OIDC-Login, Import aus Spoolman, eigene Community-Datenbank). Konten mit Rollen `viewer`, `user`, `admin`. Entscheidend für uns: Der Bestand gehört der Instanz, nicht dem Konto. Die Spulentabelle hat keinen Besitzer ([`models/spool.py`](https://github.com/Fire-Devils/filaman-system/blob/main/backend/app/models/spool.py)), und laut [`docs/permissions.md`](https://github.com/Fire-Devils/filaman-system/blob/main/docs/permissions.md) darf jeder angemeldete Nutzer alles lesen; Rechte greifen erst beim Schreiben. Das ist das Modell „eine Werkstatt, mehrere Mitarbeiter“, nicht „mehrere Bestände, die man einander zeigt“.

**Filadex** ([README](https://github.com/the-luap/filadex/blob/main/README.md), MIT): Node/TypeScript, PostgreSQL oder SQLite, Compose-Vorlagen. Als einziges Projekt mit Bestand pro Konto: `filament_types` und `filaments` tragen eine `user_id` ([`shared/schema.ts`](https://github.com/the-luap/filadex/blob/main/shared/schema.ts)). Teilen gibt es als öffentlichen Link, entweder für die ganze Sammlung oder je Material (Tabelle `user_sharing` mit `material_id` und `is_public`); die geteilte Ansicht braucht keine Anmeldung. Es fehlen: Freundschaften, Freigabe nur an bestimmte Personen, Anfragen. Das Projekt bezeichnet sich selbst als vollständig KI-generiert und hat eine kleine Nutzerbasis.

**SpoolBeacon** ([README](https://github.com/SytxLabs/SpoolBeacon/blob/master/README.md), MIT): Python, MariaDB, Compose. Schwerpunkt Einkauf: Preisbeobachtung in Shops und Preisalarme, dazu Bestand, Druckaufträge, REST-API mit Bearer-Token. Rollen Admin/Member/Viewer auf einem gemeinsamen Bestand. Sehr jung und kaum verbreitet.

**Bambuddy** ([README](https://github.com/maziggy/bambuddy/blob/main/README.md), AGPL-3.0): Leitstand für Bambu-Lab-Drucker mit eingebautem Spulenbestand, Gruppen und feingranularen Rechten. Der Bestand ist dort Nebenfunktion der Druckersteuerung; für uns thematisch daneben, und die AGPL würde bei Codeübernahme auf unsere Anwendung durchschlagen.

**Layerhouse** ([README](https://github.com/edheltzel/layerhouse/blob/master/README.md), MIT): als mobile PWA gebaut, optisch und in der Bedienung am nächsten an unserer Vorstellung (Erfassen am Regal, Vorschläge aus der Open Filament Database). Läuft aber auf Cloudflare Workers mit D1/R2/KV statt in Docker. Brauchbar als Anschauungsmaterial für die Oberfläche, nicht als Basis.

**SpoolHub** (AGPL-3.0), **Filatrack** (GPL-3.0; „Filament/storage sharing“ steht nur auf der Roadmap), **OctoPrint-FilamentManager** (AGPL-3.0, seit 2021 ohne Push): für uns ohne Mehrwert gegenüber den oben genannten.

**Open Filament Database** ([README](https://github.com/SimplyPrint/open-filament-database/blob/main/README.md), MIT, von SimplyPrint gepflegt): keine Verwaltung, sondern ein zweiter offener Herstellerkatalog neben SpoolmanDB, mit statischer REST-API und Downloads als JSON, NDJSON, SQLite und CSV; es gibt einen fertigen Export im SpoolmanDB-Format. Die Betreiber bitten um Namensnennung.

## Können wir auf einem der Projekte aufbauen?

**Spoolman forken**: nicht empfohlen. Die Lizenz erlaubt es, aber es fehlt genau das, was unsere Anwendung ausmacht. Konten, Besitz je Spule, Sichtbarkeit je Betrachter und Anfragen müssten in ein Datenmodell und eine API eingezogen werden, die beides ausdrücklich nicht vorsehen; jede Abfrage und jeder Websocket-Kanal wäre betroffen. Der Fork würde dauerhaft vom Original abweichen und dessen laufende Entwicklung (täglich Commits) kaum noch aufnehmen können. Dazu kommt ein Funktionsumfang (Zusatzfelder, Etiketten-Designer, vier Datenbanken, Prometheus), den wir für die erste Version nicht brauchen, aber mitpflegen müssten.

**Spoolman unverändert als Backend nutzen und unsere App davorsetzen**: ebenfalls nicht empfohlen. Ohne Besitzer im Datenmodell müssten wir die Zuordnung Spule → Konto außerhalb führen (eigene Datenbank oder Zusatzfelder) und zwei Systeme konsistent halten. Eine Spoolman-Instanz je Nutzer widerspricht der Vorgabe „eine gemeinsame Instanz“.

**Filadex forken**: denkbar, aber nicht empfohlen. Es ist das einzige Projekt mit Bestand pro Konto, und die Lizenz passt. Dagegen sprechen die kleine Nutzerbasis, die unbekannte Codequalität und dass Freunde und Anfragen trotzdem neu zu bauen wären. Wir würden uns an einen fremden Stack binden, bevor unser Tech-Stack-Ticket entschieden ist.

**FilaMan forken**: nicht empfohlen. Technisch solide und mit Konten, aber auf einen gemeinsamen Bestand ausgelegt und mit einem Umfang, der unsere erste Version um ein Vielfaches übersteigt.

**Eigene Anwendung**: empfohlen. Der Kern der ersten Version (Hersteller/Filament/Spule mit Restmenge, Konten, Freunde, Freigabe, Anfragen) ist überschaubar, und der Freundeskreis ist ohnehin Neuentwicklung. Sinnvoll zu übernehmen sind:

1. **Datenmodell**: die Dreiteilung Hersteller → Filament → Spule und die Felder von Spoolman als Vorlage, ergänzt um den Besitzer der Spule.
2. **Herstellerkatalog**: SpoolmanDB oder die Open Filament Database als Quelle für die Vorschläge bei der Handeingabe. Beide sind MIT-lizenziert und als statische JSON-Daten abrufbar. Welche von beiden, sollte das Ticket zum Herstellerkatalog entscheiden.
3. **Später**: eine Spoolman-kompatible Teil-API würde die vorhandenen Drucker-, Waagen- und NFC-Werkzeuge anschließbar machen, sobald Druckeranbindung und Scannen in den Umfang kommen. FilaMan geht diesen Weg bereits mit einem Kompatibilitäts-Plugin ([`docs/spoolman-compatibility.md`](https://github.com/Fire-Devils/filaman-system/blob/main/docs/spoolman-compatibility.md)). Für die erste Version ist das nicht nötig; es genügt, das Modell nicht unnötig davon wegzuführen.

## Worin sich unsere Anwendung unterscheidet

| Thema | Bestehende Werkzeuge | Unsere Anwendung |
| --- | --- | --- |
| Besitz | Bestand gehört der Instanz (Ausnahme Filadex, Filatrack) | Jede Spule gehört einem Konto |
| Sichtbarkeit | alle sehen alles, oder niemand außer mir, oder öffentlicher Link | nur Freunde sehen, und nur den freigegebenen Bestand |
| Beziehungen zwischen Konten | Rollen (Admin, Nutzer, Betrachter) | Freundschaften unter Gleichen |
| Anfragen nach Filament | nirgends vorhanden | Kernfunktion |
| Schwerpunkt | Verbrauch automatisch mitzählen (Drucker, Waage, NFC) | Überblick im Freundeskreis; Restmenge von Hand geschätzt |
| Bedienung | Desktop-Weboberfläche, teils responsiv | installierbare PWA für iOS und Android |
| Umfang | Etiketten, Druckaufträge, Preise, Plugins, Statistik | bewusst schmal |

Der Unterschied liegt also nicht in der Bestandsverwaltung selbst (die ist gelöst und gut verstanden), sondern im sozialen Teil: Freunde, Freigabe, Anfrage. Dafür gibt es kein Vorbild unter den Filamentverwaltungen.

## Was offen bleibt

- **„Tenant support“ bei FilaMan**: Das README nennt Mandantenfähigkeit. In den geprüften Modellen (Spule, Filament, Lagerort, Nutzer, Rollen) gibt es keine Mandanten- oder Besitzerspalte. Ob und wie Mandanten umgesetzt sind, wurde nicht abschließend geklärt.
- **PWA-Fähigkeit der bestehenden Werkzeuge**: Die READMEs von Spoolman, FilaMan, Filadex und SpoolBeacon erwähnen keine installierbare PWA. Ob ein Web-Manifest ausgeliefert wird, wurde nicht im Betrieb geprüft.
- **Bambuddy und Layerhouse**: Ob der Bestand dort je Konto getrennt ist, wurde nicht geprüft; für die Empfehlung ist es unerheblich.
- **Vollständigkeit**: Gesucht wurde auf GitHub und per Websuche. Projekte auf GitLab, Codeberg oder ohne englische Beschreibung können fehlen. Reine Cloud-Dienste und kommerzielle Angebote wurden nicht betrachtet, weil sie nicht selbst gehostet sind.
- **Codequalität** von Filadex und FilaMan wurde nicht bewertet, nur Datenmodell und Dokumentation gelesen.
- **Sterne und Aktivität** sind eine Momentaufnahme vom 18.12.2026.
