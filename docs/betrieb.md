# Betriebsanleitung

Diese Anleitung richtet sich an dich als Betreiber einer Instanz. Sie beschreibt, wie du die Instanz aufsetzt, sicherst, wiederherstellst und aktualisierst, und welche Befehle es für dich im Container gibt.

Die Instanz läuft als ein Container aus dem fertigen Image `ghcr.io/zattor/filament-workshop`. Davor steht Caddy, das HTTPS übernimmt und die Zertifikate selbst holt. Alles, was die Instanz dauerhaft braucht, liegt in einem Docker-Volume.

## Voraussetzungen

- Ein Rechner mit Docker und Docker Compose (Version 2.23 oder neuer), 64 Bit (amd64 oder arm64, also auch ein Raspberry Pi 4 oder 5 mit 64-Bit-System).
- Eine Domain, deren DNS-Eintrag (A und/oder AAAA) auf diesen Rechner zeigt, zum Beispiel `filament.example.org`.
- Die Ports 80 und 443 sind von außen erreichbar, damit Caddy das Zertifikat holen kann. Hast du schon einen eigenen Proxy oder einen Tunnel, lies [Ohne Caddy](#ohne-caddy).

## Aufsetzen

1. Lege ein Verzeichnis an und hole die Compose-Datei und die Beispieldatei für die Einstellungen:

   ```sh
   mkdir filament-workshop && cd filament-workshop
   curl -fsSLO https://raw.githubusercontent.com/Zattor/filament-workshop/main/compose.yaml
   curl -fsSL -o .env https://raw.githubusercontent.com/Zattor/filament-workshop/main/.env.example
   ```

2. Trage in `.env` mindestens die beiden Pflichtangaben ein:

   | Variable | Pflicht | Bedeutung |
   | --- | --- | --- |
   | `PUBLIC_URL` | ja | Die öffentliche Adresse der Instanz, zum Beispiel `https://filament.example.org`. Aus ihr baut die Instanz die Links für Einladungen und Rücksetzlinks. |
   | `DOMAIN` | ja | Die Domain, für die Caddy das Zertifikat holt, in der Regel der Rechnername aus `PUBLIC_URL`. |
   | `BACKUP_COUNT` | nein | Wie viele Sicherungen die Instanz aufbewahrt. Vorgabe: 7. |
   | `BACKUP_HOST_DIRECTORY` | nein | Ein Verzeichnis auf dem Rechner für die Sicherungen statt des Daten-Volumes, siehe [Sicherungen auf dem Rechner ablegen](#sicherungen-auf-dem-rechner-ablegen). |
   | `TIME_ZONE` | nein | Die Zeitzone der Instanz, zum Beispiel `Europe/Vienna`. Vorgabe: `Europe/Berlin`. |

3. Starte die Instanz:

   ```sh
   docker compose up -d
   ```

   Beim ersten Start legt die Instanz die Datenbank an und liest den Katalog ein; das dauert einen Moment. `docker compose ps` zeigt die Instanz als `healthy`, sobald sie bereit ist.

4. Hole dir die erste Einladung aus dem Protokoll:

   ```sh
   docker compose logs app | grep invitation
   ```

   Solange es kein Konto gibt, schreibt die Instanz bei jedem Start einen Einladungslink ins Protokoll. Wer ihn einlöst, wird Betreiber, also du. Alle weiteren Einladungen stellst du danach in der App unter „Mehr“ → „Einladungen“ aus.

### Ohne Caddy

Hast du schon einen Proxy (etwa Traefik, nginx oder einen Tunnel wie Cloudflare Tunnel), lässt du Caddy weg und startest immer nur die Instanz, auch beim Aktualisieren:

```sh
docker compose up -d app
```

`DOMAIN` muss trotzdem in `.env` stehen, wird dann aber nicht verwendet. Die Instanz spricht nur HTTP auf Port 8080 und wertet die Header `X-Forwarded-Proto` und `X-Forwarded-For` deines Proxys aus; dein Proxy muss sie setzen. Läuft dein Proxy nicht im selben Docker-Netz, mache den Port mit einer Datei `compose.override.yaml` neben `compose.yaml` nur auf dem Rechner selbst erreichbar:

```yaml
services:
  app:
    ports:
      - "127.0.0.1:8080:8080"
```

Öffne Port 8080 nie direkt ins Internet: Ohne Proxy davor gibt es kein HTTPS.

## Was wo liegt

Alles Dauerhafte liegt im Volume `filament-workshop_data`, im Container unter `/data`:

- `filament.db`: die Datenbank (SQLite), unverschlüsselt.
- `keys/`: die Schlüssel für die Sitzungs-Cookies. Weil sie im Volume liegen, bleiben alle angemeldet, wenn der Container neu startet oder ersetzt wird.
- `backups/`: die Sicherungen, sofern du kein Verzeichnis auf dem Rechner angegeben hast.

Caddy hält seine Zertifikate im Volume `filament-workshop_caddy`.

Die Instanz protokolliert nur auf die Standardausgabe; `docker compose logs app` zeigt das Protokoll. Docker behält davon je Dienst höchstens drei Dateien zu 10 MB. Im Protokoll stehen keine E-Mail-Adressen, Nachrichten oder Notizen und keine IP-Adressen von Zugriffen.

## Sichern

Die Instanz sichert sich selbst, ohne Cron oder Skript:

- täglich einmal,
- vor jeder Umstellung der Datenbank beim Start einer neuen Version,
- und sofort, wenn du es mit dem Befehl `backup` verlangst (siehe [Betreiberbefehle](#betreiberbefehle)).

Nach dem Start und nach jeder täglichen Sicherung schreibt die Instanz ins Protokoll, wann die nächste tägliche Sicherung fällig ist (in UTC).

Eine Sicherung ist eine vollständige, in sich stimmige Kopie der Datenbank, aufgenommen im laufenden Betrieb. Sie heißt nach dem Zeitpunkt (UTC) und dem Anlass, zum Beispiel `filament-20260615T100000Z-daily.db` (täglich), `…-before-migration.db` (vor einer Umstellung) oder `…-manual.db` (per Befehl). Alle zählen zur selben Aufbewahrung: Die Instanz behält die letzten `BACKUP_COUNT` (Vorgabe 7) und löscht ältere.

Die Instanz lädt Sicherungen nirgends hoch. Liegen sie nur im Volume, gehen sie mit der Platte verloren. Kopiere sie deshalb regelmäßig woandershin oder lege sie auf ein eigenes Verzeichnis.

Die Sicherungen enthalten auch die Daten von Konten, die inzwischen gelöscht sind, bis neuere Sicherungen sie nach und nach ersetzt haben. Das steht so auch im Datenhinweis.

### Sicherungen auf dem Rechner ablegen

Mit `BACKUP_HOST_DIRECTORY` legt die Instanz die Sicherungen in ein Verzeichnis des Rechners, etwa auf einer zweiten Platte oder einem eingebundenen Netzlaufwerk. Die Sicherungen landen dort im Unterverzeichnis `backups`, das die Instanz selbst anlegt. Der Prozess im Container läuft unter der UID 1654; sie muss in das Verzeichnis schreiben dürfen:

```sh
sudo mkdir -p /srv/filament-workshop
sudo chown 1654:1654 /srv/filament-workshop
```

```sh
# in .env
BACKUP_HOST_DIRECTORY=/srv/filament-workshop
```

Die Sicherungen liegen dann in `/srv/filament-workshop/backups`.

Danach `docker compose up -d`, damit die Änderung greift.

### Eine Sicherung aus dem Volume holen

Liegen die Sicherungen im Volume, kopierst du eine so auf den Rechner:

```sh
docker compose cp app:/data/backups/filament-20260615T100000Z-daily.db .
```

`docker compose exec app ls` geht nicht, weil das Image keine Shell enthält. Die Liste der Sicherungen zeigt dir ein Hilfscontainer:

```sh
docker run --rm -v filament-workshop_data:/data busybox ls -l /data/backups
```

## Wiederherstellen

Einen Befehl zum Wiederherstellen gibt es nicht; du ersetzt die Datenbank von Hand durch eine Sicherung.

1. Halte die Instanz an:

   ```sh
   docker compose stop app
   ```

2. Ersetze die Datenbank durch die gewünschte Sicherung. Die bisherige Datenbank bleibt samt ihren Hilfsdateien `filament.db-wal` und `filament.db-shm` als `….before-restore` liegen. Die Hilfsdateien dürfen nicht neben der wiederhergestellten Datenbank bleiben, sonst mischt SQLite den alten Stand wieder hinein.

   Liegt die Sicherung im Volume:

   ```sh
   docker run --rm -v filament-workshop_data:/data busybox sh -c '
     cd /data &&
     mv filament.db filament.db.before-restore &&
     for f in filament.db-wal filament.db-shm; do [ ! -e $f ] || mv $f $f.before-restore; done &&
     cp backups/filament-20260615T100000Z-daily.db filament.db &&
     chown 1654:1654 filament.db'
   ```

   Liegt sie auf dem Rechner, binde ihr Verzeichnis zusätzlich ein, zum Beispiel mit `-v /srv/filament-workshop:/restore` und `cp /restore/backups/… filament.db`.

3. Starte die Instanz wieder:

   ```sh
   docker compose start app
   ```

   Stammt die Sicherung von einer älteren Version, stellt die Instanz die Datenbank beim Start selbst um.

**Wichtig:** Die Sicherung kennt alle Konten, die es zu ihrem Zeitpunkt gab. Wer sein Konto seither gelöscht hat oder von dir gelöscht wurde, ist nach der Wiederherstellung wieder da, samt Bestand. Lösche diese Konten danach erneut in der App unter „Mehr“ → „Konten“ mit „Konto löschen“.

Auch alles andere steht wieder auf dem Stand der Sicherung, etwa Passwörter, die seither geändert wurden.

## Aktualisieren

```sh
docker compose pull
docker compose up -d
```

Hast du Caddy weggelassen, nimm auch hier `docker compose up -d app`, sonst startet Caddy mit.

Die Compose-Datei nutzt das Image mit dem Major-Tag (`:1`). Ein `pull` holt also jede neue Version ohne brechende Änderungen. Beim Start stellt die Instanz die Datenbank selbst um, falls die neue Version das braucht, und legt vorher eine Sicherung ab (`…-before-migration.db`). Rückwärts geht das nicht: Willst du zurück auf eine ältere Version, stelle diese Sicherung wieder her.

Eine neue Major-Version (etwa `:2`) bekommst du nur, wenn du den Tag in `compose.yaml` änderst; lies vorher die Hinweise zur Version auf GitHub. Wer eine bestimmte Version festhalten will, trägt den vollen Tag ein, zum Beispiel `ghcr.io/zattor/filament-workshop:1.2.0`.

Die Instanz sucht nicht selbst nach neuen Versionen. Welche Version läuft, siehst du in der App unter „Mehr“ unterhalb der Betreiberseiten. Die verfügbaren Versionen stehen unter [Releases](https://github.com/Zattor/filament-workshop/releases) und in der [Container Registry](https://github.com/Zattor/filament-workshop/pkgs/container/filament-workshop).

## Betreiberbefehle

Die Befehle laufen im Container der laufenden Instanz, die du dafür nicht anhalten musst. Ihre Ausgabe ist englisch.

| Befehl | Was er tut |
| --- | --- |
| `docker compose exec app dotnet FilamentWorkshop.Web.dll backup` | Legt sofort eine Sicherung ab, etwa vor einem Eingriff. Die Sicherung zählt zur Aufbewahrung. |
| `docker compose exec app dotnet FilamentWorkshop.Web.dll reset-operator-password` | Gibt einen Rücksetzlink für dein Konto als Betreiber aus, falls du dein Passwort vergessen hast. Er gilt 24 Stunden und nur einmal; ein früherer Rücksetzlink gilt danach nicht mehr. |
| `docker compose exec app dotnet FilamentWorkshop.Web.dll transfer-operator <Nutzername>` | Macht den Nutzer mit diesem Nutzernamen zum Betreiber. Du bist danach ein gewöhnlicher Nutzer. |
| `docker compose exec app dotnet FilamentWorkshop.Web.dll health-check` | Fragt die Instanz nach ihrem Zustand; dasselbe tut der Healthcheck des Containers. |

Rücksetzlinks für andere Nutzer stellst du in der App unter „Mehr“ → „Konten“ aus; dort löschst du auch ihre Konten. Dein eigenes Konto kannst du als Betreiber nicht löschen; übertrage die Betreiberrolle vorher an einen anderen Nutzer. Die Instanz verschickt keine E-Mails; Einladungen und Rücksetzlinks gibst du selbst weiter, etwa per Messenger.

## Zustand

Die Instanz meldet unter `/health`, ob sie ihre Datenbank erreicht. Der Healthcheck des Containers fragt das alle 30 Sekunden ab; `docker compose ps` zeigt das Ergebnis. Nach einem Absturz startet Docker die Instanz von selbst neu.

## Image selbst bauen

Statt das fertige Image zu holen, kannst du es aus dem Quellcode bauen:

```sh
git clone https://github.com/Zattor/filament-workshop.git
cd filament-workshop
cp .env.example .env   # und ausfüllen
docker compose -f compose.yaml -f compose.build.yaml up -d --build
```

Ein so gebautes Image zeigt als Version `0.0.0-local`.

## Hinweis

Die Anwendung ist für einen privaten Kreis von Freunden gedacht. Sie strebt keine förmliche DSGVO-Konformität an und ersetzt keine rechtliche Prüfung. Wer sie anders betreibt, klärt das selbst.
