# Sicherheits- und Performance-Prüfung (Version 2.0.3)

Stand: 8. Dezember 2026. Geprüft wurde der gesamte Quellcode (`src/`, rund 26 000 Zeilen), die Paket-Skripte und der Release-Workflow.
Vorgehen: Suche nach typischen Schwachstellenmustern in allen Dateien, gezielte Durchsicht der sicherheitsrelevanten Stellen
(Mailversand, Passwortspeicherung, Updater, Dateizugriffe, Prozessstarts, Browser-Automatisierung, CSV) und
`dotnet list package --vulnerable`. Das ersetzt keine formale Zertifizierung oder einen Penetrationstest.

Maßstab waren die BSI-Vorgaben, die für eine Desktop-App mit Gesundheitsbezug passen:

- **BSI TR-02102-1/-2:** kryptografische Verfahren und TLS
- **IT-Grundschutz CON.1 (Kryptokonzept), CON.8 (Software-Entwicklung), OPS.1.1.3 (Patch- und Änderungsmanagement), CON.2 (Datenschutz)**

## In 2.0.3 behoben

| Thema | Befund | Maßnahme | Bezug |
|---|---|---|---|
| Unverschlüsselte Mailverbindung | Ohne Haken bei SSL/STARTTLS wurden Passwort und Mailinhalte im Klartext übertragen | Verbindungen ohne TLS sind gesperrt, außer zu `localhost` (Testserver) | TR-02102-2 |
| Verwundbare Abhängigkeiten | `SQLitePCLRaw.lib.e_sqlite3 2.1.6` (GHSA-2m69-gcr7-jv3q, hoch), `System.Security.Cryptography.Pkcs 8.0.1` (GHSA-846f-f764-76mx, hoch) | Auf 2.1.14 bzw. 8.0.2 angehoben, `Microsoft.Data.Sqlite` auf 8.0.34; Dependabot eingerichtet | OPS.1.1.3 |
| Schlüsseldatei (macOS/Linux, Ersatz ohne Schlüsselbund) | Wurde kurz mit Standardrechten geschrieben und erst danach auf 600 gesetzt | Datei wird direkt mit 600 angelegt | CON.1 |
| Schlüssel im macOS-Schlüsselbund | Schlüssel stand beim Speichern in der Kommandozeile von `security` (für andere Prozesse sichtbar) | Übergabe über die Standardeingabe (`security -i`) | CON.1 |
| Datenordner (macOS/Linux) | Je nach System für andere Benutzer lesbar | Rechte 700 beim Start | CON.2 |
| Mailentwürfe im Temp-Ordner | `.eml`-Entwürfe mit persönlichen Angaben blieben dauerhaft liegen | Ordner nur für den Benutzer lesbar, Entwürfe nach zwei Tagen gelöscht | CON.2 |
| CSV-Export | Aus Websuchen übernommene Werte wie `=HYPERLINK(...)` wären in Excel/LibreOffice als Formel ausgeführt worden | Werte, die mit `= + - @` beginnen, bekommen ein Hochkomma; der Import entfernt es wieder | CON.8 |

## Geprüft und in Ordnung

- **Passwortspeicherung:** Windows nutzt DPAPI (Benutzerkontext), macOS/Linux AES-256-GCM mit zufälligem 96-Bit-Nonce; der Schlüssel liegt im Schlüsselbund des Systems. Entspricht TR-02102-1.
- **TLS-Zertifikate:** MailKit prüft Zertifikate; es gibt keine Stelle, die die Prüfung abschaltet.
- **SQL:** Alle Datenbankzugriffe sind parametrisiert, es wird kein SQL aus Texten zusammengesetzt.
- **Prozessstarts:** Externe Programme werden mit Argumentlisten ohne Shell gestartet. Anhänge dürfen nur mit erlaubten Dateitypen geöffnet werden.
- **Updater:** Downloads nur von GitHub-Hosts aus einer festen Liste über HTTPS, Größe und SHA-256 werden geprüft, der GitHub-Token wird nicht an den Download-Host gesendet.
- **Browser-Automatisierung:** Keine abgeschaltete Sandbox oder Websicherheit, keine ignorierten Zertifikatsfehler.
- **Protokolle:** Passwörter werden nicht protokolliert.

## Empfehlungen (nicht umgesetzt, brauchen eine Entscheidung)

1. **Datenbank verschlüsseln:** Praxisdaten, Aufgaben und Mailverläufe liegen unverschlüsselt in SQLite/JSON. Für Gesundheitsbezug empfiehlt sich SQLCipher oder mindestens die Festplattenverschlüsselung des Systems (BitLocker, FileVault, LUKS). Das ist eine größere Umstellung mit Datenmigration.
2. **Code-Signatur:** Das Windows-Setup ist unsigniert, die macOS-App nur ad hoc signiert. SmartScreen und Gatekeeper warnen deshalb. Abhilfe sind ein Code-Signing-Zertifikat und eine Apple-Developer-ID mit Notarisierung.
3. **Release-Signatur:** Die SHA-256-Prüfsumme stammt aus demselben Kanal (GitHub) wie das Paket. Eine eigene Signatur (z. B. minisign oder Sigstore) schützt auch bei einem übernommenen GitHub-Konto.
4. **Chromium-Nachinstallation:** Ohne Edge/Chrome lädt Playwright Chromium zur Laufzeit nach. Besser ist ein Hinweis zur Installation eines Browsers oder eine geprüfte Version im Paket.
5. **Debug-Protokolle:** Mail-Debug und gespeicherte Suchseiten enthalten Suchorte und Praxisdaten. Sie sollten nur zur Fehlersuche eingeschaltet und danach gelöscht werden.

## Performance

Behoben:

- **HttpClient je Suche:** Overpass und Nominatim legten bei jeder Suche einen neuen HttpClient an. Das kostet Verbindungsaufbau und kann Sockets blockieren. Jetzt gibt es einen gemeinsamen Client, und die Nominatim-Wartezeit gilt für alle Fenster gemeinsam.
- **116117-Protokoll:** Das Fenster hängte jede Zeile einzeln an den gesamten Text an (quadratischer Aufwand, Hunderte UI-Aktualisierungen je Suche). Jetzt wird gebündelt aktualisiert und die Länge begrenzt.
- **Regex-Cache:** Die Trefferauswertung nutzt deutlich mehr als die 15 Muster des Standard-Caches. Der Cache ist auf 128 Muster erhöht, Muster werden nicht ständig neu übersetzt.
- **Dublettenprüfung (schon in 2.0.0):** Geokodierung einmal je PLZ/Ort statt je Treffer.

Geprüft, ohne Handlungsbedarf:

- Die Datenbank hat Indizes auf den Such- und Sortierfeldern.
- Das Aktualisieren des Dashboards liest die Aufgaben dreimal aus SQLite. Bei üblichen Datenmengen (unter 1 000 Aufgaben) liegt das im Millisekundenbereich.
