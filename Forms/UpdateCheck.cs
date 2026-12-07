namespace TherapieTerminPlaner
{
    internal static class UpdateCheck
    {
        private const string Title = "Programmupdates";
        private static bool _running;

        internal static async Task RunAsync(Control owner, bool privateChannel, Func<UpdateInstallation, bool>? restart,
            Action<string?> setStatus)
        {
            if (_running)
            {
                MessageBox.Show(owner, "Ein Update wird bereits gesucht oder heruntergeladen.", Title,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using CancellationTokenSource cancellation = new(TimeSpan.FromMinutes(10));
            void CancelWhenClosed(object? sender, EventArgs e) => cancellation.Cancel();
            owner.Disposed += CancelWhenClosed;
            _running = true;
            UpdateInstallation? installation = null;
            try
            {
                setStatus("Suche läuft …");
                ReleaseUpdater updater = new(privateChannel);
                AppRelease? release = await updater.CheckAsync(cancellation.Token);
                if (owner.IsDisposed) return;
                if (release == null)
                {
                    MessageBox.Show(owner, "Die installierte Version ist aktuell.", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string notes = release.Notes.Trim();
                if (notes.Length > 1200) notes = notes[..1200] + " …";
                if (notes.Length > 0) notes = "\n\n" + notes;
                if (!ReleaseUpdater.SupportsInstallation || restart == null)
                {
                    MessageBox.Show(owner, $"Version {release.Version} ist verfügbar.{notes}\n\n" +
                        "Für die Installation ist die portable Release-EXE erforderlich.",
                        Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (MessageBox.Show(owner, $"Version {release.Version} ist verfügbar.{notes}\n\n" +
                        "Jetzt herunterladen und installieren? Der Planer wird dafür neu gestartet. Ungespeicherte Eingaben gehen verloren.",
                        Title, MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    return;
                }

                setStatus("Download läuft …");
                installation = await UpdateInstallation.PrepareAsync(updater, release, cancellation.Token);
                if (owner.IsDisposed) return;
                if (!restart(installation))
                {
                    MessageBox.Show(owner, "Der Planer konnte gerade nicht geschlossen werden. Versuche es nach Abschluss laufender Vorgänge erneut.",
                        Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                installation = null;
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or
                InvalidOperationException or BadImageFormatException or System.Text.Json.JsonException or KeyNotFoundException or
                FormatException or OperationCanceledException)
            {
                if (!owner.IsDisposed)
                {
                    string message = error is OperationCanceledException
                        ? "Die Update-Anfrage hat zu lange gedauert."
                        : "Das Update konnte nicht geprüft oder vorbereitet werden.\n\n" + error.Message;
                    MessageBox.Show(owner, message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _running = false;
                installation?.Discard();
                owner.Disposed -= CancelWhenClosed;
                if (!owner.IsDisposed) setStatus(null);
            }
        }
    }
}
