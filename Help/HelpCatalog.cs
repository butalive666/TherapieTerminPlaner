namespace TherapieTerminPlaner
{
    internal enum HelpTopic
    {
        Overview, QuickStart, MailSettings, WorkflowSettings, Search, Practices, Mail, FirstContactMail, FirstContactPhone,
        AppointmentConfirmation, AppointmentAttendance, CalendarExport, Documents, Postal, AwaitMail, AwaitCallback,
        Review, AnswerQuestion, PhoneCallback, Research, ResearchContactData, MailFollowUp, FollowUpNoResponse,
        FollowUpWaitingList, Recontact, FeedbackAndVersions, Data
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

        internal static HelpTopic? TopicForTask(string? type) => type switch
        {
            PracticeTaskTypes.FirstContactMail => HelpTopic.FirstContactMail,
            PracticeTaskTypes.FirstContactPhone => HelpTopic.FirstContactPhone,
            PracticeTaskTypes.ResearchContactPath => HelpTopic.Research,
            PracticeTaskTypes.ResearchContactData => HelpTopic.ResearchContactData,
            PracticeTaskTypes.FollowUpNoResponse => HelpTopic.FollowUpNoResponse,
            PracticeTaskTypes.FollowUpWaitingList => HelpTopic.FollowUpWaitingList,
            PracticeTaskTypes.Recontact => HelpTopic.Recontact,
            PracticeTaskTypes.PhoneCallback => HelpTopic.PhoneCallback,
            PracticeTaskTypes.ReviewReply => HelpTopic.Review,
            PracticeTaskTypes.AnswerQuestion => HelpTopic.AnswerQuestion,
            PracticeTaskTypes.SendDocuments => HelpTopic.Documents,
            PracticeTaskTypes.ReviewPostalDocuments => HelpTopic.Postal,
            PracticeTaskTypes.ConfirmAppointment => HelpTopic.AppointmentConfirmation,
            PracticeTaskTypes.AttendAppointment => HelpTopic.AppointmentAttendance,
            PracticeTaskTypes.CalendarExport => HelpTopic.CalendarExport,
            PracticeTaskTypes.AwaitPracticeMail => HelpTopic.AwaitMail,
            PracticeTaskTypes.AwaitPracticeCall => HelpTopic.AwaitCallback,
            _ => null
        };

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
                "Im Dashboard öffnen die Aufgabenkacheln das passende Bearbeitungsfenster. Über Hilfe oder F1 findest du die Anleitung jederzeit wieder.")
        ];

        internal static readonly HelpChapter[] Chapters =
        [
            new(HelpTopic.Overview, "Dashboard und Aufgaben",
            [
                new("Navigation über Kacheln",
                    "Die Kacheln mit Symbolen oben öffnen Online-Suche, Einstellungen, Posteingang, Postausgang, Rohdaten und die Programmfunktionen. " +
                    "Darunter wechselst du über die Tab-Kacheln zwischen den geöffneten Bereichen. Der aktive Tab ist blau hervorgehoben. " +
                    "Zusätzliche Tabs schließt du über das × auf der Kachel."),
                new("Aufgaben bearbeiten oder Praxisdetails öffnen",
                    "Im Dashboard öffnen Nächste Aufgabe und die Kacheln der Aufgabenarten das jeweilige Bearbeitungsfenster. " +
                    "Der Tab Aufgaben zeigt offene Aufgaben als Liste. Ein Klick auf eine Zeile öffnet die Praxisdetails mit der ausgewählten Aufgabe. " +
                    "Im Kalender unter den Tabs stehen geplante Aufgaben und Termine."),
                new("Durch mehrere Aufgaben wechseln",
                    "In vielen Aufgabenfenstern wechselst du mit Zurück, Weiter oder Zufall die Praxis. Die Kontaktkachel zeigt die Daten der aktuellen Praxis. " +
                    "Über die offenen Aufgaben derselben Praxis kannst du direkt zu einem verwandten Vorgang wechseln."),
                new("Hilfe für das aktuelle Fenster",
                    "Die Kachel Hilfe befindet sich oben neben Feedback & Kontakt. In einem Aufgabenfenster öffnet F1 das Kapitel zur angezeigten Aufgabe. " +
                    "Links in der Hilfe kannst du jederzeit zu einem anderen Kapitel wechseln."),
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
            new(HelpTopic.WorkflowSettings, "Einstellungen für den Ablauf",
            [
                new("Fristen und Pausen festlegen",
                    "Unter Einstellungen → Ablauf legst du fest, wann nach einer Mail erneut nachgefragt wird, wie lange abgewählte Mails pausieren " +
                    "und wann ein weiterer Anruf oder ein eigener Rückruf fällig wird. Scrolle für die weiteren Felder nach unten."),
                new("Mailabruf, Versand und Ordner einstellen",
                    "Aktiviere bei Bedarf den Mailabruf beim Start oder setze ein regelmäßiges Abrufintervall. Bei 0 ist der regelmäßige Abruf aus. " +
                    "Hier stellst du auch den Abstand zwischen gesendeten Mails und den Standardordner für Anhänge ein. Über Speichern übernimmst du die Änderungen.")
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
            new(HelpTopic.Practices, "Rohdaten und Praxisdetails",
            [
                new("Praxen pflegen",
                    "Öffne Rohdaten, um Praxen anzulegen oder per CSV zu importieren. Ein Klick auf eine Praxiszeile öffnet die Praxisdetails. " +
                    "Dort stehen Kontaktdaten und Öffnungszeiten, Status und Wiedervorlage, Notizen, Aufgaben, Mailverlauf und Dokumente in eigenen Kacheln. " +
                    "Änderungen an den Praxisdaten übernimmst du mit Speichern."),
                new("Gesendete und empfangene Dokumente öffnen",
                    "Die Dokumentenkachel gruppiert Anhänge als Empfangen oder Gesendet. Dateien ohne Zuordnung zu einer Mail stehen unter Ohne Versandzuordnung. " +
                    "Wähle eine verfügbare Datei und klicke auf Öffnen oder benutze einen Doppelklick. Im Mailverlauf kannst du die zugehörigen Nachrichten nachlesen."),
                new("Praxisdetails mit Beispieldaten", "", "praxisdetails.png")
            ]),
            new(HelpTopic.Mail, "Posteingang und Postausgang",
            [
                new("Mail lesen und auswerten",
                    "Öffne Posteingang und klicke bei Bedarf auf Abrufen. Wähle eine Nachricht für die Vorschau. Die App wertet neue Mails regelbasiert aus und ordnet " +
                    "passende Nachrichten Praxen zu. Bei einer anderen Absenderadresse kann sie die Praxis über den Mailverlauf, eine bereits bekannte Adresse oder eine eindeutige Praxisdomain erkennen. " +
                    "Daraus können neue Aufgaben entstehen. Im Mailverlauf steht der tatsächliche Absender."),
                new("Antwort vorbereiten und Versand prüfen",
                    "Über Antworten lässt sich eine Mail vorbereiten. Eine in den Postausgang gestellte Mail kann die App automatisch senden. " +
                    "Der Versandabstand gilt für mehrere Nachrichten. Gesendete Mails findest du unter Postausgang → Gesendet. Dort kannst du Empfänger, Betreff und Klartext nachlesen."),
                new("Bei Versandfehlern zuerst den Status lesen",
                    "Prüfe bei einer Fehlermeldung im Postausgang die SMTP-Einstellungen und den Versandstatus. Meldet die App eine unklare Annahme durch den Server, " +
                    "prüfe die Zustellung vor einem erneuten Sendeversuch."),
                new("Gesendete Beispielmail im Postausgang", "", "postausgang.png")
            ]),
            new(HelpTopic.FirstContactMail, "Erstkontakt Mail",
            [
                new("Vorschau prüfen und auswählen",
                    "Öffne Erstkontakt Mail im Dashboard. Markiere die zu versendenden Aufgaben in der Liste. " +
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
                    "Die Kachel Termin wahrnehmen zählt fällige Termine und zeigt Termine der nächsten sieben Tage als roten Zusatz, etwa 0 +2 Termine. " +
                    "Heutige Termine zählen zur ersten Zahl. Wähle im Aufgabenfenster links einen Termin. Dort findest du Datum, Resttage, Kontakt und Adresse. " +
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
            new(HelpTopic.Postal, "Postversand prüfen",
            [
                new("Postversand bestätigen",
                    "Wähle in der Unterlagen-Aufgabe Per Post senden. Prüfe die Empfängeradresse, die Dateiliste und die Anzahl der Kalendertage. " +
                    "Die Voreinstellung sind zwei Tage. Postalisch versendet schließt die Unterlagen-Aufgabe ab und legt Postversand prüfen zum gewählten Datum an. " +
                    "Bis zur Fälligkeit steht sie auf der Dashboard-Kachel unter geplant."),
                new("Kalendereintrag und Checkliste per Mail erhalten",
                    "Aktiviere im Postdialog bei Bedarf Kalenderexport mit Checkliste. Mit Postalisch versendet sendet die App eine .ics-Datei " +
                    "und die HTML-Checkliste an deine Kalenderadresse und legt Postversand prüfen an. Mit Schließen verwirfst du die Auswahl im Postdialog. " +
                    "Öffne die HTML-Datei im Browser, um die Punkte abzuhaken. Den Brief verschickst du selbst."),
                new("Fällige Erinnerung abschließen",
                    "Öffne Postversand prüfen im Dashboard. Vergleiche Adresse und Checkliste mit deinem Postversand. Klicke auf Erledigt, sobald du die Erinnerung abgearbeitet hast.")
            ]),
            new(HelpTopic.AwaitMail, "Auf Mailantwort warten",
            [
                new("Anlass der Rückfrage nachlesen",
                    "Öffne Auf Mailantwort warten im Dashboard und wähle die Praxis. Unter der Liste steht, welche Rückmeldung noch aussteht."),
                new("Eingang erfassen",
                    "Eine zugeordnete Praxisantwort kann die Warteaufgabe beim Mailabruf schließen. Wenn du den Eingang selbst erfasst, wähle die Aufgabe und klicke auf Antwort erhalten. " +
                    "Die eingegangene Mail findest du im Posteingang und nach der Zuordnung auch im Mailverlauf der Praxis.")
            ]),
            new(HelpTopic.AwaitCallback, "Auf Rückruf warten",
            [
                new("Frist und Gesprächsanlass prüfen",
                    "Öffne Auf Rückruf warten. Die Liste zeigt, seit wann du auf den Rückruf wartest und wann die Frist endet. Wähle die Praxis, um den bisherigen Anlass nachzulesen."),
                new("Eingegangenen Rückruf erfassen",
                    "Wenn ein Rückruf eingeht, wähle links die Aufgabe und halte rechts den Gesprächsverlauf fest. Die Notiz wird automatisch gespeichert. " +
                    "Wähle die passenden Gesprächsausgänge und klicke auf Rückruf erfassen. Der Rückruf erscheint im Kontaktverlauf der Praxis."),
                new("Wenn der Rückruf ausbleibt",
                    "Nach Ablauf der Frist wird aus der Warteaufgabe ein fälliger telefonischer Rückruf. Die Gesprächsnotiz und der Leitfaden enthalten den Anlass. " +
                    "Die Standardfrist beträgt 14 Tage. Du kannst sie unter Einstellungen → Ablauf → Auf Rückruf warten (Tage) ändern.")
            ]),
            new(HelpTopic.Review, "Antwort prüfen",
            [
                new("Die Originalnachricht lesen",
                    "Öffne Antwort / Rückfrage im Dashboard. Vergleiche die erkannte Aufgabe mit der Originalmail im Kontaktverlauf und prüfe, ob die Praxis einen Termin, Unterlagen oder eine Rückmeldung erwartet."),
                new("Den passenden Arbeitsweg wählen",
                    "Wähle im Aufgabenfenster die passende Aktion, etwa Rückfrage, Terminvorschläge oder Telefonischer Rückruf. Prüfe dabei die übrigen offenen Aufgaben derselben Praxis. " +
                    "Bei einer Antwort per Mail kannst du den Entwurf vor dem Senden ergänzen.")
            ]),
            new(HelpTopic.AnswerQuestion, "Rückfrage beantworten",
            [
                new("Antwort vorbereiten",
                    "Öffne Antwort / Rückfrage und lies die Frage im Kontaktverlauf. Über Rückfrage ergänzt du eigenen Text im Antwortentwurf. " +
                    "Für Terminvorschläge wählst du Datum und Tageshälfte und fügst sie mit + hinzu. Wenn du Unterlagen separat nachreichen willst, wähle Unterlagen gefordert."),
                new("Entwurf prüfen und senden",
                    "Prüfe den Antworttext und die Empfängeradresse. Klicke auf Senden, sobald die Mail fertig ist. Mit Zurücksetzen verwirfst du die vorbereitete Auswahl vor dem Versand.")
            ]),
            new(HelpTopic.PhoneCallback, "Telefonischer Rückruf",
            [
                new("Telefonnummer und Anlass prüfen",
                    "Öffne Telefonischer Rückruf und prüfe links die Telefonnummer, den Anlass und die Hinweise im Kontaktverlauf."),
                new("Rückruf vorbereiten und abschließen",
                    "Wähle die Themen für dein Telefonat und öffne Leitfaden anzeigen. Dort stehen der Leitfaden, die Telefonnummern und deine Gesprächsnotiz. " +
                    "Die Notiz wird automatisch gespeichert. Wähle unten den Gesprächsausgang und klicke auf Ergebnis speichern. " +
                    "Beim Termin wählst du das Datum im Kalender und tippst die Uhrzeit ein. Bei der Warteliste kannst du eine Wartezeit in Tagen, Wochen oder Monaten angeben. " +
                    "Bei 0 gilt die Standardfrist für die nächste Nachfrage. Termin, Unterlagen, Warteliste und ausstehende Rückmeldung kannst du kombinieren.")
            ]),
            new(HelpTopic.Research, "Kontaktweg prüfen",
            [
                new("Kontaktmöglichkeit ermitteln",
                    "Öffne Recherche im Dashboard, wenn unklar ist, wie du die Praxis erreichen kannst. Prüfe auf der Website, ob die Praxis Anfragen per Mail, Telefon oder über einen anderen Weg entgegennimmt."),
                new("Verifizierte Kontaktdaten übernehmen",
                    "Trage bestätigte Angaben in den Praxisdetails ein. Prüfe anschließend im Dashboard, welche Aufgabe als Nächstes ansteht.")
            ]),
            new(HelpTopic.ResearchContactData, "Kontaktdaten recherchieren",
            [
                new("Fehlende oder ungültige Daten prüfen",
                    "Öffne Recherche und prüfe, welche Angabe fehlt oder korrigiert werden muss. Vergleiche Mailadresse, Telefonnummer und Öffnungszeiten mit der Website der Praxis oder dem Eintrag bei 116117."),
                new("Gefundene Angaben speichern",
                    "Öffne die Praxis unter Rohdaten und trage die bestätigten Angaben in den Praxisdetails ein. Über Dateien der Praxis findest du im Recherchefenster gespeicherte Anhänge mit weiteren Kontakthinweisen.")
            ]),
            new(HelpTopic.MailFollowUp, "Mail-Nachfassen",
            [
                new("Grund und Termin prüfen",
                    "In Mail-Nachfassen stehen Nachfragen nach einer ausgebliebenen Antwort, Wartelisten-Nachfragen und erneute Kontaktaufnahmen. " +
                    "Geplante Einträge sind grau. Datum und Grund bleiben sichtbar. Ein Klick zeigt rechts die Mailvorschau und die ausführliche Begründung."),
                new("Fällige Mails auswählen",
                    "Prüfe Vorschau und Empfängeradresse. Über Mails senden verschickst du die markierten fälligen Mails. Mit Abgewählte pausieren setzt du abgewählte fällige Aufgaben zurück. " +
                    "Geplante Einträge werden erst bei Fälligkeit zur Bearbeitung freigegeben.")
            ]),
            new(HelpTopic.FollowUpNoResponse, "Nachfrage bei keiner Antwort",
            [
                new("Ausstehende Antwort prüfen",
                    "Öffne Mail-Nachfassen und wähle den Grund Keine Antwort. Prüfe im Mailverlauf, ob inzwischen eine Antwort eingegangen ist. " +
                    "Bei einer fälligen Nachfrage kannst du nach Prüfung des Texts die markierte Mail senden."),
                new("Frist für die nächste Nachfrage",
                    "Nach dem Versand erhält die Aufgabe einen neuen Nachfasstag. Die Frist stellst du unter Einstellungen → Ablauf → Nachfrage ohne Antwort nach Tagen ein.")
            ]),
            new(HelpTopic.FollowUpWaitingList, "Warteliste nachfragen",
            [
                new("Status auf der Warteliste erfragen",
                    "Öffne Mail-Nachfassen und wähle den Grund Warteliste. Prüfe das Datum und die zuletzt vereinbarte Wartezeit. " +
                    "Wenn die Nachfrage fällig ist, prüfe die Vorschau und sende sie über Mails senden."),
                new("Frist und Vorlage ändern",
                    "Die Frist für die nächste Wartelisten-Nachfrage steht unter Einstellungen → Ablauf. Die Standardmail änderst du unter Einstellungen → Mailvorlagen.")
            ]),
            new(HelpTopic.Recontact, "Erneut Kontakt aufnehmen",
            [
                new("Vereinbarten Termin für die erneute Anfrage prüfen",
                    "Unter Mail-Nachfassen steht diese Aufgabe mit dem Grund Erneute Anfrage. Lies den Anlass und die letzte Rückmeldung der Praxis. " +
                    "Prüfe bei Fälligkeit, ob du weiterhin ein Erstgespräch suchst, und sende die vorbereitete Anfrage bei Bedarf."),
                new("Auf die Antwort warten",
                    "Nach dem Versand kann die App die Wiedervorlage als Nachfrage bei keiner Antwort weiterführen. Den nächsten Termin siehst du unter Mail-Nachfassen.")
            ]),
            new(HelpTopic.CalendarExport, "Kalenderexport",
            [
                new("Bestätigten Termin in den Kalender übernehmen",
                    "Öffne die Kalenderexport-Aufgabe im Terminfenster. Prüfe den Termin, aktiviere Kalenderexport und klicke auf Senden. " +
                    "Die Zieladresse für die Kalenderdatei steht unter Einstellungen → Mail → Kalenderexport an."),
                new("Eintrag im Kalender öffnen",
                    "Öffne die .ics-Datei im Zielpostfach, um den Eintrag zu übernehmen. Bei bestätigten Terminen kannst du unter Termin wahrnehmen auch separat die Checkliste mit Kalendereintrag senden.")
            ]),
            new(HelpTopic.FeedbackAndVersions, "Feedback und Programmversionen",
            [
                new("Feedback und Kontakt",
                    "Öffne oben Feedback & Kontakt, gib deine Nachricht ein und klicke auf Nachricht senden. Die App versendet dein Feedback über das unter Einstellungen → Mail eingerichtete Konto an den Projektkontakt."),
                new("Installierte Version und Versionshinweise",
                    "Öffne Version & Historie, um deine installierte Version zu sehen. Wähle links eine veröffentlichte Version. Rechts stehen ihre Versionshinweise aus dem eingestellten GitHub-Kanal."),
                new("Nach Updates suchen",
                    "Nach Updates suchen prüft den unter Einstellungen → Debug gewählten Update-Kanal. Die App zeigt verfügbare Updates an. Die Installation eines neuen Releases startet erst nach deiner Bestätigung.")
            ]),
            new(HelpTopic.Data, "Daten und Debug",
            [
                new("Lokale Daten und Mailauswertung",
                    "Der TherapieTerminPlaner speichert Praxisdaten, Aufgaben, Notizen, Mailverläufe und Dateien lokal auf deinem Rechner. " +
                    "Die automatische Mailauswertung erfolgt lokal anhand von Regeln und Stichwörtern. Die App nutzt dafür keine KI und sendet Mailinhalte, Anhänge oder Praxisdaten zur Auswertung an keinen externen Dienst. " +
                    "Die App sendet keine Nutzungsstatistiken."),
                new("Wann die App eine Internetverbindung nutzt",
                    "Für den Mailabruf und Versand verbindet sich die App mit deinem eingerichteten Mailanbieter. Verschickte Nachrichten und deren ausgewählte Anhänge gehen an die jeweiligen Empfänger. Das gilt auch für Feedback und Kalenderexporte. " +
                    "Die Online-Suche übermittelt die nötigen Suchangaben an die ausgewählten Suchdienste und lädt Kartendaten. Updates und die Versionshistorie rufen Veröffentlichungen bei GitHub ab."),
                new("Den lokalen Speicherordner öffnen",
                    "Gib im Windows-Explorer %APPDATA%\\TherapieTerminPlaner ein. Dort liegen Einstellungen, SQLite-Datenbank, Mailverläufe und gespeicherte Praxisdateien. " +
                    "Die Originalmails im Serverpostfach kannst du weiter über Posteingang abrufen."),
                new("Mail-Debug und Datenreset",
                    "Unter Einstellungen → Debug kannst du die Diagnosefenster aktivieren. Lokale Arbeitsdaten zurücksetzen entfernt nach Bestätigung Aufgaben, " +
                    "Praxisdaten, lokale Mailverläufe und Anhänge. Einstellungen und Vorlagen bleiben erhalten. Servermails bleiben im Postfach. " +
                    "Der Import überspringt nach einem Reset Nachrichten, die vor dem Reset eingegangen sind."),
                new("Schaltfläche Liste leeren einblenden",
                    "Aktiviere unter Einstellungen → Debug die Option „Liste leeren“ im Aufgaben-Tab anzeigen und speichere. " +
                    "Die Schaltfläche erscheint im Tab Aufgaben und löscht nach Bestätigung alle Aufgaben. Standardmäßig ist sie ausgeblendet.")
            ])
        ];
    }
}
