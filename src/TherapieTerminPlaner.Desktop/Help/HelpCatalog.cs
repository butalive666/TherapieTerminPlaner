namespace TherapieTerminPlaner
{
    internal enum HelpTopic
    {
        Overview, QuickStart, Design, MailSettings, Search, Practices, Mail, FirstContactMail, FirstContactPhone,
        AppointmentConfirmation, AppointmentAttendance, Documents, Postal, Waiting, Review, Research, Data
    }

    internal sealed record HelpSection(string Heading, string Text, string? Screenshot = null);

    internal sealed record HelpChapter(HelpTopic Topic, string Title, IReadOnlyList<HelpSection> Sections)
    {
        public override string ToString() => Title;
    }

    internal static class HelpCatalog
    {
        private const string MailProviderGuidance =
            "Für den Kontakt mit Praxen empfehlen wir ein GMX-Postfach oder einen vergleichbaren Anbieter mit IMAP und SMTP. " +
            "Die aktuelle Unterstützung für das Praxispostfach schließt Gmail (Google), iCloud Mail (Apple) und vergleichbare Konten aus.";

        internal static readonly HelpSection[] FirstStart =
        [
            new("Entwicklungsversion und Praxispostfach",
                "Der TherapieTerminPlaner befindet sich noch in der Entwicklung. Funktionen und Abläufe können sich ändern. " +
                "Lege dir möglichst eine eigene Adresse für die Therapiesuche an. " + MailProviderGuidance),
            new("Empfang und Versand einrichten",
                "Wähle unter Einstellungen → Mail zuerst, wie Mails versendet werden. Mit Eigenes Postfach (IMAP/SMTP) verschickt die App Mails selbst. " +
                "Trage dann Anzeigename, Adresse, Benutzername und Passwort ein und übernimm Server, Ports und Verschlüsselung von deinem Anbieter. " +
                "Mit Lokales Mailprogramm öffnet die App jede Mail nach deiner Bestätigung in Outlook, Thunderbird oder Apple Mail. " +
                "Pflichtfelder sind mit einem roten * markiert. Du kannst die Einstellungen auch speichern, bevor die Mail eingerichtet ist."),
            new("Eine eigene Adresse für Kalenderexporte",
                "Unter Kalenderexport an kannst du eine zweite eigene Adresse eintragen, auch bei Gmail oder iCloud. " +
                "Dorthin kommen ausgewählte Kalendereinträge, Checklisten und Posterinnerungen. " +
                "Öffne die .ics-Datei im Zielpostfach, um den Termin in deinen Kalender zu übernehmen."),
            new("Praxen finden und übernehmen",
                "Öffne Online-Suche und gib eine PLZ oder einen Ort ein. Wähle den Radius und die Quellen: 116117, OpenStreetMap / Overpass oder das KV-Register. " +
                "Prüfe die Ergebnisse und übernimm passende Praxen. Sie erscheinen in den Rohdaten und die App legt passende Erstaufgaben an. " +
                "Über Hilfe oder F1 findest du die Anleitung später jederzeit wieder."),
            new("Hell oder dunkel",
                "Mit dem Mond- bzw. Sonnensymbol oben rechts wechselst du zwischen hellem und dunklem Design. " +
                "Unter Einstellungen → Darstellung kannst du auch System wählen. Dann folgt die App deinem Betriebssystem.")
        ];

        internal static readonly HelpChapter[] Chapters =
        [
            new(HelpTopic.Overview, "Dashboard und Aufgaben",
            [
                new("Mit dem nächsten Schritt anfangen",
                    "Im Dashboard stehen die nächste Aufgabe und die Kacheln für die einzelnen Aufgabenarten. Klicke auf eine Kachel, " +
                    "um die zugehörigen Aufgaben zu öffnen. Der Tab Aufgaben zeigt die Aufgaben als Liste."),
                new("Kalender unten nutzen",
                    "Der Kalender zeigt die aktuellen 30 Tage oder mit < und > einen ganzen Monat. Farbige Balken stehen für Aufgaben, grün hinterlegte Tage für Termine. " +
                    "Klicke auf einen Tag, um seine Aufgaben zu sehen. Ein Klick auf eine Aufgabe öffnet sie direkt. Heute springt zurück zum aktuellen Zeitraum. " +
                    "Die Trennlinie über dem Kalender kannst du mit der Maus verschieben."),
                new("Durch mehrere Aufgaben wechseln",
                    "In vielen Aufgabenfenstern wechselst du mit Zurück, Weiter oder Zufall die Praxis. Die Kontaktkachel zeigt die Daten der aktuellen Praxis. " +
                    "Über die offenen Aufgaben derselben Praxis kannst du direkt zu einem verwandten Vorgang wechseln."),
                new("Hilfe für das aktuelle Fenster",
                    "Die Schaltfläche Hilfe befindet sich in der Kopfleiste rechts neben Einstellungen. F1 öffnet die Hilfe am passenden Kapitel, wenn du beispielsweise " +
                    "eine Terminbestätigung, eine Unterlagenaufgabe oder die Mail-Einstellungen geöffnet hast."),
                new("Dashboard", "", "dashboard.png")
            ]),
            new(HelpTopic.QuickStart, "Erste Schritte", FirstStart),
            new(HelpTopic.Design, "Bedienung und Darstellung",
            [
                new("Kopfleiste",
                    "Oben befindet sich die Kopfleiste mit Logo und den Bereichen Rohdaten, Online-Suche, Posteingang, Postausgang, Einstellungen und Hilfe. " +
                    "Du kannst das Fenster an der Kopfleiste verschieben. Ein Doppelklick maximiert es oder stellt es wieder her. " +
                    "Unter Windows liegen rechts die Knöpfe zum Minimieren, Maximieren und Schließen. Unter macOS bleiben die gewohnten Fensterknöpfe links."),
                new("Heller und dunkler Modus",
                    "Das Symbol ganz rechts in der Kopfleiste wechselt sofort zwischen hell und dunkel und merkt sich die Wahl. " +
                    "Unter Einstellungen → Darstellung stehen System, Hell und Dunkel zur Auswahl. System folgt dem Farbschema deines Betriebssystems."),
                new("Schließen oder im Hintergrund weiterlaufen",
                    "Beim Klick auf das X fragt das Programm, ob es im Hintergrund weiterlaufen oder komplett beendet werden soll. " +
                    "Im Hintergrund laufen Mailabruf und Postausgang weiter. Unter Windows und macOS erscheint dann ein Symbol im Infobereich der Taskleiste bzw. der Menüleiste: " +
                    "Ein Klick öffnet das Programm wieder, über das Kontextmenü kannst du es beenden. Unter Linux wird das Fenster stattdessen minimiert. " +
                    "Mit Auswahl merken entfällt die Frage. Ändern kannst du das unter Einstellungen → Darstellung → Beim Schließen (X)."),
                new("Pflichtfelder",
                    "Felder, die ausgefüllt sein müssen, sind mit einem roten * markiert, zum Beispiel PLZ / Ort in der Online-Suche oder der Name einer Praxis. " +
                    "Welche Mailfelder Pflicht sind, hängt von der gewählten Versandart ab."),
                new("Einstellungen → Darstellung", "", "darstellung.png"),
                new("Dashboard im dunklen Modus", "", "dashboard-dunkel.png")
            ]),
            new(HelpTopic.MailSettings, "Mail und Kalender einrichten",
            [
                new("Geeignetes Postfach wählen", MailProviderGuidance),
                new("Versandart wählen",
                    "Unter Versand über legst du fest, wie Mails rausgehen. Eigenes Postfach (IMAP/SMTP) versendet direkt und kann den Postausgang automatisch abarbeiten. " +
                    "Lokales Mailprogramm öffnet jede Mail nach einer Rückfrage in deinem Standard-Mailprogramm (z. B. Outlook, Thunderbird oder Apple Mail). " +
                    "Du prüfst sie dort, klickst auf Senden und bestätigst danach in der App, dass sie abgeschickt wurde. Mails ohne Anhang öffnen sich als neue Nachricht, " +
                    "Mails mit Anhang als Entwurf (.eml). Falls dein Mailprogramm den Entwurf nur anzeigt, wähle dort Als neu bearbeiten. " +
                    "In diesem Modus sendet die App nie automatisch. Antworten ruft sie nur ab, wenn du IMAP ausfüllst."),
                new("Postfach und beide Server",
                    "Öffne Einstellungen → Mail. Wähle einen Anbieter oder Benutzerdefiniert. Trage Anzeigename, Absenderadresse, Benutzername und Passwort ein. " +
                    "Der Benutzername entspricht häufig der E-Mail-Adresse. Übernimm IMAP- und SMTP-Server, Port und Verschlüsselung aus der Anleitung deines Anbieters. " +
                    "Falls der Anbieter ein App-Passwort vorsieht, verwende es für die Anmeldung."),
                new("Kalenderempfänger und Nachrichtengröße",
                    "Gib unter Kalenderexport an deine Zieladresse für .ics-Dateien und Kalender-Checklisten ein. Du kannst die Adresse deines Handys oder deines Hauptpostfachs nutzen. " +
                    "Als reine Empfängeradresse kommt auch Gmail oder iCloud Mail infrage. " +
                    "Unter Mailgröße (MB) legst du die Obergrenze für den Unterlagenversand fest. Standard sind 10 MB je fertig kodierter Nachricht."),
                new("Verbindung testen und Einstellungen speichern",
                    "Verbindung testen prüft IMAP und SMTP und verschickt eine Testmail an deine Absenderadresse. Prüfe bei einem Fehler die Serverdaten und Anmeldung, " +
                    "dann speichere mit Speichern. Pflichtfelder sind mit einem roten * markiert. Solange Adresse, Benutzername und Passwort leer sind, " +
                    "kannst du trotzdem speichern, zum Beispiel um nur Einstellungen unter Ablauf, Darstellung oder Debug zu ändern. Unter Einstellungen → Ablauf kannst du den Mailabruf beim Start sowie das Abrufintervall festlegen. " +
                    "Das Intervall 0 lässt den regelmäßigen Abruf aus. Dort findest du auch den Versandabstand und den Standardordner für Anhänge."),
                new("Mail-Einstellungen mit fiktiven Adressen", "", "einstellungen-mail.png")
            ]),
            new(HelpTopic.Search, "Online-Suche",
            [
                new("Suchgebiet und Quellen wählen",
                    "Öffne Online-Suche, trage eine PLZ oder einen Ort ein und wähle den Radius. Prüfe die Suchbegriffe und die Fachrichtung. " +
                    "Aktiviere mindestens eine Quelle und klicke auf Suche starten. PLZ / Ort und Quellen sind Pflichtangaben (*). " +
                    "116117 und OpenStreetMap / Overpass sind voreingestellt und suchen automatisch. Internetsuche und Klinikquellen sind vorbereitet und liefern noch keine Treffer."),
                new("116117-Suche",
                    "Die App öffnet die Arztsuche von 116117 unsichtbar in Microsoft Edge oder Google Chrome und liest die Treffer aus. " +
                    "Ist keiner der beiden installiert, lädt sie beim ersten Mal einmalig Chromium herunter. Klappt die Suche nicht, erscheint eine Meldung. " +
                    "Details stehen dann im Ordner Logs (siehe Daten und Debug) in der Datei 116117-<Datum>.log."),
                new("OpenStreetMap / Overpass",
                    "Diese Quelle sucht frei verfügbare Kartendaten nach Praxen, Psychotherapeuten und Kliniken im gewählten Radius. " +
                    "Die Einträge sind oft knapper als bei 116117, enthalten aber manchmal Website oder E-Mail-Adresse."),
                new("KV-Register (Assistent)",
                    "Die Kassenärztlichen Vereinigungen bieten keine offene Schnittstelle. Deshalb hilft ein Assistent: Wähle das Bundesland " +
                    "(für NRW gibt es Nordrhein-Westfalen und Westfalen-Lippe) und klicke auf KV-Arztsuche öffnen. Suche dort wie gewohnt. " +
                    "Sobald die Trefferliste zu sehen ist, klicke auf Treffer dieser Seite lesen. Bei mehreren Seiten blätterst du weiter und liest erneut. " +
                    "Treffer übernehmen fügt sie der gemeinsamen Ergebnisliste hinzu. Das Bundesland kannst du unter Einstellungen → Ablauf vorbelegen. " +
                    "Ist die hinterlegte Seite einer KV nicht erreichbar, öffnet der Assistent automatisch die Startseite der KV und zuletzt die gemeinsame Arztsuche 116117. " +
                    "Treffer aus dem KV-Register werden nicht wegen des Radius aussortiert, sondern nur als außerhalb des Suchradius markiert."),
                new("Ergebnisse prüfen und übernehmen",
                    "Nutze Ergebnisliste und Karte zur Orientierung. Prüfe Fachrichtung, Adresse und Kontaktweg. Markiere passende Treffer und klicke auf Ausgewählte übernehmen. " +
                    "Die App legt daraus Praxisdaten und passende erste Aufgaben an. Bei einer passenden vorhandenen Praxis ergänzt sie Quelldaten."),
                new("Suchfelder und Quellen ein- oder ausschalten",
                    "Unter Einstellungen → Debug → Online-Suche kannst du Suchbegriffe und Fachrichtung separat zum Bearbeiten freigeben. " +
                    "Dort legst du auch fest, ob Internetsuche und Kliniken im Suchfenster auswählbar sind. Im Debugmodus der 116117-Suche ist das Browserfenster sichtbar."),
                new("Suchmaske", "", "online-suche.png")
            ]),
            new(HelpTopic.Practices, "Rohdaten und Praxisdateien",
            [
                new("Praxen pflegen",
                    "Öffne Rohdaten, um Praxen zu erfassen, zu bearbeiten oder aus einer CSV zu importieren. Der Name ist Pflicht (*). Prüfe besonders die E-Mail-Adresse und die Telefonnummer. " +
                    "Diese Daten entscheiden mit über den vorgeschlagenen Erstkontakt. Der CSV-Export speichert seine Datei am von dir ausgewählten Ort."),
                new("Empfangene Dateien ansehen",
                    "In den Aufgabenfenstern mit linker Kontaktkachel öffnet Dateien der Praxis die gespeicherten Anhänge dieser Praxis. " +
                    "Name und Größe stehen in der Liste. Ein Doppelklick öffnet das Dokument oder Bild mit der Standardanwendung deines Systems. " +
                    "Identische Anhänge werden anhand ihres Inhalts erkannt. Die Ansicht dient zum Nachlesen und Öffnen."),
                new("Rohdaten", "", "rohdaten.png")
            ]),
            new(HelpTopic.Mail, "Posteingang und Postausgang",
            [
                new("Mail lesen und auswerten",
                    "Öffne Posteingang und klicke bei Bedarf auf Abrufen. Wähle eine Nachricht für die Vorschau. Die App wertet neue Mails regelbasiert aus und ordnet " +
                    "passende Nachrichten Praxen zu. Daraus können neue Aufgaben entstehen. Im Kontaktverlauf einer Praxis stehen die zugeordneten lokalen Vorgänge."),
                new("Antwort vorbereiten und Versand prüfen",
                    "Über Antworten lässt sich eine Mail vorbereiten. Eine in den Postausgang gestellte Mail kann die App automatisch senden, " +
                    "außer du hast Lokales Mailprogramm gewählt. Dann markierst du die Mails und klickst auf Markierte Mails senden. " +
                    "Der Versandabstand gilt für mehrere Nachrichten. Gesendete Mails findest du unter Postausgang → Gesendet. Dort kannst du Empfänger, Betreff und Klartext nachlesen."),
                new("Bei Versandfehlern zuerst den Status lesen",
                    "Prüfe bei einer Fehlermeldung im Postausgang die SMTP-Einstellungen und den Versandstatus. Meldet die App eine unklare Annahme durch den Server, " +
                    "prüfe die Zustellung vor einem erneuten Sendeversuch. Beim lokalen Mailprogramm zählt eine Mail erst als gesendet, wenn du das in der App bestätigst.")
            ]),
            new(HelpTopic.FirstContactMail, "Erstkontakt und Nachfassen per Mail",
            [
                new("Vorschau prüfen und auswählen",
                    "Öffne Erstkontakt Mail oder Mail-Nachfassen im Dashboard. Markiere die zu versendenden Aufgaben in der Liste. " +
                    "Wähle eine Zeile, um rechts den Empfänger und den vorgeschlagenen Mailtext zu prüfen. Vorlagen bearbeitest du unter Einstellungen → Mailvorlagen."),
                new("Senden oder auf später setzen",
                    "Mails senden zeigt die Anzahl der markierten Aufgaben. Bestätige erst nach der Prüfung. Die App hält den eingestellten Abstand zwischen Mails ein " +
                    "und protokolliert gesendete Nachrichten. Aufgaben, die du später bearbeiten willst, kannst du über die Pausenfunktion zurückstellen.")
            ]),
            new(HelpTopic.FirstContactPhone, "Erstkontakt per Telefon",
            [
                new("Anrufen und Gespräch festhalten",
                    "Öffne Erstkontakt Telefon. Links stehen Telefonnummer und Kontaktdaten. Über Leitfaden anzeigen kannst du Fragen zum Gespräch einblenden. " +
                    "Trage den Gesprächsverlauf oder zugesagte nächste Schritte in die Gesprächsnotiz ein."),
                new("Ergebnis speichern",
                    "Wähle das passende Ergebnis, beispielsweise Nicht erreicht, Rückruf vereinbart, Termin erhalten oder Unterlagen erforderlich. " +
                    "Ergänze die eingeblendeten Angaben und klicke auf Ergebnis speichern. Je nach Ergebnis kann die App eine neue Kontaktaufgabe, " +
                    "eine Wiedervorlage oder eine Unterlagenaufgabe anlegen.")
            ]),
            new(HelpTopic.AppointmentConfirmation, "Termin / Bestätigung",
            [
                new("Termin und Bestätigungsweg prüfen",
                    "Öffne Termin / Bestätigung und vergleiche den vorgeschlagenen Termin mit der Originalmail im Kontaktverlauf. " +
                    "Die App übernimmt einen erkannten Telefonhinweis und verwendet sonst Mail. Du kannst den Weg im Aufgabenfenster ändern."),
                new("Per Mail zusagen",
                    "Klicke auf Datum geprüft. Wenn Unterlagen verlangt werden, wähle Unterlagen zusammenstellen oder Keine Unterlagen vorhanden. " +
                    "Im Auswahlfenster kannst du mehrere Dateien hinzufügen, öffnen und einzeln entfernen. Prüfe anschließend die Antwortvorschau. " +
                    "Kalenderexport ist optional und wird zusammen mit der Bestätigung erst durch Senden ausgelöst."),
                new("Verschieben, rückfragen oder absagen",
                    "Für eine Verschiebung wählst du Datum und Tageshälfte und fügst den Vorschlag mit + hinzu. " +
                    "Bei einer Rückfrage ergänzt du deinen eigenen Text im Antwortfeld. Für eine Absage prüfst du den vorbereiteten Absagetext. " +
                    "Diese drei Antwortwege brauchen keine Datumsfreigabe. Zurücksetzen verwirft die vorbereitete Auswahl vor dem Versand."),
                new("Telefonisch klären",
                    "Wähle Bestätigen, Absage, Terminverschiebung oder Rückfrage. Für eine Verschiebung gehört mindestens ein Ausweichtermin in die Liste. " +
                    "Das Seitenfenster zeigt die Telefonnummer, den Gesprächsleitfaden und die automatisch gespeicherte Gesprächsnotiz. " +
                    "Mit Erledigt schließt du die Bearbeitung ab. Bei einer Bestätigung kannst du zusätzlich den Kalenderexport wählen.")
            ]),
            new(HelpTopic.AppointmentAttendance, "Termin wahrnehmen",
            [
                new("Anstehenden Termin auswählen",
                    "Die Kachel Termin wahrnehmen zeigt bestätigte Termine. Wähle links einen Termin. Dort findest du Datum, Resttage, Kontakt und Adresse. " +
                    "Rechts steht die jeweilige Checkliste für die Vorbereitung."),
                new("Vorbereitung abhaken und mitnehmen",
                    "Wähle Präsenz oder Online und ergänze eigene Fragen, Unterlagen, Anfahrt oder Meeting-Link. Die App speichert die Checkliste zum Termin. " +
                    "Mit Checkliste senden erhältst du den aktuellen Stand zusammen mit einem Kalendereintrag an die Adresse für Kalenderexporte.")
            ]),
            new(HelpTopic.Documents, "Unterlagen zusammenstellen und senden",
            [
                new("Dateien auswählen",
                    "Öffne Unterlagen und klicke auf Unterlagen zusammenstellen. Datei/en hinzufügen öffnet die Dateiauswahl deines Systems. " +
                    "Markiere die gewünschten Dateien und prüfe sie anhand von Namen und Größe. Ein Doppelklick öffnet eine Datei. " +
                    "Über Entfernen kannst du die Auswahl korrigieren. Übernimm sie mit Dateien ausgewählt."),
                new("Antwortmail vorbereiten",
                    "Wähle Per Mail senden. Die Vorschau zeigt Antworttext, die Dateinamen und darunter die Originalnachricht. " +
                    "Kontrolliere Adresse, Betreff und Anhänge. Bei größeren Dateimengen entstehen mehrere nummerierte Mails. " +
                    "Ist eine einzelne Datei einschließlich Mailkodierung zu groß, wähle eine kleinere Datei oder passe die Grenze in Einstellungen → Mail an."),
                new("Jetzt senden oder zur Post wechseln",
                    "Erst Senden rechts unten verschickt die Mail. Wenn ein Teilversand unterbrochen wurde, beachte den gespeicherten Versandstatus vor einem weiteren Versuch. " +
                    "Per Post senden führt zur Posterinnerung. Mit Zurücksetzen kannst du die Auswahl vor dem Versand verwerfen.")
            ]),
            new(HelpTopic.Postal, "Postversand und Erinnerung",
            [
                new("Posterinnerung vorbereiten",
                    "Wähle in der Unterlagen-Aufgabe Per Post senden. Prüfe die Empfängeradresse, die Dateiliste und die Anzahl der Kalendertage. " +
                    "Die Voreinstellung sind zwei Tage. Klicke auf Kalendereintrag mit Checkliste vormerken und anschließend im Aufgabenfenster auf Senden."),
                new("Checkliste und Folgeaufgabe nutzen",
                    "Die App sendet eine .ics-Datei und die HTML-Checkliste an deine eingestellte Kalenderadresse. Öffne die HTML-Datei im Browser, um die Punkte abzuhaken. " +
                    "Packe und verschicke den Brief selbst. Die Aufgabe Postversand prüfen erinnert dich am gewählten Datum daran, den Versand zu kontrollieren.")
            ]),
            new(HelpTopic.Waiting, "Auf Antwort oder Rückruf warten",
            [
                new("Wartende Aufgaben im Überblick",
                    "Unter Auf Mailantwort warten und Auf Rückruf warten stehen Vorgänge, bei denen die Praxis am Zug ist. " +
                    "Öffne die Kachel, wähle die Praxis und lies den Anlass der Rückfrage oder Rückrufbitte."),
                new("Nach Eingang abschließen",
                    "Wenn die Antwort oder der Rückruf eingegangen ist, kannst du die Warteaufgabe über Antwort erhalten oder Rückruf erhalten erledigen. " +
                    "Der Mailimport kann eine passende Mail-Warteaufgabe ebenfalls schließen.")
            ]),
            new(HelpTopic.Review, "Antworten prüfen und Rückrufe",
            [
                new("Die Originalnachricht lesen",
                    "Öffne Antwort / Rückfrage oder Telefonischer Rückruf. Vergleiche die erkannte Aufgabe mit der Mail im Kontaktverlauf. " +
                    "Bei einem Rückruf prüfe links zuerst die Telefonnummer und mögliche Hinweise zur Reihenfolge, etwa erst nach der Eingangsbestätigung für Unterlagen."),
                new("Den passenden Arbeitsweg wählen",
                    "Nutze die Kacheln als Orientierung für die Bearbeitung und prüfe die offenen Aufgaben derselben Praxis. " +
                    "Eine eigene Mail kannst du im Posteingang über Antworten vorbereiten. Für einen Anruf nutzt du die angezeigte Telefonnummer.")
            ]),
            new(HelpTopic.Research, "Kontakt recherchieren",
            [
                new("Kontaktmöglichkeit ermitteln",
                    "Öffne Recherche im Dashboard, wenn für eine Praxis ein geeigneter Kontaktweg oder Kontaktdaten fehlen. " +
                    "Prüfe die Website und vergleiche Mailadresse und Telefonnummer mit den Informationen der Praxis."),
                new("Verifizierte Kontaktdaten übernehmen",
                    "Trage die bestätigten Angaben in den Rohdaten der Praxis ein. Öffne danach das Dashboard und prüfe die vorgeschlagenen Aufgaben. " +
                    "Über Dateien der Praxis kannst du auch bei Rechercheaufgaben bereits gespeicherte Anhänge ansehen.")
            ]),
            new(HelpTopic.Data, "Daten und Debug",
            [
                new("Den lokalen Speicherordner öffnen",
                    "Die Daten liegen im Benutzerordner: unter Windows in %APPDATA%\\TherapieTerminPlaner (im Explorer eingeben), unter macOS in " +
                    "~/Library/Application Support/TherapieTerminPlaner und unter Linux in ~/.config/TherapieTerminPlaner. " +
                    "Dort liegen Einstellungen, SQLite-Datenbank, Mailverläufe, gespeicherte Praxisdateien und im Unterordner Logs die Protokolle. " +
                    "Die Originalmails im Serverpostfach kannst du weiter über Posteingang abrufen."),
                new("Mail-Debug und Datenreset",
                    "Unter Einstellungen → Debug kannst du die Diagnosefenster aktivieren. Lokale Arbeitsdaten zurücksetzen entfernt nach Bestätigung Aufgaben, " +
                    "Praxisdaten, lokale Mailverläufe und Anhänge. Einstellungen und Vorlagen bleiben erhalten. Servermails bleiben im Postfach. " +
                    "Der Import überspringt nach einem Reset Nachrichten, die vor dem Reset eingegangen sind."),
                new("Suchquellen prüfen",
                    "Unter Einstellungen → Debug → Suchquellen-Test prüft die App, ob Nominatim, die Overpass-Server, 116117 und die Arztsuchen aller KVs von deinem Computer aus erreichbar sind. " +
                    "Das Ergebnis erscheint in einem Fenster und wird als quellen-test-<Datum>.log im Ordner Logs gespeichert. HTTP 403 bedeutet meist nur einen Bot-Schutz, im Browser funktioniert die Seite dann trotzdem.")
            ])
        ];
    }
}
