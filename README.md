# Filament Workshop

Eine installierbare Web-App für einen privaten Freundeskreis, der 3D-druckt: Jeder pflegt seinen Bestand an Filamenten, sieht die für ihn freigegebenen Bestände seiner Freunde und stellt Anfragen nach Filament. Eine Person aus dem Kreis betreibt die Instanz in einem Container.

- **Betrieb:** Aufsetzen, Sichern, Wiederherstellen, Aktualisieren und die Betreiberbefehle stehen in der [Betriebsanleitung](docs/betrieb.md).
- **Begriffe:** [GLOSSARY.md](GLOSSARY.md), Entscheidungen in [docs/adr](docs/adr).

## Entwickeln

Entwickelt wird ohne Docker, mit dem .NET SDK aus `global.json`:

```sh
dotnet run --project src/FilamentWorkshop.Web --launch-profile http
dotnet test
```

Die Instanz braucht die Einstellung `PublicUrl`; das Profil `http` setzt sie. Die Daten liegen dann in `src/FilamentWorkshop.Web/data`.
