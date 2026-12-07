# TherapieTerminPlaner

Der TherapieTerminPlaner ist eine Windows-Anwendung für Menschen, die einen Therapieplatz oder ein Erstgespräch suchen. Er bündelt Praxisrecherche, Kontaktversuche, Rückmeldungen, Fristen, Unterlagen und Termine. Das Ziel ist, jederzeit zu sehen, bei welcher Praxis der nächste Schritt ansteht und worauf man noch wartet.

Der Ausgangspunkt ist die Suche nach ADHS-Diagnostik oder Behandlung für Erwachsene. Die Anwendung verwaltet den organisatorischen Ablauf. Sie verbindet die Praxisdaten mit dem Mailverlauf und den Aufgaben, damit eine Antwort auch Wochen später im richtigen Zusammenhang gelesen werden kann.

## Erste Schritte

Für das vorkompilierte Windows-x64-Paket entpackst du das ZIP vollständig in einen Ordner und startest `TherapieTerminPlaner.exe`. Das Paket enthält die .NET-Laufzeit und die fiktive CSV für den GreenMail-Testbetrieb. Für Karte und Browser-Assistent wird die Microsoft Edge WebView2 Runtime benötigt.

### Aus dem Quellcode starten

Voraussetzungen sind Windows und die .NET 8 Desktop Runtime. Zum Bauen brauchst du ein .NET SDK mit Unterstützung für `net8.0-windows`. Für Karte und Browser-Assistent benötigt die Anwendung die Microsoft Edge WebView2 Runtime. Das Projekt verwendet WinForms, SQLite und MailKit.

Führe die folgenden Befehle im Projektordner in PowerShell aus.

```powershell
dotnet restore .\TherapieTerminPlaner.sln
dotnet build .\TherapieTerminPlaner.csproj --no-restore
dotnet run --project .\TherapieTerminPlaner.csproj --no-build
```

Alternativ lässt sich [TherapieTerminPlaner.sln](TherapieTerminPlaner.sln) in Visual Studio öffnen und starten. Beim ersten Start legt das Programm die Ordner im Windows-Benutzerprofil an.

1. **Praxen aufnehmen.** Über **Rohdaten** lassen sich Praxen erfassen oder per CSV importieren. Aus der **Online-Suche** können ausgewählte Treffer übernommen werden.
2. **Mail einrichten.** Unter **Einstellungen → Mail** werden Absender, Anmeldung, IMAP, SMTP und die optionale Empfängeradresse für Kalenderexporte eingerichtet. Unter **Ablauf** stehen der Mailabruf beim Start, das Abrufintervall und der Standardordner für Anhänge. Ein Intervall von `0` schaltet den regelmäßigen Abruf aus.
3. **Aufgaben bearbeiten.** Das Dashboard zeigt die nächste Aufgabe, Aufgabenkacheln und den Kalender. Je nach vorhandenen Kontaktdaten schlägt die App für neu aufgenommene Praxen zuerst Mail, Telefon oder Recherche vor. In Aufgabenfenstern mit linkem Kontaktbereich öffnet **Dateien der Praxis** die Liste der gespeicherten empfangenen Anhänge.

Beim ersten Start führt eine Kurzhilfe durch die Mail-Einrichtung und die Online-Suche. Über **Hilfe** in der oberen Leiste und über **F1** erreichst du die ausführliche Anleitung mit Beispielen und Screenshots. In Aufgabenfenstern öffnet F1 das passende Kapitel.

## Wie die Abläufe zusammenhängen

### Posteingang und Aufgaben

Die App ruft das Postfach per IMAP ab. Sie ordnet relevante neue Nachrichten einer Praxis zu und wertet sie anhand lokaler Regeln aus. So können aus einer Mail beispielsweise Aufgaben für eine Terminbestätigung, eine Rückfrage, einen Rückruf, angeforderte Unterlagen oder eine spätere Nachfrage entstehen. Uneindeutige oder widersprüchliche Antworten können als **Antwort prüfen** im Dashboard landen. Die Mailanalyse verwendet Regeln für Wörter, Formulierungen und Datumsangaben.

Der **Posteingang** zeigt die Nachrichten im Serverpostfach. Der **Kontaktverlauf** zeigt die lokal der Praxis zugeordneten Vorgänge. Diese beiden Ansichten haben daher einen unterschiedlichen Umfang.

### Termine und Antworten

Bei einem Terminangebot übernimmt die App den erkannten Bestätigungsweg. Der Standard ist Mail. Im Mailfenster lassen sich eine Zusage, eine Verschiebung mit Ausweichterminen, eine Rückfrage oder eine Absage vorbereiten. Eine Zusage erfordert die Prüfung des Datums und gegebenenfalls eine Entscheidung zu angeforderten Unterlagen. Der Versand startet über **Senden**. Für Telefonate gibt es einen Gesprächsleitfaden und eine automatisch gespeicherte Gesprächsnotiz.

Aus einer erledigten Terminbestätigung entsteht **Termin wahrnehmen**. Dort stehen die anstehenden Termine, Kontaktdaten und eine Checkliste zur Vorbereitung. Kalendereinträge lassen sich als `.ics` an die unter **Einstellungen → Mail → Kalenderexport an** hinterlegte Adresse senden. Eine Rückfrage kann eine eigene Aufgabe zum Warten auf eine Mailantwort oder einen Rückruf erzeugen.

### Unterlagen, Postversand und Postausgang

- **Per Mail senden** bereitet die Antwort mit Anhangsliste, Grußformel und ursprünglicher Nachricht vor. **Senden** verschickt die Mail. Bei Bedarf teilt die App die Anhänge in nummerierte, zusammengehörige Nachrichten auf. Die Standardgrenze beträgt 10 MB je fertig kodierter Nachricht und ist unter **Einstellungen → Mail → Mailgröße (MB)** einstellbar. Zu große einzelne Dateien werden gemeldet.
- Unter **Per Post senden** legt **Postalisch versendet** die Aufgabe **Postversand prüfen** zum gewählten Datum an, standardmäßig in zwei Kalendertagen. Ist **Kalenderexport mit Checkliste** aktiviert, sendet die App bei der Bestätigung zusätzlich eine Mail mit dem Kalendereintrag und der HTML-Checkliste. Den Brief verschickt der Nutzer selbst.
- Auf explizit in den **Postausgang** gestellte Nachrichten prüft die App beim Start und regelmäßig während des Betriebs. Der konfigurierte Abstand zwischen Mails gilt auch für aufgeteilte Unterlagenmails. **Postausgang → Gesendet** zeigt die lokal protokollierten Nachrichten im Klartext. Bei unklarer SMTP-Annahme kann eine manuelle Prüfung erforderlich sein. Bereits als erfolgreich versendet gespeicherte Teile eines Unterlagenversands werden beim Fortsetzen übersprungen.

### Online-Suche

Die Suche kann über den 116117-Browser-Assistenten und OpenStreetMap / Overpass Treffer liefern. Für die Ortssuche und Distanzberechnung gibt es Geocoding, dessen Ergebnisse lokal zwischengespeichert werden. Die Karte und der Browser-Assistent nutzen WebView2. Suchanfragen und Kartenabrufe setzen die Erreichbarkeit der jeweiligen externen Dienste voraus.

Unter **Einstellungen → Debug → Online-Suche** lässt sich getrennt festlegen, ob **Suchbegriffe** und **Fachrichtung** bearbeitbar sind und ob **OpenStreetMap / Overpass**, **Internetsuche**, **KV-Register** und **Kliniken / Ambulanzen / MVZ** im Suchfenster zur Auswahl stehen. Die Anbieter für Internetsuche, KV-Register und Klinikquellen sind im aktuellen Stand als Platzhalter vorbereitet. Bei der Übernahme von Treffern führt die App passende vorhandene Praxiseinträge mit den neuen Quelldaten zusammen.

Bei einer frischen Einrichtung sind die Debug-Optionen für Mail und Online-Suche ausgeschaltet. Die Online-Suche startet mit den vorgegebenen Suchbegriffen, der vorgegebenen Fachrichtung und der Quelle **116117**. Weitere Quellen und Änderungen an den Suchfeldern lassen sich einzeln freigeben.

### Programmupdates

**Nach Updates suchen** steht in der oberen Leiste zwischen **Feedback & Kontakt** und **Version & Historie** und prüft den gespeicherten GitHub-Kanal. **Version & Historie** zeigt die installierte Version und die veröffentlichten Versionshinweise dieses Kanals. Unter **Einstellungen → Debug → Programmupdates** kannst du den Kanal wechseln und ebenfalls nach Updates suchen. **Privaten Update-Kanal verwenden** ist standardmäßig eingeschaltet. Ein neuer Release wird erst nach Bestätigung heruntergeladen und installiert.

Die Installation setzt die portable Einzeldatei aus dem Profil **UpdateRelease** und einen beschreibbaren Programmordner voraus. Bei einem älteren ZIP-Build muss die portable EXE einmal manuell eingerichtet werden. Der Updater prüft den SHA-256-Wert von GitHub sowie Dateiversion und Architektur, schließt den Planer regulär und tauscht die Programmdatei aus. Die bisherige EXE liegt danach im selben Ordner mit der Endung `.previous`. Termine, Einstellungen und Anhänge liegen separat im Benutzerprofil.

Die Programmversion steht in [TherapieTerminPlaner.csproj](TherapieTerminPlaner.csproj). Erhöhe dort vor jedem Release `<Version>` und ergänze die Änderungen in [CHANGELOG.md](CHANGELOG.md). Das .NET SDK übernimmt die Nummer für die Assembly und die Windows-Dateieigenschaften.

Führe für einen Windows-x64-Release im Projektordner die folgenden Befehle mit dem vorgesehenen Update-Repository aus.

```powershell
$version = dotnet msbuild .\TherapieTerminPlaner.csproj -nologo -getProperty:Version
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+$') { throw 'Die Projektversion ist ungültig.' }
$releaseDir = ".\dist\release-$version"
dotnet publish .\TherapieTerminPlaner.csproj -c Release -p:PublishProfile=UpdateRelease -p:UpdatePrivateRepository=EIGENTUEMER/PRIVATES-REPO -o $releaseDir
if ($LASTEXITCODE -ne 0) { throw 'Der Release-Build ist fehlgeschlagen.' }
Copy-Item "$releaseDir\TherapieTerminPlaner.exe" "$releaseDir\TherapieTerminPlaner-win-x64.exe"
```

Veröffentliche auf GitHub einen regulären Release mit dem Tag `v$version` auf dem Commit, aus dem die EXE gebaut wurde. Hänge `TherapieTerminPlaner-win-x64.exe` an und übernimm den passenden Eintrag aus der Änderungshistorie als Release-Beschreibung. Die App zeigt diese Beschreibung beim Update an. Verwende für eine x86-Ausgabe `-r win-x86` und nenne das Asset `TherapieTerminPlaner-win-x86.exe`.

- Für den privaten Kanal die Windows-Benutzervariable `TTP_UPDATE_GITHUB_TOKEN` setzen. Ein fein abgestufter Token braucht für das gewählte Repo **Contents: Read**. Den Token lokal behandeln wie ein Passwort.
- Für den öffentlichen Kanal beim Veröffentlichen `-p:UpdatePublicRepository=EIGENTUEMER/DOWNLOAD-REPO` hinzufügen. Öffentliche Releases werden ohne Token abgerufen.
- Die Repository-Namen lassen sich über die Windows-Benutzervariablen `TTP_UPDATE_PRIVATE_REPO` und `TTP_UPDATE_PUBLIC_REPO` im Format `EIGENTUEMER/REPOSITORY` vorgeben. Beim Start aus einer Entwicklungsumgebung oder einer Shell haben die dort gesetzten Prozessvariablen Vorrang.

## Wo speichert die App welche Daten?

Der Stammordner ist `%APPDATA%\TherapieTerminPlaner`. Du kannst diesen Pfad direkt in die Adresszeile des Windows-Explorers eingeben. Die folgenden Pfade sind relativ zu diesem Ordner.

| Speicherort | Inhalt |
| --- | --- |
| `settings.json` | Mailkonto und Server, Versandabstand, Kalenderempfänger, Workflow, Such- und Debug-Einstellungen sowie bearbeitete Mailvorlagen. Das Mailpasswort ist über Windows DPAPI an das Benutzerkonto gebunden. Andere Einstellungen können Klartext enthalten. |
| `Data\therapie-termin-planer.db` | SQLite-Datenbank mit den Praxen (`Practices`), importierten Quelldaten (`PracticeSources`) und Aufgaben (`Tasks`). In den Aufgaben stehen auch Gesprächsnotizen, Termin-Checklisten und der Status begonnener Unterlagenversände. |
| `Practices\<Praxis-ID>\mailhistory.json` | Lokaler Mailverlauf für eine Praxis. Er enthält unter anderem Absender, Empfänger, Betreff, Klartext, Zeitpunkte, Nachrichtenreferenzen, Analyseergebnisse, Anhangspfade und den Versandstatus. |
| `Practices\<Praxis-ID>\Documents\` | Nach eindeutiger Praxiszuordnung gespeicherte empfangene Anhänge bekannter Dateitypen wie PDF, Office-Dateien und gängigen Bildformaten. Der Inhaltsvergleich vermeidet neue identische Kopien pro Praxis. Bei geändertem Inhalt kann eine weitere Version mit nummeriertem Namen entstehen. |
| `mailhistory.json` | Gemeinsamer Verlauf für ältere Einträge und Nachrichten ohne Praxisbezug, etwa selbst adressierte Kalenderexporte. |
| `Rules\MailAnalysisRules.json` | Lokale Regeln der Mailanalyse. Bei der Einrichtung dient die [Regeldatei im Projekt](Rules/MailAnalysisRules.json) als Vorlage. |
| `Templates\` | Dateibasierte Mailvorlagen aus der Mailvorbereitung. Beim Einrichten kann die App Textdateien aus [Mails](Mails/) übernehmen. |
| `geocoding-cache.json` | Lokaler Zwischenspeicher für aufgelöste Orte und Koordinaten. |
| `Logs\` | Beim Start angelegter Ordner für lokale Protokolle. Das Mail-Debugfenster hält seine laufenden Meldungen im Arbeitsspeicher. |

Der konfigurierte **Standardordner für Anhänge** ist ein Startordner für die Dateiauswahl. Ausgehende Anhänge werden in der Regel über ihre vorhandenen Dateipfade referenziert. Für eine Datensicherung sind die Datenbank, die Mailverläufe und die Dateien im Windows-Profil gemeinsam relevant. Beim Wechsel des Windows-Benutzerkontos kann es nötig sein, das Mailpasswort erneut einzugeben.

**Einstellungen → Debug → Lokale Arbeitsdaten zurücksetzen** löscht nach Bestätigung Aufgaben, Praxis- und Rohdaten, lokale Mailverläufe, den Postausgang, Praxisordner und gespeicherte Anhänge. Einstellungen, Vorlagen und Regeln bleiben erhalten. Die Nachrichten auf dem Mailserver bleiben dort verfügbar. Ein in SQLite gespeicherter Stichtag hält ältere Servernachrichten vom erneuten Import in den lokalen Verlauf ab.

## Testbetrieb mit GreenMail und Praxis-Simulator

Für einen vollständigen Test vom Erstkontakt bis zur Antwort, Aufgabenanlage und Terminbestätigung gibt es [fiktive Praxis-Rohdaten](phantasie_rohdaten_greenmail.csv) und [Test-Mailadressen](Test-Mailadressen.md). So lassen sich auch seltene Fälle wie mehrere Folgeaufgaben oder Mailanhänge reproduzieren.

GreenMail stellt im vorhandenen Testaufbau den IMAP-Zugang auf Port `3143` und SMTP auf Port `3025` bereit. Verwende in der Windows-App dafür den Mailanbieter **Benutzerdefiniert**, die Adresse des Testservers und eines der fiktiven Konten. Der [Praxis-Simulator](Tools/PraxisSimulator/praxis_simulator.py) läuft separat unter Linux und wurde mit Python 3.13 auf einem Raspberry Pi getestet. Standardmäßig verbindet er sich mit `127.0.0.1`. Für einen anderen GreenMail-Host setzt du die Umgebungsvariable `TTP_GREENMAIL_HOST`. Für einen Start aus dem Projektordner gib den Pfad zur Test-CSV mit.

```bash
python3 Tools/PraxisSimulator/praxis_simulator.py --csv phantasie_rohdaten_greenmail.csv menue
```

Das Menü kann den Simulator ein- und ausschalten, Testprotokolle und Postfächer anzeigen und neue Runden anlegen. Eine neue Runde lost die Rollen und die Zahl der PDF-Anhänge sowie der in HTML-Signaturen eingebetteten JPGs pro Praxisadresse aus. Mit `neue-runde --seed <Zahl>` lässt sich dieselbe Verteilung wiederholen. Die [Testanhänge](Tools/PraxisSimulator/testanhaenge/) und der [Generator](Tools/PraxisSimulator/testanhaenge_erstellen.py) liegen beim Simulator. Zur Neuerzeugung benötigt der Generator Pillow, ReportLab und die Schrift DejaVu Sans.

Der Simulator speichert seinen Zustand in `status/simulation.sqlite3` relativ zum Skriptordner. Die Datenbank enthält Runden, Profile, erkannte Eingänge, geplante und verschickte Antworten sowie die erwarteten Ergebnisse für das Testprotokoll. Beim Start über das Zahlenmenü schreibt der Hintergrundprozess seine Meldungen nach `status/simulation.log`. Zugangsdaten liegen separat als geschützte Dateien unter `~/.config/ttp-praxis-simulator/` und `~/.config/ttp-greenmail/`. Der Unterbefehl `zugangsdaten` übernimmt die Praxiszugänge aus der GreenMail-Benutzerliste über die Standardeingabe.

Die Menüfunktion **Alle Posteingänge leeren** löscht Nachrichten auf dem GreenMail-Testserver. Der Datenreset in der Windows-App löscht lokale Arbeitsdaten. Im vorhandenen Raspberry-Setup gibt es außerdem die Desktop-Verknüpfung **GreenMail neu starten**. Sie startet den Testdienst neu und prüft anschließend, ob IMAP wieder antwortet.

## Orientierung im Code

| Thema | Einstieg |
| --- | --- |
| App-Start und Ablage | [Program.cs](Program.cs), [AppPaths.cs](Services/AppPaths.cs), [AppDataInitializer.cs](Services/AppDataInitializer.cs), [LocalDataReset.cs](Services/LocalDataReset.cs) |
| WinForms, Dashboard und Aufgabentypen | [Forms/](Forms/), besonders [DashboardOverviewControl.cs](Forms/DashboardOverviewControl.cs) und [TaskWorkFormBase.cs](Forms/TaskWorkFormBase.cs). Die Laufzeitlayouts stehen in den Formularen und ihren `.RuntimeUI.cs`-Teilklassen. |
| Praxisdaten und erste Aufgaben | [PracticeDataStore.cs](Services/PracticeDataStore.cs), [PracticeTaskStore.cs](Services/PracticeTaskStore.cs), [PracticeTaskGenerationService.cs](Services/PracticeTaskGenerationService.cs) |
| Mailabruf, Erkennung und Aufgabenanlage | [MainForm.cs](Forms/MainForm.cs), [MainForm.MailAutomation.cs](Forms/MainForm.MailAutomation.cs), [RuleBasedMailAnalyzer.cs](Services/RuleBasedMailAnalyzer.cs), [MailActionRecognition.cs](Services/MailActionRecognition.cs), [PracticeMailTaskService.cs](Services/PracticeMailTaskService.cs) |
| Versand, Anhänge und Historie | [MailService.cs](Services/MailService.cs), [MailHistoryStore.cs](Services/MailHistoryStore.cs), [PracticeAttachmentStore.cs](Services/PracticeAttachmentStore.cs), [DocumentDispatchMail.cs](Services/DocumentDispatchMail.cs), [DocumentDispatchSender.cs](Services/DocumentDispatchSender.cs) |
| Einstellungen und Online-Suche | [AppSettings.cs](Models/AppSettings.cs), [AppSettingsStore.cs](Services/AppSettingsStore.cs), [SettingsForm.cs](Forms/SettingsForm.cs), [OnlineSearchForm.cs](Forms/OnlineSearchForm.cs), [OnlineSearchService.cs](Services/OnlineSearchService.cs) |

Für Änderungen durch Entwickler oder KI-Assistenten sind diese Zusammenhänge wichtig.

- **Praxis-ID und Mailbezug behalten.** Die ID verbindet SQLite, Praxisordner, Mailverlauf und Aufgaben. Aufgaben aus der Mailanalyse können über ihre ID zur auslösenden Mail zurückverfolgt werden.
- **Anzeige und Verarbeitung gemeinsam prüfen.** Bei Einstellungen gehören Speichern, erneutes Laden, die Bedienbarkeit der Felder und die Wirkung beim Ausführen zusammen. Bei Aufgaben sowohl den Dashboard-Einstieg als auch das Öffnen einer einzelnen Aufgabe prüfen.
- **Mehrfachverarbeitung vermeiden.** Der Import erkennt bereits verarbeitete Mails. Die Aufgabenanlage vermeidet offene Dubletten. Der Unterlagenversand speichert den Zustand der einzelnen Teile, damit ein erneuter Versuch möglichst nur offene Teile versendet.
- **Lokale Regeln bei Tests berücksichtigen.** Ein vorhandenes Regelwerk im Benutzerprofil hat Vorrang. Beim Test einer Änderung an der Projektdatei muss die Testumgebung diese Fassung laden.
- **Mit getrennten Testdaten arbeiten.** Für Versand, Datenreset und Mailanalyse die fiktiven Konten und Testdateien verwenden. In ein Repository gehören der Quellcode, die Regeln und geprüfte Beispieldaten. Arbeitsdaten aus `%APPDATA%`, reale Mailverläufe, Zugangsdaten, lokale IDE-Einstellungen und Build-Ausgaben bleiben in der jeweiligen Umgebung.
