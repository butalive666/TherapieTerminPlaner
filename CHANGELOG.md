# Versionshistorie

## 2.0.4 (8. Dezember 2026)

**KV-Register**
- Das Auslesen der Trefferliste funktioniert jetzt auch, wenn die Liste gerade ausgeblendet ist (z. B. Kartenansicht im schmalen Fenster) oder in einem eingebetteten Bereich (Shadow DOM) steht. Dafür gibt es zwei Rückfallstufen: typische Listeneinträge und der reine Textinhalt.
- Jeder Lesevorgang schreibt eine Kurzdiagnose nach `Logs/kv-lesen.log` (gefundene PLZ, Fundstellen, Karten, verwendete Stufe je Seite und Rahmen).
- Die Statusmeldung unterscheidet jetzt „keine Treffer erkannt“ von „alle Treffer schon übernommen“.

**Umbenennung in TherapiePlanner**
- Projekt, Ordner, Projektdateien, Namespaces, Programmdatei (`TherapiePlanner.exe`), Datenordner und alle Paketnamen heißen jetzt **TherapiePlanner** (Linux-Paket `therapieplanner`).
- Der bisherige Datenordner `TherapieTerminPlaner` wird beim ersten Start automatisch übernommen, die Datenbank heißt jetzt `therapie-planner.db`. Gespeicherte Passwörter bleiben lesbar (Schlüsselbund-Eintrag wird übernommen).
- Der Windows-Installer entfernt die alte `TherapieTerminPlaner.exe`, das Linux-Paket ersetzt das alte Paket `therapieterminplaner`.
- Releases enthalten zusätzlich Kopien unter den alten Dateinamen, damit Versionen bis 2.0.3 das Update finden.

**Build**
- Die GitHub Action baut jetzt bei jedem Push auf den Branch `dev`.
- `.gitignore` ignoriert den Ordner `.github/` sowie lokale Runner-Ordner (`actions-runner/`, `_work/`).

## 2.0.3 (8. Dezember 2026)

**Neuer Name und Bedienung**
- Das Programm heißt jetzt **Therapie Planner**: Fenstertitel, Ladebildschirm, Infobereich, Installer, macOS-App und Linux-Starter. Datenordner und Paketnamen bleiben gleich, damit Einstellungen, Daten und Updates erhalten bleiben.
- Die Menüleiste ist in drei Menüs gegliedert: **Therapie Planung** (Online-Suche, Rohdaten, Posteingang, Postausgang), **Einstellungen** (Einstellungen, Nach Updates suchen, Version & Historie) und **Hilfe** (Hilfe, Feedback & Kontakt, Disclaimer, Über).
- Neues Fenster **Hilfe → Über** mit Logo, Name, Version und Projektlink.
- Weitere Mailanbieter mit fertigen Serverdaten: **WEB.DE, T-Online, Gmail, Posteo und Strato** (zusätzlich zu GMX).
- Beim Mailpasswort steht jetzt, dass es verschlüsselt gespeichert wird.

**Online-Suche**
- **116117:** Die sichtbaren Treffer werden jetzt immer ausgewertet, auch wenn die Seite keine Datenantworten liefert (vorher: 50 Treffer angezeigt, 0 übernommen). Die App blättert selbst weiter und hört auf, sobald keine neuen Treffer mehr kommen.
- **116117:** Name, Straße und Ort werden über die Zeilenstruktur der Trefferkarte getrennt. Entfernungen in Metern („686 m entfernt“) landen nicht mehr im Namen, Straßenteile wie „Vilbeler“ oder „Mainzer“ nicht mehr im Namen.
- **116117:** Fortschrittsbalken im Suchfenster und Statuszeile in der Suchübersicht, dazu „Seite zur Analyse speichern“ im Debugmodus.
- **KV-Register:** Das Auslesen prüft alle offenen Tabs und eingebetteten Rahmen und erkennt Adressen auch in Elementen ohne eigene Fläche. Getestet mit der Hessen-Seite (10 Treffer).

**Leistung**
- Ein gemeinsamer HttpClient für Nominatim und Overpass statt einer neuen Verbindung je Suche. Die Nominatim-Wartezeit von einer Sekunde gilt jetzt für alle Suchfenster gemeinsam.
- Das 116117-Protokollfenster aktualisiert gebündelt statt zeilenweise und begrenzt seine Länge. Lange Suchen bremsen das Fenster nicht mehr aus.
- Größerer Regex-Cache für die Trefferauswertung.

**Sicherheit**
- Mailverbindungen ohne SSL/TLS sind gesperrt (Ausnahme: Server auf dem eigenen Rechner), entsprechend BSI TR-02102-2.
- Der Schlüsseldatei-Schutz unter macOS und Linux wird direkt beim Anlegen gesetzt (Rechte 600). Unter macOS wird der Schlüssel nicht mehr über die Kommandozeile an den Schlüsselbund übergeben.
- Der Datenordner ist unter macOS und Linux nur noch für den eigenen Benutzer lesbar (700).
- Mailentwürfe (.eml) im Temp-Ordner werden nach zwei Tagen gelöscht.
- SQLite (GHSA-2m69-gcr7-jv3q) und System.Security.Cryptography.Pkcs (GHSA-846f-f764-76mx) auf Versionen mit Sicherheitskorrekturen angehoben. Dependabot meldet künftige Paketupdates.

**Hilfe**
- Alle Screenshots im neuen Layout mit Beispieldaten neu erstellt, neue Abbildungen für Menüs und Über-Fenster.

## 2.0.2

- **Programmupdates:** Die App bietet das passende Paket für die aktuelle Installation an und startet den Download erst nach Bestätigung.
- **Aufgaben:** Telefonische Rückfragen, Rückruffristen, Folgeaufgaben und Postversand wurden aus 1.0.2 übernommen.
- **Praxisdetails und Hauptleiste:** Erweiterte Praxisansicht, Feedback, Versionshistorie und direkter Einstieg in die Aufgabenbearbeitung.
- **Terminbestätigung und Kalender:** Ein gemeinsamer Editor für Antwort und zitierte Originalnachricht, rote Anzeige für Termine der nächsten sieben Tage und bündige Kalenderbedienelemente.
- **Hilfe und Disclaimer:** Ausführliche Anleitungen zu Aufgaben und Menüpunkten, zusätzliche Beispiel-Screenshots und Hinweise zur Therapiesuche und zum Datenschutz.

## 2.0.0 (7. Dezember 2026)

- **Plattformunabhängig:** Neu aufgebaut mit Avalonia UI und .NET 8. Läuft unter Windows, macOS (Intel und Apple Silicon) und Linux.
- **Installationspakete:** Windows-Setup (Inno Setup), .dmg für macOS, .deb, AppImage und .tar.gz für Linux. Eine GitHub Action baut alle Pakete und erstellt das Release.
- **Neues Design:** eigene Kopfleiste statt Windows-Titelleiste, heller und dunkler Modus, Logo, App-Icon und Ladebildschirm.
- **Versand über das lokale Mailprogramm** mit Bestätigung vor jeder Mail, als Alternative zu IMAP/SMTP.
- **Online-Suche:** OpenStreetMap/Overpass mit Ausweichservern und der neue KV-Register-Assistent für alle Bundesländer, mit Ausweichseiten. Die Dublettenprüfung ist schneller.
- **Suchquellen-Test** unter Einstellungen → Debug.
- **Pflichtfelder** sind rot markiert. Im Kalender lassen sich Tage anklicken.
- **Schließen:** Abfrage, ob das Programm im Hintergrund weiterläuft (Symbol im Infobereich) oder beendet wird.

## 1.0.2 (7. Dezember 2026)

- **Version & Historie** zeigt die installierte Version und die Versionshinweise des gewählten GitHub-Kanals. Die Update-Suche ist über die Hauptleiste und die Einstellungen erreichbar.
- Telefonische Rückfragen, Rückrufe und Wartefristen können als Aufgaben erfasst werden. Gesprächsergebnisse lassen sich mit passenden Folgeaufgaben für Termine, Unterlagen oder Wartelisten speichern.
- Die Praxisdetails und das Dashboard wurden überarbeitet. **Feedback & Kontakt** ist direkt über die Hauptleiste erreichbar. Die Hilfe enthält aktualisierte Erläuterungen und Screenshots.
- Beim Bestätigen eines Postversands legt die App eine Aufgabe zur Nachverfolgung an. Der Kalenderexport mit Checkliste ist optional.
- Die portable EXE enthält eine aktualisierte .NET-8-Laufzeit. Die SQLite- und PKCS-Abhängigkeiten wurden auf Versionen mit Sicherheitskorrekturen aktualisiert.
- Die Versionsnummer steht zentral in der Projektdatei. Der Release-Tag verweist auf den Quellstand der mitgelieferten portablen Windows-x64-EXE.

## 1.0.1 (3. Dezember 2026)

- Interner Testbuild für den privaten GitHub-Update-Kanal mit portabler Windows-x64-EXE und integrierter .NET-Laufzeit.
