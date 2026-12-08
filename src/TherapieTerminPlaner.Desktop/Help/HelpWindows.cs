using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace TherapieTerminPlaner
{
    /// <summary>F1-Hilfe für alle Fenster (Ersatz für den WinForms-IMessageFilter).</summary>
    internal static class HelpNavigation
    {
        public static void Register()
        {
            InputElement.KeyDownEvent.AddClassHandler<Window>((window, e) =>
            {
                if (e.Key != Key.F1 || e.KeyModifiers != KeyModifiers.None || e.Handled) return;
                e.Handled = true;
                if (window is HelpWindow || window.Owner is HelpWindow) return;
                Window owner = window;
                Open(owner, TopicFor(window));
            }, RoutingStrategies.Tunnel);
        }

        internal static void Open(Window owner, HelpTopic topic)
        {
            HelpWindow? help = owner.OwnedWindows.OfType<HelpWindow>().FirstOrDefault();
            if (help != null)
            {
                help.SelectTopic(topic);
                if (help.WindowState == WindowState.Minimized) help.WindowState = WindowState.Normal;
                help.Activate();
                return;
            }

            help = new HelpWindow(topic) { ShowInTaskbar = false };
            help.Show(owner);
        }

        internal static HelpTopic TopicFor(Window window) => window switch
        {
            MainWindow main => main.CurrentHelpTopic,
            TaskWorkWindowBase { CurrentHelpTaskType: { } type } when TopicForTask(type) is { } topic => topic,
            FirstStartHelpWindow => HelpTopic.QuickStart,
            OnlineSearchWindow or OnlineSearchProgressWindow or ElevenSixteenBrowserSearchWindow or KvRegisterAssistantWindow => HelpTopic.Search,
            PracticeEditWindow => HelpTopic.Practices,
            PracticeHistoryMailWindow => HelpTopic.Mail,
            FeedbackContactWindow => HelpTopic.Feedback,
            VersionHistoryWindow => HelpTopic.Versions,
            UpdateWindow => HelpTopic.Updates,
            MailReplyDraftWindow => HelpTopic.Outbox,
            MailDebugWindow => HelpTopic.Data,
            FirstContactMailTaskWindow => HelpTopic.FirstContactMail,
            MailFollowUpTaskWindow => HelpTopic.MailFollowUp,
            FirstContactPhoneTaskWindow => HelpTopic.FirstContactPhone,
            AppointmentConfirmationTaskWindow or AppointmentPhoneQuestionsWindow => HelpTopic.AppointmentConfirmation,
            PhoneGuideWindow { Owner: Window guideOwner } => TopicFor(guideOwner),
            AppointmentAttendanceTaskWindow => HelpTopic.AppointmentAttendance,
            DocumentRequestTaskWindow => HelpTopic.Documents,
            PostalDocumentTaskWindow => HelpTopic.Postal,
            PracticeWaitingTaskWindow => HelpTopic.AwaitMail,
            CallbackWaitingTaskWindow => HelpTopic.AwaitCallback,
            ReplyQuestionTaskWindow => HelpTopic.Review,
            PhoneCallbackTaskWindow => HelpTopic.PhoneCallback,
            ContactResearchTaskWindow => HelpTopic.Research,
            DocumentSelectionWindow { Title: "Per Post senden" } => HelpTopic.Postal,
            DocumentSelectionWindow { Title: "Dateien der Praxis" } => HelpTopic.Practices,
            DocumentSelectionWindow { Owner: Window owner } => TopicFor(owner),
            _ => HelpTopic.Overview
        };

        internal static HelpTopic? TopicForTask(string type) => type switch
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
    }

    internal sealed class HelpWindow : TaskWorkWindowBase
    {
        private readonly ListBox _chapters = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent };
        private readonly HelpArticleView _article = new();

        internal HelpWindow(HelpTopic topic) : base("Hilfe")
        {
            Width = 1170;
            Height = 830;
            MinWidth = 710;
            MinHeight = 480;
            Opened += (_, _) => FitTaskWindowToWorkArea();

            Grid layout = Ui.Grid("*", "290,*");
            Control navigation = CreateTaskCard("Kapitel", HelpArticleView.Accent, _chapters, emphasized: true);
            navigation.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            layout.Add(navigation);
            layout.Add(_article, 0, 1);
            ContentPanel.Children.Add(layout);

            _chapters.ItemsSource = HelpCatalog.Chapters;
            _chapters.SelectionChanged += (_, _) =>
            {
                if (_chapters.SelectedItem is not HelpChapter chapter) return;
                HeaderLabel.Text = chapter.Title;
                _article.ShowSections(chapter.Sections);
            };
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
            SelectTopic(topic);
        }

        internal void SelectTopic(HelpTopic topic)
        {
            int index = Array.FindIndex(HelpCatalog.Chapters, chapter => chapter.Topic == topic);
            _chapters.SelectedIndex = Math.Max(0, index);
        }
    }

    internal sealed class FirstStartHelpWindow : TaskWorkWindowBase
    {
        internal FirstStartHelpWindow(Action acknowledge) : base("Kurzhilfe zum ersten Start")
        {
            HeaderLabel.Text = "Erste Schritte im TherapieTerminPlaner";
            MinWidth = 590;
            MinHeight = 470;
            Width = 770;
            Height = 720;
            CanResize = true;
            Opened += (_, _) => FitTaskWindowToWorkArea();
            HelpArticleView article = new();
            ContentPanel.Children.Add(article);
            article.ShowSections(HelpCatalog.FirstStart);

            CloseButton.Content = "Später lesen";
            Button read = new() { Content = "Ich habe die Kurzhilfe gelesen", Width = 235 };
            read.Click += async (_, _) =>
            {
                try
                {
                    acknowledge();
                    CloseWithResult(DialogResult.Ok);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    await Dialogs.ShowAsync(this, "Die Bestätigung konnte nicht gespeichert werden.\n\n" + error.Message,
                        "Kurzhilfe", DialogIcon.Warning);
                }
            };
            AddBottomActionButton(read);
        }
    }

    internal sealed class HelpArticleView : UserControl
    {
        internal static readonly Color Accent = Color.FromRgb(107, 145, 198);
        private readonly StackPanel _stack = new() { Spacing = Ui.TaskSectionGap };
        private readonly ScrollViewer _scroll;

        internal HelpArticleView()
        {
            _scroll = new ScrollViewer { Content = _stack, Padding = new Thickness(0, 0, 4, 0) };
            Content = _scroll;
        }

        internal void ShowSections(IReadOnlyList<HelpSection> sections)
        {
            _stack.Children.Clear();
            foreach (HelpSection section in sections)
            {
                Bitmap? image = LoadScreenshot(section.Screenshot);
                Control content;
                if (image != null)
                {
                    StackPanel preview = new() { Spacing = 4 };
                    preview.Children.Add(new Image { Source = image, Stretch = Stretch.Uniform, MaxHeight = image.Size.Height, HorizontalAlignment = HorizontalAlignment.Left });
                    Button zoom = new()
                    {
                        Content = "Screenshot vergrößern", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                        Padding = new Thickness(0), Foreground = Ui.LinkBrush,
                        Cursor = new Cursor(StandardCursorType.Hand)
                    };
                    zoom.Click += (_, _) => ShowScreenshot(section.Heading, image);
                    preview.Children.Add(zoom);
                    content = preview;
                }
                else if (section.Text.Length > 0)
                {
                    content = new SelectableTextBlock { Text = section.Text, FontSize = 14, TextWrapping = TextWrapping.Wrap };
                }
                else continue;

                Control card = CreateCard(section.Heading, content);
                _stack.Children.Add(card);
            }
            _scroll.Offset = default;
        }

        private static Control CreateCard(string title, Control content)
        {
            // Wie TaskCard, aber mit automatischer Höhe für den Textfluss.
            StackPanel body = new() { Margin = new Thickness(14, 10, 14, 14), Spacing = 8 };
            body.Children.Add(Ui.Text(title, bold: true));
            body.Children.Add(content);
            return Ui.TaskSurface(Accent, Colors.White, body);
        }

        private static Bitmap? LoadScreenshot(string? fileName)
        {
            if (fileName == null) return null;
            using Stream? stream = typeof(HelpArticleView).Assembly
                .GetManifestResourceStream("TherapieTerminPlaner.Help.Screenshots." + fileName);
            return stream == null ? null : new Bitmap(stream);
        }

        private void ShowScreenshot(string title, Bitmap image)
        {
            Window preview = new()
            {
                Title = title,
                Width = Math.Min(image.Size.Width, 1400),
                Height = Math.Min(image.Size.Height, 900),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Content = new Image { Source = image, Stretch = Stretch.Uniform }
            };
            preview.KeyDown += (_, e) => { if (e.Key == Key.Escape) preview.Close(); };
            if (Dialogs.OwnerOf(this) is { } owner) preview.ShowDialog(owner); else preview.Show();
        }
    }
}
