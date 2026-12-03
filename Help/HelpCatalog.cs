namespace TherapieTerminPlaner
{
    internal enum HelpTopic
    {
        Overview, QuickStart, MailSettings, Search, Practices, Mail, FirstContactMail, FirstContactPhone,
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
                "Trage unter Einstellungen → Mail deinen Anzeigenamen, deine Adresse, den Benutzernamen und das Passwort ein. " +
                "IMAP ruft Mails ab. SMTP verschickt sie. Übernimm Server, Ports und Verschlüsselung von deinem Anbieter. " +
                "Verbindung testen schickt eine Testmail an deine Absenderadresse. Klicke danach auf Speichern."),
            new("Eine eigene Adresse für Kalenderexporte",
                "Unter Kalenderexport an kannst du eine zweite eigene Adresse eintragen, auch bei Gmail oder iCloud. " +
                "Dorthin kommen ausgewählte Kalendereinträge, Checklisten und Posterinnerungen. " +
                "Öffne die .ics-Datei im Zielpostfach, um den Termin in deinen Kalender zu übernehmen."),
            new("Praxen finden und übernehmen",
                "Öffne Online-Suche und gib eine PLZ oder einen Ort ein. Wähle den Radius und eine verfügbare Quelle, zum Beispiel 116117. " +
                "Prüfe die Ergebnisse und übernimm passende Praxen. Sie erscheinen in den Rohdaten und die App legt passende Erstaufgaben an. " +
                "Über Hilfe oder F1 findest du die Anleitung später jederzeit wieder.")
        ];

        internal static readonly HelpChapter[] Chapters =
        [
            new(HelpTopic.Overview, "Dashboard und Aufgaben",
            [
                new("Mit dem nächsten Schritt anfangen",
                    "Im Dashboard stehen die nächste Aufgabe und die Kacheln für die einzelnen Aufgabenarten. Klicke auf eine Kachel, " +
                    "um die zugehörigen Aufgaben zu öffnen. Der Tab Aufgaben zeigt die Aufgaben als Liste. Im Kalender siehst du geplante Aufgaben und Termine."),
                new("Durch mehrere Aufgaben wechseln",
                    "In vielen Aufgabenfenstern wechselst du mit Zurück, Weiter oder Zufall die Praxis. Die Kontaktkachel zeigt die Daten der aktuellen Praxis. " +
                    "Über die offenen Aufgaben derselben Praxis kannst du direkt zu einem verwandten Vorgang wechseln."),
                new("Hilfe für das aktuelle Fenster",
                    "Die Schaltfläche Hilfe befindet sich rechts neben Postausgang. F1 öffnet die Hilfe am passenden Kapitel, wenn du beispielsweise " +
                    "eine Terminbestätigung, eine Unterlagenaufgabe oder die Mail-Einstellungen geöffnet hast."),
                new("Dashboard mit Beispieldaten", "", "dashboard.png")
            ]),
            new(HelpTopic.QuickStart, "Erste Schritte", FirstStart),
            new(HelpTopic.MailSettings, "Mail und Kalender einrichten",
            [
                new("Geeignetes Postfach wählen", MailProviderGuidance),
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
                    "dann speichere mit Speichern. Unter Einstellungen → Ablauf kannst du den Mailabruf beim Start sowie das Abrufintervall festlegen. " +
                    "Das Intervall 0 lässt den regelmäßigen Abruf aus. Dort findest du auch den Versandabstand und den Standardordner für Anhänge."),
                new("Mail-Einstellungen mit fiktiven Adressen", "", "einstellungen-mail.png")
            ]),
            new(HelpTopic.Search, "Online-Suche",
            [
                new("Suchgebiet und Quellen wählen",
                    "Öffne Online-Suche, trage eine PLZ oder einen Ort ein und wähle den Radius. Prüfe die Suchbegriffe und die Fachrichtung. " +
                    "Aktiviere mindestens eine Quelle und klicke auf Suche starten. 116117 und OpenStreetMap / Overpass können Treffer liefern. " +
                    "Internetsuche, KV-Register und Klinikquellen sind als Anbieter vorbereitet und liefern im aktuellen Stand noch keine Treffer."),
                new("Ergebnisse prüfen und übernehmen",
                    "Nutze Ergebnisliste und Karte zur Orientierung. Prüfe Fachrichtung, Adresse und Kontaktweg. Markiere passende Treffer und klicke auf Ausgewählte übernehmen. " +
                    "Die App legt daraus Praxisdaten und passende erste Aufgaben an. Bei einer passenden vorhandenen Praxis ergänzt sie Quelldaten."),
                new("Suchfelder und Quellen ein- oder ausschalten",
                    "Unter Einstellungen → Debug → Online-Suche kannst du Suchbegriffe und Fachrichtung separat zum Bearbeiten freigeben. " +
                    "Dort legst du auch fest, ob OpenStreetMap / Overpass, Internetsuche, KV-Register und Kliniken im Suchfenster auswählbar sind."),
                new("Suchmaske mit freigegebenen Feldern und Quellen", "", "online-suche.png")
            ]),
            new(HelpTopic.Practices, "Rohdaten und Praxisdateien",
            [
                new("Praxen pflegen",
                    "Öffne Rohdaten, um Praxen zu erfassen, zu bearbeiten oder aus einer CSV zu importieren. Prüfe besonders die E-Mail-Adresse und die Telefonnummer. " +
                    "Diese Daten entscheiden mit über den vorgeschlagenen Erstkontakt. Der CSV-Export speichert seine Datei am von dir ausgewählten Ort."),
                new("Empfangene Dateien ansehen",
                    "In den Aufgabenfenstern mit linker Kontaktkachel öffnet Dateien der Praxis die gespeicherten Anhänge dieser Praxis. " +
                    "Name und Größe stehen in der Liste. Ein Doppelklick öffnet das Dokument oder Bild mit der Windows-Standardanwendung. " +
                    "Identische Anhänge werden anhand ihres Inhalts erkannt. Die Ansicht dient zum Nachlesen und Öffnen."),
                new("Rohdaten mit Beispielpraxen", "", "rohdaten.png")
            ]),
            new(HelpTopic.Mail, "Posteingang und Postausgang",
            [
                new("Mail lesen und auswerten",
                    "Öffne Posteingang und klicke bei Bedarf auf Abrufen. Wähle eine Nachricht für die Vorschau. Die App wertet neue Mails regelbasiert aus und ordnet " +
                    "passende Nachrichten Praxen zu. Daraus können neue Aufgaben entstehen. Im Kontaktverlauf einer Praxis stehen die zugeordneten lokalen Vorgänge."),
                new("Antwort vorbereiten und Versand prüfen",
                    "Über Antworten lässt sich eine Mail vorbereiten. Eine in den Postausgang gestellte Mail kann die App automatisch senden. " +
                    "Der Versandabstand gilt für mehrere Nachrichten. Gesendete Mails findest du unter Postausgang → Gesendet. Dort kannst du Empfänger, Betreff und Klartext nachlesen."),
                new("Bei Versandfehlern zuerst den Status lesen",
                    "Prüfe bei einer Fehlermeldung im Postausgang die SMTP-Einstellungen und den Versandstatus. Meldet die App eine unklare Annahme durch den Server, " +
                    "prüfe die Zustellung vor einem erneuten Sendeversuch."),
                new("Gesendete Beispielmail im Postausgang", "", "postausgang.png")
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
                    "Mit Erledigt schließt du die Bearbeitung ab. Bei einer Bestätigung kannst du zusätzlich den Kalenderexport wählen."),
                new("Bestätigung per Mail am Beispieltermin", "", "termin-bestaetigen.png")
            ]),
            new(HelpTopic.AppointmentAttendance, "Termin wahrnehmen",
            [
                new("Anstehenden Termin auswählen",
                    "Die Kachel Termin wahrnehmen zeigt bestätigte Termine. Wähle links einen Termin. Dort findest du Datum, Resttage, Kontakt und Adresse. " +
                    "Rechts steht die jeweilige Checkliste für die Vorbereitung."),
                new("Vorbereitung abhaken und mitnehmen",
                    "Wähle Präsenz oder Online und ergänze eigene Fragen, Unterlagen, Anfahrt oder Meeting-Link. Die App speichert die Checkliste zum Termin. " +
                    "Mit Checkliste senden erhältst du den aktuellen Stand zusammen mit einem Kalendereintrag an die Adresse für Kalenderexporte."),
                new("Termin und Vorbereitung im Aufgabenfenster", "", "termin-wahrnehmen.png")
            ]),
            new(HelpTopic.Documents, "Unterlagen zusammenstellen und senden",
            [
                new("Dateien auswählen",
                    "Öffne Unterlagen und klicke auf Unterlagen zusammenstellen. Datei/en hinzufügen öffnet die Windows-Dateiauswahl. " +
                    "Markiere die gewünschten Dateien und prüfe sie anhand von Namen und Größe. Ein Doppelklick öffnet eine Datei. " +
                    "Über Entfernen kannst du die Auswahl korrigieren. Übernimm sie mit Dateien ausgewählt."),
                new("Antwortmail vorbereiten",
                    "Wähle Per Mail senden. Die Vorschau zeigt Antworttext, die Dateinamen und darunter die Originalnachricht. " +
                    "Kontrolliere Adresse, Betreff und Anhänge. Bei größeren Dateimengen entstehen mehrere nummerierte Mails. " +
                    "Ist eine einzelne Datei einschließlich Mailkodierung zu groß, wähle eine kleinere Datei oder passe die Grenze in Einstellungen → Mail an."),
                new("Jetzt senden oder zur Post wechseln",
                    "Erst Senden rechts unten verschickt die Mail. Wenn ein Teilversand unterbrochen wurde, beachte den gespeicherten Versandstatus vor einem weiteren Versuch. " +
                    "Per Post senden führt zur Posterinnerung. Mit Zurücksetzen kannst du die Auswahl vor dem Versand verwerfen."),
                new("Unterlagen-Aufgabe mit Antwortvorschau", "", "unterlagen.png")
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
                    "Gib im Windows-Explorer %APPDATA%\\TherapieTerminPlaner ein. Dort liegen Einstellungen, SQLite-Datenbank, Mailverläufe und gespeicherte Praxisdateien. " +
                    "Die Originalmails im Serverpostfach kannst du weiter über Posteingang abrufen."),
                new("Mail-Debug und Datenreset",
                    "Unter Einstellungen → Debug kannst du die Diagnosefenster aktivieren. Lokale Arbeitsdaten zurücksetzen entfernt nach Bestätigung Aufgaben, " +
                    "Praxisdaten, lokale Mailverläufe und Anhänge. Einstellungen und Vorlagen bleiben erhalten. Servermails bleiben im Postfach. " +
                    "Der Import überspringt nach einem Reset Nachrichten, die vor dem Reset eingegangen sind.")
            ])
        ];
    }
}
