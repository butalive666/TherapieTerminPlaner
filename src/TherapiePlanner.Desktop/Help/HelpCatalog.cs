namespace TherapiePlanner
{
    internal enum HelpTopic
    {
        Overview, QuickStart, Design, MailSettings, Search, Practices, Mail, FirstContactMail, FirstContactPhone,
        AppointmentConfirmation, AppointmentAttendance, Documents, Postal, AwaitMail, AwaitCallback, Review,
        AnswerQuestion, PhoneCallback, Research, ResearchContactData, MailFollowUp, FollowUpNoResponse, FollowUpWaitingList,
        Recontact, CalendarExport, Inbox, Outbox, HelpMenu, Feedback, Versions, Updates, WorkflowSettings, Templates, Data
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
            "Im lokalen Mailprogramm kannst du ein dort eingerichtetes Konto zum Versand verwenden. Für den Abruf in der App brauchst du weiterhin ein passend eingerichtetes IMAP-Postfach.";

        internal static readonly HelpSection[] FirstStart =
        [
            new("Entwicklungsversion und Praxispostfach",
                "Therapie Planner befindet sich noch in der Entwicklung. Funktionen und Abläufe können sich ändern. " +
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
            new("Die erste Aufgabe bearbeiten",
                "Öffne im Dashboard die Kachel Nächste Aufgabe oder die passende Aufgabenart. Prüfe links die Praxisdaten und wähle den nächsten Schritt. " +
                "Im Tab Aufgaben öffnest du jeden Vorgang per Doppelklick. F1 zeigt die passende Anleitung."),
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
                    "Die Schaltfläche Hilfe befindet sich in der Hauptleiste. Ein Doppelklick im Tab Aufgaben öffnet den gewählten Vorgang. F1 öffnet die Hilfe am passenden Kapitel, wenn du beispielsweise " +
                    "eine Terminbestätigung, eine Unterlagenaufgabe oder die Mail-Einstellungen geöffnet hast."),
                new("Dashboard", "", "dashboard.png")
            ]),
            new(HelpTopic.QuickStart, "Erste Schritte", FirstStart),
            new(HelpTopic.Design, "Bedienung und Darstellung",
            [
                new("Menüs",
                    "Unter der Kopfleiste liegen drei Menüs. Therapie Planung enthält Online-Suche, Rohdaten, Posteingang und Postausgang. " +
                    "Einstellungen enthält die Einstellungen, Nach Updates suchen und Version & Historie. Hilfe enthält die Hilfe zum aktuellen Bereich (F1), Feedback & Kontakt, den Disclaimer und Über. " +
                    "Über zeigt Logo, Programmname, Version und den Link zum Open-Source-Projekt."),
                new("Die Menüs", "", "menue.png"),
                new("Kopfleiste",
                    "Die Kopfleiste zeigt Logo und Programmnamen. " +
                    "Du kannst das Fenster an der Kopfleiste verschieben. Ein Doppelklick maximiert es oder stellt es wieder her. " +
                    "Unter Windows liegen rechts die Knöpfe zum Minimieren, Maximieren und Schließen. Unter macOS bleiben die gewohnten Fensterknöpfe links."),
                new("Disclaimer",
                    "Im Menü Hilfe findest du den Hinweis zur Therapiesuche, Informationen zum Datenschutz und den Dank an Mitwirkende."),
                new("Programmupdates",
                    "Öffne Einstellungen → Nach Updates suchen. Wenn eine neuere Version für deine Installation verfügbar ist, siehst du die Versionshinweise und das passende Paket. " +
                    "Wähle Update installieren, um das Paket zu laden und die Installation vorzubereiten."),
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
                    "Du prüfst sie dort, klickst auf Senden und bestätigst danach in der App, dass sie abgeschickt wurde. Kurze neue Nachrichten ohne Anhang öffnen sich als neue Nachricht, " +
                    "Mails mit Anhang und Antworten mit Nachrichtenbezug als Entwurf (.eml). Falls dein Mailprogramm den Entwurf nur anzeigt, wähle dort Als neu bearbeiten. " +
                    "In diesem Modus sendet die App nie automatisch. Antworten ruft sie nur ab, wenn du IMAP ausfüllst."),
                new("Postfach und beide Server",
                    "Öffne Einstellungen → Mail. Wähle einen Anbieter (GMX, WEB.DE, T-Online, Gmail, Posteo oder Strato) oder Benutzerdefiniert. Bei einem Anbieter trägt die App die Serverdaten selbst ein. Trage Anzeigename, Absenderadresse, Benutzername und Passwort ein. " +
                    "Der Benutzername entspricht häufig der E-Mail-Adresse. Übernimm IMAP- und SMTP-Server, Port und Verschlüsselung aus der Anleitung deines Anbieters. " +
                    "Falls der Anbieter ein App-Passwort vorsieht, verwende es für die Anmeldung (bei Gmail Pflicht). " +
                    "Das Passwort wird verschlüsselt gespeichert: unter Windows mit dem Windows-Datenschutz (DPAPI) für dein Benutzerkonto, unter macOS und Linux mit AES-256, " +
                    "dessen Schlüssel im Schlüsselbund des Systems liegt. Verbindungen ohne SSL/TLS lässt die App nur zu einem Server auf diesem Rechner zu."),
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
                    "Aktiviere mindestens eine Quelle und klicke auf Suche starten. PLZ / Ort und Quellen sind Pflichtangaben (*). " +
                    "116117 und OpenStreetMap / Overpass sind voreingestellt und suchen automatisch. Internetsuche und Klinikquellen sind vorbereitet und liefern noch keine Treffer."),
                new("116117-Suche",
                    "Die App öffnet die Arztsuche von 116117 unsichtbar in Microsoft Edge oder Google Chrome und liest die Treffer aus. " +
                    "Ist keiner der beiden installiert, lädt sie beim ersten Mal einmalig Chromium herunter. Klappt die Suche nicht, erscheint eine Meldung. " +
                    "Details stehen dann im Ordner Logs (siehe Daten und Debug) in der Datei 116117-<Datum>.log." +
                    " Ein Fortschrittsbalken zeigt, welche Ergebnisseite gerade gelesen wird. Die App liest die sichtbaren Trefferkarten und blättert selbst weiter, " +
                    "bis keine neuen Treffer mehr kommen. Im Debugmodus speichert „Seite zur Analyse speichern“ die aktuelle Seite im Ordner Logs."),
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
                new("Praxisdetails öffnen",
                    "Öffne eine Praxis in den Rohdaten per Doppelklick. Neben den Kontaktdaten kannst du Status, Wiedervorlage und Notizen bearbeiten. " +
                    "Darunter findest du offene Aufgaben, den Mailverlauf und die empfangenen, gesendeten oder lokal abgelegten Dokumente."),
                new("Empfangene Dateien ansehen",
                    "In den Aufgabenfenstern mit linker Kontaktkachel öffnet Dateien der Praxis die gespeicherten Anhänge dieser Praxis. " +
                    "Name und Größe stehen in der Liste. Ein Doppelklick öffnet das Dokument oder Bild mit der Standardanwendung deines Systems. " +
                    "Identische Anhänge werden anhand ihres Inhalts erkannt. Die Ansicht dient zum Nachlesen und Öffnen."),
                new("Rohdaten", "", "rohdaten.png"),
                new("Praxisdetails mit fiktiven Daten", "", "praxisdetails.png")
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
            new(HelpTopic.FirstContactMail, "Erstkontakt per Mail",
            [
                new("Vorschau prüfen und auswählen",
                    "Öffne Erstkontakt Mail im Dashboard. Markiere die zu versendenden Aufgaben in der Liste. " +
                    "Wähle eine Zeile, um rechts den Empfänger und den vorgeschlagenen Mailtext zu prüfen. Vorlagen bearbeitest du unter Einstellungen → Mailvorlagen."),
                new("Senden oder auf später setzen",
                    "Mails senden zeigt die Anzahl der markierten Aufgaben. Bestätige erst nach der Prüfung. Die App hält den eingestellten Abstand zwischen Mails ein " +
                    "und protokolliert gesendete Nachrichten. Aufgaben, die du später bearbeiten willst, kannst du über die Pausenfunktion zurückstellen."),
                new("Versandvorschau und Aufgabenauswahl", "", "erstkontakt-mail.png")
            ]),
            new(HelpTopic.FirstContactPhone, "Erstkontakt per Telefon",
            [
                new("Anrufen und Gespräch festhalten",
                    "Öffne Erstkontakt Telefon. Links stehen Telefonnummer und Kontaktdaten. Über Leitfaden anzeigen kannst du Fragen zum Gespräch einblenden. " +
                    "Trage den Gesprächsverlauf oder zugesagte nächste Schritte in die Gesprächsnotiz ein."),
                new("Ergebnis speichern",
                    "Wähle das passende Ergebnis, beispielsweise Nicht erreicht, Rückruf vereinbart, Termin erhalten oder Unterlagen erforderlich. " +
                    "Ergänze die eingeblendeten Angaben und klicke auf Ergebnis speichern. Je nach Ergebnis kann die App eine neue Kontaktaufgabe, " +
                    "eine Wiedervorlage oder eine Unterlagenaufgabe anlegen."),
                new("Gesprächsergebnis im Erstkontakt", "", "erstkontakt-telefon.png")
            ]),
            new(HelpTopic.AppointmentConfirmation, "Termin / Bestätigung",
            [
                new("Termin und Bestätigungsweg prüfen",
                    "Öffne Termin / Bestätigung und vergleiche den vorgeschlagenen Termin mit der Originalmail im Kontaktverlauf. " +
                    "Die App übernimmt einen erkannten Telefonhinweis und verwendet sonst Mail. Du kannst den Weg im Aufgabenfenster ändern."),
                new("Per Mail zusagen",
                    "Klicke auf Datum geprüft. Wenn Unterlagen verlangt werden, wähle Unterlagen zusammenstellen oder Keine Unterlagen vorhanden. " +
                    "Im Auswahlfenster kannst du mehrere Dateien hinzufügen, öffnen und einzeln entfernen. Prüfe anschließend die Antwortmail. Im selben Textfeld steht am Ende die zitierte Originalnachricht. " +
                    "Kalenderexport ist optional und wird zusammen mit der Bestätigung erst durch Senden ausgelöst."),
                new("Verschieben, rückfragen oder absagen",
                    "Für eine Verschiebung wählst du Datum und Tageshälfte und fügst den Vorschlag mit + hinzu. " +
                    "Bei einer Rückfrage ergänzt du deinen eigenen Text im Antwortfeld. Für eine Absage prüfst du den vorbereiteten Absagetext. " +
                    "Diese drei Antwortwege brauchen keine Datumsfreigabe. Zurücksetzen verwirft die vorbereitete Auswahl vor dem Versand."),
                new("Telefonisch klären",
                    "Wähle Bestätigen, Absage, Terminverschiebung oder Rückfrage. Für eine Verschiebung gehört mindestens ein Ausweichtermin in die Liste. " +
                    "Das Seitenfenster zeigt die Telefonnummer, den Gesprächsleitfaden und die automatisch gespeicherte Gesprächsnotiz. " +
                    "Mit Erledigt schließt du die Bearbeitung ab. Bei einer Bestätigung kannst du zusätzlich den Kalenderexport wählen."),
                new("Aufgabenfenster zur Terminbestätigung", "", "termin-bestaetigen.png")
            ]),
            new(HelpTopic.AppointmentAttendance, "Termin wahrnehmen",
            [
                new("Anstehenden Termin auswählen",
                    "Die Kachel Termin wahrnehmen zeigt bestätigte Termine. Wähle links einen Termin. Dort findest du Datum, Resttage, Kontakt und Adresse. " +
                    "Rechts steht die jeweilige Checkliste für die Vorbereitung."),
                new("Vorbereitung abhaken und mitnehmen",
                    "Wähle Präsenz oder Online und ergänze eigene Fragen, Unterlagen, Anfahrt oder Meeting-Link. Die App speichert die Checkliste zum Termin. " +
                    "Mit Checkliste senden erhältst du den aktuellen Stand zusammen mit einem Kalendereintrag an die Adresse für Kalenderexporte."),
                new("Termin und Vorbereitung", "", "termin-wahrnehmen.png")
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
                    "Per Post senden führt zur Posterinnerung. Mit Zurücksetzen kannst du die Auswahl vor dem Versand verwerfen."),
                new("Unterlagen und Versandoptionen", "", "unterlagen.png")
            ]),
            new(HelpTopic.Postal, "Postversand und Erinnerung",
            [
                new("Posterinnerung vorbereiten",
                    "Wähle in der Unterlagen-Aufgabe Per Post senden. Prüfe die Empfängeradresse, die Dateiliste und die Anzahl der Kalendertage. " +
                    "Die Voreinstellung sind zwei Tage. Bestätige den Postversand, um die Aufgabe Postversand prüfen anzulegen. Öffne am gewählten Datum diese Kachel und schließe die geprüfte Erinnerung mit Erledigt ab."),
                new("Checkliste und Folgeaufgabe nutzen",
                    "Aktiviere bei Bedarf den Kalenderexport, um eine .ics-Datei und die HTML-Checkliste an deine Kalenderadresse zu senden. " +
                    "Packe und verschicke den Brief selbst. Die Aufgabe Postversand prüfen erinnert dich am gewählten Datum daran, den Versand zu kontrollieren."),
                new("Wiedervorlage zum Postversand", "", "postversand-pruefen.png")
            ]),
            new(HelpTopic.AwaitMail, "Auf Mailantwort warten",
            [
                new("Anlass der Rückfrage nachlesen",
                    "Öffne Auf Mailantwort warten im Dashboard und wähle die Praxis. Unter der Liste steht, welche Rückmeldung noch aussteht."),
                new("Eingang erfassen",
                    "Eine zugeordnete Praxisantwort kann die Warteaufgabe beim Mailabruf schließen. Wenn du den Eingang selbst erfasst, wähle die Aufgabe und klicke auf Antwort erhalten. " +
                    "Die eingegangene Mail findest du im Posteingang und nach der Zuordnung auch im Mailverlauf der Praxis."),
                new("Wartende Mailantworten", "", "mailantwort-warten.png")
            ]),
            new(HelpTopic.AwaitCallback, "Auf Rückruf warten",
            [
                new("Frist und Gesprächsanlass prüfen",
                    "Öffne Auf Rückruf warten. Die Liste zeigt, seit wann du auf den Rückruf wartest und wann die Frist endet. Wähle die Praxis, um den bisherigen Anlass nachzulesen."),
                new("Eingegangenen Rückruf erfassen",
                    "Wenn ein Rückruf eingeht, wähle links die Aufgabe und halte rechts den Gesprächsverlauf fest. Die Notiz wird automatisch gespeichert. " +
                    "Wähle die passenden Gesprächsausgänge und klicke auf Ergebnis speichern. Der Rückruf erscheint im Kontaktverlauf der Praxis."),
                new("Wenn der Rückruf ausbleibt",
                    "Nach Ablauf der Frist wird aus der Warteaufgabe ein fälliger telefonischer Rückruf. Die Gesprächsnotiz und der Leitfaden enthalten den Anlass. " +
                    "Die Standardfrist beträgt 14 Tage. Du kannst sie unter Einstellungen → Ablauf → Auf Rückruf warten (Tage) ändern."),
                new("Rückruffrist und Gesprächsnotiz", "", "rueckruf-warten.png")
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
                    "Prüfe den Antworttext und die Empfängeradresse. Klicke auf Senden, sobald die Mail fertig ist. Mit Zurücksetzen verwirfst du die vorbereitete Auswahl vor dem Versand."),
                new("Antwortentwurf und Aktionskacheln", "", "rueckfrage.png")
            ]),
            new(HelpTopic.PhoneCallback, "Telefonischer Rückruf",
            [
                new("Telefonnummer und Anlass prüfen",
                    "Öffne Telefonischer Rückruf und prüfe links die Telefonnummer, den Anlass und die Hinweise im Kontaktverlauf."),
                new("Rückruf vorbereiten und abschließen",
                    "Wähle die Themen für dein Telefonat und öffne Leitfaden anzeigen. Dort stehen der Leitfaden, die Telefonnummern und deine Gesprächsnotiz. " +
                    "Die Notiz wird automatisch gespeichert. Wähle unten den Gesprächsausgang und klicke auf Ergebnis speichern. " +
                    "Beim Termin wählst du das Datum im Kalender und tippst die Uhrzeit ein. Bei der Warteliste kannst du eine Wartezeit in Tagen, Wochen oder Monaten angeben. " +
                    "Bei 0 gilt die Standardfrist für die nächste Nachfrage. Termin, Unterlagen, Warteliste und ausstehende Rückmeldung kannst du kombinieren."),
                new("Vorbereitung des Rückrufleitfadens", "", "telefonischer-rueckruf.png")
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
                    "Öffne die Praxis unter Rohdaten und trage die bestätigten Angaben in den Praxisdetails ein. Über Dateien der Praxis findest du im Recherchefenster gespeicherte Anhänge mit weiteren Kontakthinweisen."),
                new("Kontaktdaten in der Rechercheaufgabe", "", "kontakt-recherche.png")
            ]),
            new(HelpTopic.MailFollowUp, "Mail-Nachfassen",
            [
                new("Grund und Termin prüfen",
                    "In Mail-Nachfassen stehen Nachfragen nach einer ausgebliebenen Antwort, Wartelisten-Nachfragen und erneute Kontaktaufnahmen. " +
                    "Geplante Einträge sind grau. Datum und Grund bleiben sichtbar. Ein Klick zeigt rechts die Mailvorschau und die ausführliche Begründung."),
                new("Fällige Mails auswählen",
                    "Prüfe Vorschau und Empfängeradresse. Über Mails senden verschickst du die markierten fälligen Mails. Mit Abgewählte pausieren setzt du abgewählte fällige Aufgaben zurück. " +
                    "Geplante Einträge werden erst bei Fälligkeit zur Bearbeitung freigegeben."),
                new("Fälligkeit und Vorschau beim Nachfassen", "", "mail-nachfassen.png")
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
            new(HelpTopic.Inbox, "Posteingang",
            [
                new("Nachrichten abrufen", "Öffne Posteingang und nutze Abrufen. Wähle eine Nachricht für die Vorschau. Die lokale Auswertung kann Antworten einer Praxis zuordnen und daraus Aufgaben anlegen."),
                new("Nachricht bearbeiten", "Nutze die Filter und markiere Nachrichten bei Bedarf als gelesen oder ungelesen. Über Antworten öffnest du den Entwurf zur gewählten Nachricht. Prüfe Adresse, Betreff, Text und Anhänge vor dem Übernehmen."),
                new("Zuordnung prüfen", "Vergleiche bei einer erwarteten Rückmeldung die Nachricht mit dem Mailverlauf der Praxis und der Aufgabe im Dashboard. Eine zugeordnete Antwort kann eine Mail-Warteaufgabe abschließen.")
            ]),
            new(HelpTopic.Outbox, "Postausgang",
            [
                new("Geplante Antworten prüfen", "Im Postausgang siehst du vorbereitete Mails. Prüfe Empfänger und Status. Mit Markierte Mails senden startest du den Versand der ausgewählten Einträge."),
                new("Versandart beachten", "Beim eigenen Postfach können vorbereitete Antworten automatisch gesendet werden. Beim lokalen Mailprogramm öffnest du die Nachrichten einzeln und bestätigst in der App, ob du sie abgeschickt hast."),
                new("Gesendet und Fehler", "Unter Gesendet findest du die gespeicherten Nachrichten. Bei unklarer Zustellung prüfe zuerst das Zielpostfach oder den Versandverlauf. Wiederhole einen Versand erst, wenn feststeht, dass die Nachricht fehlt.")
            ]),
            new(HelpTopic.Templates, "Einstellungen – Mailvorlagen",
            [
                new("Vorlage auswählen", "Öffne Einstellungen → Mailvorlagen und wähle Erstkontakt, Warteliste, Keine Antwort oder Terminbestätigung. Bearbeite Betreff und Nachrichtentext und speichere die Einstellungen."),
                new("Platzhalter verwenden", "Platzhalter wie {PraxisName} und {Ort} werden für die jeweilige Praxis eingesetzt. Belasse die geschweiften Klammern um den Namen. Öffne anschließend die zugehörige Aufgabe und überprüfe die fertige Vorschau.")
            ]),
            new(HelpTopic.HelpMenu, "Hilfe und F1",
            [
                new("Kapitel wechseln", "Über Hilfe in der Hauptleiste öffnest du das Kapitel zum aktiven Bereich. Wähle links ein Kapitel aus, um ein anderes Thema zu lesen."),
                new("Hilfe zur ausgewählten Aufgabe", "Drücke F1 in einem Aufgabenfenster. Bei Fenstern mit mehreren Aufgabentypen bestimmt die ausgewählte Aufgabe das Kapitel. Unter Erste Schritte kannst du die Kurzhilfe jederzeit wieder lesen."),
                new("Screenshots lesen", "Die Abbildungen zeigen Beispieldaten. Wähle Screenshot vergrößern für die größere Ansicht."),
                new("Kurzhilfe beim ersten Start", "", "kurzhilfe.png")
            ]),
            new(HelpTopic.Feedback, "Feedback & Kontakt",
            [
                new("Nachricht verfassen", "Öffne Feedback & Kontakt, beschreibe den Ablauf und nenne bei Rückfragen die Programmversion sowie dein Betriebssystem. Verwende für Beispiele fiktive Praxis- und Kontaktdaten."),
                new("Nachricht senden", "Über Nachricht senden wird die in den Mail-Einstellungen gewählte Versandart verwendet. Beim lokalen Mailprogramm öffnest und sendest du die Nachricht dort und bestätigst den Versand anschließend im Planer.")
            ]),
            new(HelpTopic.Versions, "Version & Historie",
            [
                new("Installierten Stand ablesen", "Der Dialog zeigt oben die Version des gestarteten Programms. Wähle links eine Version, um die mitgelieferten Änderungen rechts zu lesen."),
                new("Neuere Version suchen", "Öffne Einstellungen → Nach Updates suchen, um die Versionshinweise eines verfügbaren GitHub-Updates und das passende Paket zu sehen."),
                new("Installierte Version und Versionshinweise", "", "versionshistorie.png"),
                new("Über Therapie Planner", "Hilfe → Über zeigt Version und Projektlink.", "ueber.png")
            ]),
            new(HelpTopic.Updates, "Nach Updates suchen",
            [
                new("Version und Paket vergleichen", "Die Suche vergleicht die laufende Version mit veröffentlichten v2-Releases. Das Angebot zeigt das passende Paket für Betriebssystem, Architektur und Installationsart. Über Später kannst du zur Arbeit zurückkehren."),
                new("Update installieren", "Bestätige mit Update installieren. Die App lädt das Paket und prüft seine SHA-256-Prüfsumme. Eine installierte Windows-Ausgabe beendet den Planer und öffnet das Setup. Unter macOS öffnet sich die DMG; ersetze anschließend die App im Programme-Ordner. Portable ZIPs und Linux-Archive entpackst du vollständig. Ein .deb installierst du mit der Paketverwaltung, ein AppImage startest du aus dem Downloadordner."),
                new("Wenn die Suche auf ein Problem stößt", "Bei laufendem Mailversand warte mit dem Windows-Setup, bis der Vorgang fertig ist. Meldet ein lokaler Entwicklungsbuild ein fehlendes Repository, prüfe TTP_UPDATE_REPOSITORY. Ein privates Repository benötigt einen GitHub-Token mit Leserechten.")
            ]),
            new(HelpTopic.Data, "Daten und Debug",
            [
                new("Den lokalen Speicherordner öffnen",
                    "Die Daten liegen im Benutzerordner: unter Windows in %APPDATA%\\TherapiePlanner (im Explorer eingeben), unter macOS in " +
                    "~/Library/Application Support/TherapiePlanner und unter Linux in ~/.config/TherapiePlanner. " +
                    "Dort liegen Einstellungen, SQLite-Datenbank, Mailverläufe, gespeicherte Praxisdateien und im Unterordner Logs die Protokolle. " +
                    "Die Originalmails im Serverpostfach kannst du weiter über Posteingang abrufen. " +
                    "Bis Version 2.0.3 hieß der Ordner TherapieTerminPlaner; beim ersten Start einer neueren Version wird er automatisch übernommen."),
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
