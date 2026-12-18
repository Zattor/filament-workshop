# Filamentverwaltung

Verwaltung von 3D-Druck-Filamenten für einen privaten Freundeskreis: eigener Bestand, Einblick in freigegebene Bestände von Freunden und Anfragen nach Filament.

## Sprache

**Filament**:
Ein einzelnes physisches Stück Druckmaterial, das einem Nutzer gehört, mit eigenen Angaben zu Hersteller, Material und Farbe sowie eigener Restmenge. Drei Rollen derselben Sorte sind drei Filamente; ob das Material auf einem Träger sitzt oder ein Refill ist, spielt keine Rolle.
_Vermeiden_: Spule, Rolle, Sorte, Artikel, Produkt

**Farbname**:
Die Bezeichnung der Farbe eines Filaments in Worten, in der Regel die des Herstellers.
_Vermeiden_: Farbbezeichnung, Farbe (für den Namen allein)

**Farbwert**:
Der eine Farbton, unter dem ein Filament in Listen wiedererkannt wird; bei mehrfarbigen Filamenten die Hauptfarbe. Jedes Filament hat genau einen.
_Vermeiden_: Hex, Farbcode

**Palette**:
Die feste, für alle Nutzer gleiche Auswahl an Grundfarben, aus der man den Farbwert eines Filaments ohne Vorschlag wählt. Ein frei gewählter Farbwert verändert sie nicht.
_Vermeiden_: Farbliste, Farbschema

**Nenngewicht**:
Die Menge Material in Gramm, mit der ein Filament verkauft wurde.
_Vermeiden_: Füllmenge, Spulengröße

**Restmenge**:
Die von Hand geschätzte Menge Material in Gramm, die von einem Filament noch übrig ist.
_Vermeiden_: Füllstand, Restgewicht, Verbrauch

**Ungeöffnet**:
Kennzeichen eines Filaments, das noch originalverpackt ist. Es ist unabhängig von der Restmenge: Ein volles, aber geöffnetes Filament ist nicht ungeöffnet.
_Vermeiden_: neu, versiegelt

**Bestand**:
Alle Filamente eines Nutzers. Jeder Nutzer hat genau einen Bestand, ohne Unterteilung in Lager oder Orte.
_Vermeiden_: Lager, Inventar

**Freigabe**:
Die Festlegung eines Nutzers, welche seiner Freunde seinen Bestand sehen. Sie gilt für den ganzen Bestand, ist einseitig und braucht keine Zustimmung; ohne Zutun umfasst sie alle Freunde.
_Vermeiden_: Teilen, Berechtigung, Sichtbarkeit

**Verborgen**:
Kennzeichen eines Filaments, das trotz Freigabe kein Freund sieht.
_Vermeiden_: privat, versteckt, nicht freigegeben

**Anfrage**:
Die Bitte eines Nutzers an einen Freund, genau ein Filament aus dessen Bestand zu bekommen: geliehen, als Teilmenge oder ganz.
_Vermeiden_: Bestellung, Reservierung, Leihe

**Besitzer**:
Der Nutzer, in dessen Bestand ein Filament liegt; in einer Anfrage derjenige, der gefragt wird.
_Vermeiden_: Eigentümer, Verleiher, Anbieter

**Anfragender**:
Der Nutzer, der eine Anfrage stellt.
_Vermeiden_: Leiher, Empfänger, Interessent

**Verliehen**:
Kennzeichen eines Filaments, das der Besitzer einem Anfragenden übergeben, aber noch nicht zurückbekommen hat. Es bleibt im Bestand des Besitzers.
_Vermeiden_: ausgeliehen, unterwegs, reserviert

**Hinfällig**:
Zustand einer Anfrage, die ohne Zutun der Beteiligten geendet hat, weil ihr Gegenstand oder einer der beiden nicht mehr erreichbar ist. Ein Grund wird nicht genannt.
_Vermeiden_: abgelaufen, storniert, ungültig

**Ungelesen**:
Kennzeichen einer Anfrage aus Sicht einer der beiden Seiten: Die Gegenseite oder die Instanz hat ihren Zustand geändert, und diese Seite hat die Anfrage seither nicht geöffnet. Es zählt nur der letzte Stand, nicht jeder einzelne Wechsel.
_Vermeiden_: neu, Benachrichtigung, Mitteilung

**Katalog**:
Die Sammlung von Herstellerangaben, aus der beim Anlegen eines Filaments Vorschläge kommen. Ein Vorschlag wird in das Filament kopiert; das Filament bleibt danach unabhängig vom Katalog.
_Vermeiden_: Filamentdatenbank, Stammdaten

**Nutzer**:
Eine Person aus dem Kreis, die die Anwendung verwendet.
_Vermeiden_: User, Mitglied, Teilnehmer

**Kreis**:
Alle Nutzer einer Instanz. Wer eine Einladung einlöst, gehört sofort dazu; wer sein Konto verliert, scheidet aus.
_Vermeiden_: Gruppe, Community, Freundesliste

**Freund**:
Aus Sicht eines Nutzers jeder andere Nutzer derselben Instanz. Es gibt keine Beziehung zwischen zwei Nutzern, die angelegt, bestätigt oder beendet wird.
_Vermeiden_: Freundschaft, Kontakt, Freundschaftsanfrage

**Konto**:
Der Zugang eines Nutzers auf der Instanz; jeder Nutzer hat genau ein Konto.
_Vermeiden_: Account, Profil, Login

**Nutzername**:
Der auf der Instanz eindeutige Name, unter dem andere einen Nutzer sehen.
_Vermeiden_: Anzeigename, Nickname, Benutzername

**Betreiber**:
Der Nutzer, der die Instanz betreibt und andere in den Kreis einlädt.
_Vermeiden_: Admin, Administrator, Host

**Einladung**:
Die einmalig verwendbare, befristete Berechtigung, ein Konto auf der Instanz anzulegen; nur der Betreiber stellt sie aus.
_Vermeiden_: Registrierung, Anmeldelink

**Instanz**:
Eine von einer Person aus dem Kreis betriebene Installation der Anwendung, auf der alle Freunde ihr Konto haben.
_Vermeiden_: Server, Mandant

**Datenhinweis**:
Die feste, für jede Instanz gleiche Seite, die Nutzern sagt, was die Instanz über sie speichert und wer es sehen kann. Sie ist ein Hinweis unter Freunden, kein förmliches Dokument.
_Vermeiden_: Datenschutzerklärung, Privacy Policy, Impressum
