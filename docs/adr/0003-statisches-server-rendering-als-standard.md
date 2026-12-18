# Statisches Server-Rendering als Standard

Die Anwendung ist eine Blazor Web App, deren Seiten statisch auf dem Server gerendert werden; Formulare und Navigation laufen als gewöhnliche HTTP-Anfragen. Interactive Server wird nur für einzelne Komponenten eingeschaltet, die ohne ihn nicht auskommen, etwa die Katalogvorschläge beim Erfassen. Der Grund ist das Handy: iOS friert eine zum Home-Bildschirm hinzugefügte Web-App im Hintergrund ein und kappt dabei die SignalR-Verbindung, an der eine durchgehend interaktive Oberfläche hängt. Seiten ohne Dauerverbindung überstehen das ohne Reconnect-Hinweis und ohne verlorenen Zustand.

## Erwogene Alternativen

- **Interactive Server für die ganze Anwendung**: verworfen, weil jede Rückkehr aus dem Hintergrund die Verbindung neu aufbauen muss.
- **Interactive WebAssembly**: verworfen, weil es ein zweites Projekt, eine API für alle Daten und einen großen ersten Download verlangt, ohne dass die Anwendung offline schreiben soll.

## Folgen

- Komponentenbibliotheken, die überall Interaktivität voraussetzen (MudBlazor, Fluent UI Blazor), scheiden aus; die Gestaltung nutzt Bootstrap als reines CSS.
- Auf Seiten mit interaktiver Komponente kann die Verbindung weiterhin abreißen; solche Komponenten bleiben klein und halten keinen Zustand, dessen Verlust schmerzt.
- Ganze Abläufe lassen sich als HTTP-Anfragen ohne Browser testen.
