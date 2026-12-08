# TherapiePlanner – plattformunabhängige Version

Dies ist eine Neuumsetzung des Windows-Programms **TherapieTerminPlaner** (WinForms) mit
**Avalonia UI** auf **.NET 8**. Sie läuft unter **Windows, macOS (Intel und Apple Silicon) und Linux**.
Das Original-Projekt wurde dabei nicht verändert.

## Aufbau

```
TherapiePlanner.sln
src/
  TherapiePlanner.Core/      Plattformneutrale Logik: Modelle, SQLite-Datenbank, Mail (MailKit),
                                  Regeln, Workflows, Online-Suche, Geocoding, Kalenderexport
  TherapiePlanner.Desktop/   Avalonia-Oberfläche: Hauptfenster, Einstellungen, Hilfe (F1),
                                  alle Aufgabenfenster, Online-Suche mit Karte und 116117-Assistent
publish.sh / publish.ps1          Erstellen der fertigen Programmpakete
```

## Voraussetzungen

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) zum Bauen
- Für den 116117-Assistenten: Microsoft Edge, Google Chrome **oder** ein von Playwright
  installiertes Chromium (wird beim ersten Start der 116117-Suche automatisch nachinstalliert,
  falls weder Edge noch Chrome gefunden wird)
- Linux: für die sichere Passwortablage optional `secret-tool` (Paket `libsecret-tools`)

## Starten (Entwicklung)

```bash
dotnet run --project src/TherapiePlanner.Desktop
```

## Fertige Programmpakete erstellen

```bash
./publish.sh                 # alle Plattformen
./publish.sh osx-arm64       # nur eine Plattform
```
Unter Windows: Doppelklick auf `publish.cmd` (oder `powershell -ExecutionPolicy Bypass -File .\publish.ps1`). Die Pakete liegen danach in `publish/<plattform>/`
(eigenständig, auf dem Zielrechner muss kein .NET installiert sein). Bitte immer den ganzen Ordner
weitergeben, nicht nur die `TherapiePlanner.exe` – im Unterordner `.playwright` liegt der Browser-Treiber
für die 116117-Suche.

### Installationspakete (.exe-Installer, .dmg, .deb, AppImage)

| System  | Pakete | Skript |
|---------|--------|--------|
| Windows | `…-Setup.exe` (Installer) und `…-portable.zip` | Doppelklick auf `package-windows.cmd` (benötigt [Inno Setup 6](https://jrsoftware.org/isdl.php) für den Installer) |
| macOS   | `…-macOS-AppleSilicon.dmg` und `…-macOS-Intel.dmg` | `./packaging/macos/build-macos.sh` (nur auf einem Mac möglich) |
| Linux   | `.deb`, `.AppImage`, `.tar.gz` | `./packaging/linux/build-linux.sh` |

Die fertigen Dateien liegen danach im Ordner `dist/`.

Jedes Paket lässt sich nur auf seinem eigenen Betriebssystem bauen: `hdiutil` für die .dmg gibt es nur auf macOS,
`dpkg-deb` und `appimagetool` nur unter Linux. Unter Windows entsteht deshalb nur das Windows-Setup.
Linux-Pakete lassen sich unter Windows per WSL bauen (`wsl bash packaging/linux/build-linux.sh`).
Alle Pakete auf einmal erzeugt die GitHub Action (siehe unten).

### Automatisches Release über GitHub Actions

`.github/workflows/release.yml` baut nach jedem Push auf den Branch `dev` alle Pakete auf echten
Windows-, macOS- und Linux-Rechnern von GitHub und veröffentlicht sie als neues Release. Die Version in der Desktop-Projektdatei
gilt für die Anwendung, die Paketnamen und den Tag. Erhöhe sie vor dem Release-Push. Der Workflow meldet bereits verwendete Tags vor dem Paketbau.
Reine Änderungen an `.md`-Dateien lösen keinen Build aus. Starte den Workflow bei Bedarf über Actions → „Build und Release“ → „Run workflow“.

Voraussetzung im Repository: Settings → Actions → General → Workflow permissions → „Read and write permissions“.

Hinweis macOS: Das Paket ist nicht signiert. Beim ersten Start ggf. per Rechtsklick → „Öffnen“
bestätigen oder `xattr -dr com.apple.quarantine <Ordner>` ausführen.

### Programmupdates

„Nach Updates suchen“ zeigt die neueste veröffentlichte v2-Version und das Paket für die aktuelle Installation. Erst mit
„Update installieren“ lädt der Planer das Paket herunter, prüft dessen SHA-256-Prüfsumme und öffnet das Setup, das Paket
oder den Downloadordner. Das Windows-Setup aktualisiert eine installierte Ausgabe. Portable Archive, DMGs und AppImages
werden mit den üblichen Schritten für das jeweilige Betriebssystem übernommen.

GitHub Actions hinterlegt das Release-Repository im Build. Für lokale Builds kann `TTP_UPDATE_REPOSITORY` als
`Eigentümer/Repository` gesetzt werden. Bei einem privaten Repository braucht die laufende App zusätzlich
`TTP_UPDATE_GITHUB_TOKEN` mit Leserechten auf die Repository-Inhalte.

## Daten und Kompatibilität

Die Daten liegen im Benutzerordner unter `TherapiePlanner`:

| System  | Ordner |
|---------|--------|
| Windows | `%APPDATA%\TherapiePlanner`  |
| macOS   | `~/Library/Application Support/TherapiePlanner` |
| Linux   | `~/.config/TherapiePlanner` (bzw. `$XDG_CONFIG_HOME`) |

Datenbank (`Data/therapie-planner.db`), `settings.json`, Mailverläufe, Regeln, Vorlagen und
Praxisordner haben dasselbe Format wie im Original. Beim ersten Start übernimmt die App einen vorhandenen
Ordner `TherapieTerminPlaner` (Original und Versionen bis 2.0.3) automatisch: Er wird in `TherapiePlanner`
umbenannt, die Datenbank in `therapie-planner.db`. Gespeicherte Passwörter bleiben lesbar. Für macOS/Linux kann der Ordner einfach kopiert werden;
nur das Mail-Passwort muss dort einmal neu eingegeben werden.

**Passwort:** Unter Windows wird es wie bisher per DPAPI geschützt. Unter macOS/Linux wird es mit
AES-GCM verschlüsselt; der Schlüssel liegt im Schlüsselbund des Systems (macOS Keychain bzw.
Secret Service) oder, falls keiner verfügbar ist, in einer nur für den Benutzer lesbaren Datei.

## Neu gegenüber dem Original

- **Eigenes Design:** Kopfleiste statt Windows-Titelleiste, heller und dunkler Modus
  (Symbol oben rechts oder Einstellungen → Darstellung), Logo, App-Icon und Ladebildschirm.
- **Versand über das lokale Mailprogramm:** Einstellungen → Mail → „Versand über“. Jede Mail wird nach
  Bestätigung in Outlook, Thunderbird oder Apple Mail geöffnet (ohne Anhang per `mailto:`, mit Anhang als `.eml`-Entwurf).
- **Pflichtfelder** sind mit rotem * markiert. Die Einstellungen lassen sich auch ohne Mailadresse speichern.
- **Kalender:** Klick auf einen Tag zeigt die Aufgaben dieses Tages, die sich direkt öffnen lassen.
- **Online-Suche:** OpenStreetMap / Overpass ist standardmäßig aktiv. Neu ist der **KV-Register-Assistent**:
  Er öffnet die Arztsuche der zuständigen Kassenärztlichen Vereinigung und liest die angezeigten Treffer aus.
- **116117:** Fehler werden angezeigt und in `Logs/116117-<Datum>.log` protokolliert.
- **KV-Assistent mit Ausweichseiten:** Ist die Arztsuche einer KV nicht erreichbar, öffnet er die Startseite der KV und danach die gemeinsame Arztsuche 116117.
- **Suchquellen-Test:** Einstellungen → Debug → „Suchquellen prüfen“ prüft Nominatim, Overpass, 116117 und alle KV-Seiten und schreibt `Logs/quellen-test-<Datum>.log`.
- **Schließen:** Beim Klick auf X fragt das Programm, ob es im Hintergrund weiterläuft (Symbol im Infobereich der Taskleiste) oder komplett beendet wird.
  Beim Beenden endet der Prozess jetzt vollständig.

## Unterschiede zum Original

- **Karte:** statt Leaflet im WebView2 wird Mapsui mit OpenStreetMap-Kacheln verwendet
  (Marker, Auswahl, Radius-Kreis, Klick auf Marker wählt den Treffer).
- **116117-Assistent:** statt WebView2 steuert Playwright einen Chromium-Browser (Edge/Chrome/Chromium).
  Die Auslese-Skripte wurden unverändert übernommen. Im Debugmodus ist das Browserfenster sichtbar.
- **Nicht übernommen:** `PracticeDetailsForm`, `MailPreparationForm` und `MailHistoryViewForm` – sie
  werden im Original nirgends geöffnet (toter Code).
- Im Original fehlte `PracticeEditForm.Designer.cs`; das Bearbeitungsfenster für Praxen wurde
  anhand des restlichen Codes nachgebaut.
