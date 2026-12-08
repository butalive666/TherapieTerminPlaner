using Avalonia;
using Avalonia.Controls;

namespace TherapieTerminPlaner
{
    internal sealed class DisclaimerWindow : TaskWorkWindowBase
    {
        internal DisclaimerWindow() : base("Disclaimer")
        {
            Width = 780;
            Height = 670;
            MinWidth = 460;
            MinHeight = 370;
            CloseButton.IsCancel = true;
            Opened += (_, _) => FitTaskWindowToWorkArea();

            StackPanel sections = new() { Spacing = TaskSectionGap };
            sections.Children.Add(Section("Zur Therapiesuche",
                "Der TherapieTerminPlaner hilft dir, bei der Suche nach einem Therapieplatz den Überblick zu behalten. " +
                "Er unterstützt dich dabei, passende Praxen auszuwählen, Anfragen vorzubereiten und bei Rückmeldungen dranzubleiben. " +
                "Termine vereinbarst du direkt mit der Praxis. Ob ein Termin zustande kommt, hängt unter anderem von ihren freien Kapazitäten ab. " +
                "Eine Termingarantie gibt es daher auch mit dem Planer nicht.\n\n" +
                "Kontaktdaten und Angaben aus der Online-Suche können sich ändern. Prüfe deshalb vor dem Versand Empfänger, Nachricht und Anhänge."));
            sections.Children.Add(Section("Datenschutz",
                "Deine Praxisliste, Aufgaben, Notizen und der gespeicherte Mailverlauf liegen lokal auf deinem Gerät. " +
                "Beim Mailabruf und Versand verbindet sich der Planer mit deinem Mailanbieter oder öffnet dein lokales Mailprogramm. " +
                "Die Online-Suche übermittelt Suchangaben wie Ort oder PLZ an die gewählten Suchdienste. " +
                "Bei der Update-Suche fragt der Planer GitHub nach neuen Versionen ab."));
            sections.Children.Add(Section("Danke",
                "Ein besonderer Dank geht an derrobin154. Er hat den Planer für Windows, macOS und Linux weiterentwickelt, " +
                "die Online-Suche verbessert und die Installationspakete beigesteuert."));

            StackPanel tip = new() { Spacing = 6 };
            tip.Children.Add(Ui.Text("Wenn dir der Planer hilft und du mir ein kleines Trinkgeld dalassen möchtest, freue ich mich auch über 50 Cent."));
            tip.Children.Add(new SelectableTextBlock { Text = "PayPal: butalive666@googlemail.com" });
            sections.Children.Add(CreateTaskCard("Freiwilliges Trinkgeld", Ui.Rgb(79, 119, 196), tip));

            ContentPanel.Children.Add(new ScrollViewer
            {
                Content = sections,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            });
        }

        private static Control Section(string title, string text) =>
            CreateTaskCard(title, Ui.Rgb(79, 119, 196), Ui.Text(text));
    }
}
