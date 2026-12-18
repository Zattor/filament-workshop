# Nur Deutsch, Texte direkt in den Seiten

Die Oberfläche der ersten Version erscheint nur auf Deutsch, und ihre Texte stehen direkt in den Seiten und Komponenten, ohne `IStringLocalizer` und ohne Ressourcendateien. Der Kreis ist privat und über Einladungen geschlossen, eine zweite Sprache hätte keinen Leser; die Vorbereitung darauf kostet aber bei jedem einzelnen Text einen Schlüssel, einen Eintrag und eine Seite, die den Satz nicht mehr zeigt. Damit eine spätere Übersetzung Fleißarbeit bleibt und kein Umbau wird, stehen Sätze für den Nutzer ausschließlich im Projekt Web und werden als Ganzes geschrieben, nicht aus Bruchstücken zusammengesetzt.

## Erwogene Alternativen

- **Schlüssel und Ressourcendatei von Beginn an**: verworfen, weil jeder Text einen Namen braucht, die Seite den Satz nicht mehr zeigt und ein fehlender Eintrag als Schlüssel in der Oberfläche erscheint, ohne dass jemand eine zweite Sprache liest.
- **`IStringLocalizer` mit dem deutschen Satz als Schlüssel**: verworfen, weil jeder Text eingepackt bleibt und eine spätere Änderung am deutschen Satz dessen Übersetzung abhängt.

## Folgen

- Core und Infrastructure melden Ergebnisse als Typen; den Satz dazu schreibt die Seite. Auch die Meldungen, die das Framework englisch liefert (Formularprüfung, ASP.NET Core Identity), werden in Web durch deutsche Sätze ersetzt.
- Zahlen und Datumsangaben sind fest deutsch formatiert, unabhängig von der Sprache des Browsers.
- Englisch bleibt, was zum Code zählt: Bezeichner, Pfade der Seiten, Protokoll und Befehle im Container.
- Eine zweite Sprache verlangt später, jeden Text in jeder Seite anzufassen, und dazu eine Spracheinstellung je Konto.
