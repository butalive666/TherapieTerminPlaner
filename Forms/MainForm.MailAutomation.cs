namespace TherapieTerminPlaner
{
    public partial class MainForm
    {
        private readonly System.Windows.Forms.Timer _mailPollTimer = new();
        private readonly System.Windows.Forms.Timer _outboxTimer = new() { Interval = 60_000 };
        private readonly CancellationTokenSource _mailAutomationLifetime = new();
        private bool _automaticMailCheckRunning;
        private bool _resettingLocalData;
        private DateTime _outboxRetryAfter;

        private void InitializeMailAutomation()
        {
            _mailPollTimer.Tick += async (_, _) => await CheckMailAutomaticallyAsync();
            _outboxTimer.Tick += async (_, _) => await SendQueuedMailsAutomaticallyAsync();
            Shown += async (_, _) =>
            {
                ConfigureMailPolling();
                _outboxTimer.Start();
                _ = SendQueuedMailsAutomaticallyAsync();
                if (LoadAppSettings().Workflow?.CheckMailOnStartup == true)
                {
                    await CheckMailAutomaticallyAsync();
                }
            };
            FormClosed += (_, _) =>
            {
                _mailPollTimer.Stop();
                _outboxTimer.Stop();
                _mailAutomationLifetime.Cancel();
            };
            Disposed += DisposeMailAutomation;
        }

        private void DisposeMailAutomation(object? sender, EventArgs e)
        {
            Disposed -= DisposeMailAutomation;
            _mailPollTimer.Dispose();
            _outboxTimer.Dispose();
            _mailAutomationLifetime.Cancel();
            _mailAutomationLifetime.Dispose();
        }

        private void ConfigureMailPolling()
        {
            _mailPollTimer.Stop();
            int minutes = Math.Clamp(LoadAppSettings().Workflow?.MailCheckIntervalMinutes ?? 0, 0, 1440);
            if (minutes > 0)
            {
                _mailPollTimer.Interval = minutes * 60_000;
                _mailPollTimer.Start();
            }
        }

        private async Task CheckMailAutomaticallyAsync()
        {
            if (_resettingLocalData || _automaticMailCheckRunning || IsDisposed) return;
            _automaticMailCheckRunning = true;
            try
            {
                await CheckMailAsync(showNoNewMessage: false);
            }
            finally
            {
                _automaticMailCheckRunning = false;
            }
        }

        private async Task SendQueuedMailsAutomaticallyAsync()
        {
            while (!_resettingLocalData && !_sendingOutbox && !IsDisposed && !_mailAutomationLifetime.IsCancellationRequested &&
                   DateTime.Now >= _outboxRetryAfter)
            {
                List<MailActionItem> batch;
                try
                {
                    batch = CreateQueuedReplyMailActions().Where(action => !action.RequiresManualRetry)
                        .Take(MaxMailsPerSendRun).ToList();
                }
                catch (Exception error)
                {
                    MailDiagnostics.Failure(MailDebugArea.Versand, "Postausgang konnte nicht gelesen werden", error);
                    return;
                }

                if (batch.Count == 0 || !await RunOutboxBatchAsync(batch, interactive: false)) return;
            }
        }

        private async Task<bool> RunOutboxBatchAsync(IReadOnlyList<MailActionItem> batch, bool interactive)
        {
            if (_resettingLocalData || _sendingOutbox || IsDisposed) return false;
            _sendingOutbox = true;
            btnSendDueMails.Enabled = false;
            btnRefreshMailActions.Enabled = false;
            dgvMailActions.Enabled = false;
            try
            {
                MailSettings settings = LoadAppSettings().Mail;
                string password = MailService.GetConfiguredSmtpPassword(settings);
                PrepareMailSendProgress(batch.Count);
                MailSendBatchResult result = await SendSelectedMailActionsAsync(batch, settings, password);
                foreach (MailSendFailure failure in result.Failures)
                {
                    SaveOutboxFailure(batch[failure.ItemIndex], failure.ErrorMessage, failure.CanRetryAutomatically);
                }
                foreach (MailSendFailure failure in result.RecordingFailures)
                {
                    SaveOutboxFailure(batch[failure.ItemIndex],
                        $"Vom SMTP-Server angenommen. Die lokale Speicherung ist fehlgeschlagen. {failure.ErrorMessage}", false);
                }

                RefreshMailActions();
                bool failed = result.FailureCount > 0 || result.RecordingFailures.Count > 0 || result.StoppedEarly;
                int held = _mailActions.Count(action => action.RequiresManualRetry);
                lblMailSendStatus.Text = $"{result.SuccessCount} gesendet. {_mailActions.Count} im Postausgang." +
                    (held > 0 ? $" {held} zur Prüfung." : "");
                if (interactive)
                {
                    MessageBox.Show(this, result.FormatSummary(), "Postausgang", MessageBoxButtons.OK,
                        failed ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                if (failed) _outboxRetryAfter = DateTime.Now.AddMinutes(1);
                return !failed;
            }
            catch (Exception error)
            {
                _outboxRetryAfter = DateTime.Now.AddMinutes(1);
                lblMailSendStatus.Text = $"Versand wartet. {error.Message}";
                MailDiagnostics.Failure(MailDebugArea.Versand, "Postausgang konnte nicht gesendet werden", error);
                if (interactive)
                {
                    MessageBox.Show(this, error.Message, "Postausgang", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return false;
            }
            finally
            {
                _sendingOutbox = false;
                btnSendDueMails.Enabled = _mailActions.Count > 0;
                btnRefreshMailActions.Enabled = true;
                dgvMailActions.Enabled = true;
            }
        }

        private MailHistoryEntry? FindQueuedMail(MailActionItem action)
        {
            return (action.Practice == null ? null : _mailHistoryStore.LoadForPractice(action.Practice)
                       .FirstOrDefault(entry => entry.IsQueuedForSend && entry.Id == action.QueuedHistoryEntryId))
                   ?? _mailHistoryStore.LoadQueuedOutgoingReplies().FirstOrDefault(entry => entry.Id == action.QueuedHistoryEntryId);
        }

        private void MarkQueuedMailAsSending(MailActionItem action)
        {
            MailHistoryEntry entry = FindQueuedMail(action)
                ?? throw new InvalidOperationException("Die Mail ist nicht mehr im Postausgang.");
            entry.RequiresManualRetry = true;
            entry.OutboxStatus = "Versand unterbrochen oder noch unklar. Vor einem erneuten Versand prüfen.";
            _mailHistoryStore.Update(entry);
        }

        private void SaveOutboxFailure(MailActionItem action, string error, bool retryAutomatically)
        {
            try
            {
                MailHistoryEntry? entry = FindQueuedMail(action);
                if (entry == null) return;
                entry.RequiresManualRetry = !retryAutomatically;
                entry.OutboxStatus = error;
                _mailHistoryStore.Update(entry);
            }
            catch (Exception storageError)
            {
                MailDiagnostics.Failure(MailDebugArea.Versand, "Versandfehler konnte nicht gespeichert werden", storageError);
            }
        }
    }
}
