# Versionshistorie

## 2.0.2

- **Programmupdates:** Die App bietet das passende Paket für die aktuelle Installation an und startet den Download erst nach Bestätigung.
- **Aufgaben:** Telefonische Rückfragen, Rückruffristen, Folgeaufgaben und Postversand wurden aus 1.0.2 übernommen.
- **Praxisdetails und Hauptleiste:** Erweiterte Praxisansicht, Feedback, Versionshistorie und direkter Einstieg in die Aufgabenbearbeitung.
- **Terminbestätigung und Kalender:** Ein gemeinsamer Editor für Antwort und zitierte Originalnachricht, rote Anzeige für Termine der nächsten sieben Tage und bündige Kalenderbedienelemente.
- **Hilfe und Disclaimer:** Ausführliche Anleitungen zu Aufgaben und Menüpunkten, zusätzliche Beispiel-Screenshots und Hinweise zur Therapiesuche und zum Datenschutz.

## 2.0.0 (in Arbeit)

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
