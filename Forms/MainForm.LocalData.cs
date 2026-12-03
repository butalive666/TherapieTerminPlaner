namespace TherapieTerminPlaner
{
    public partial class MainForm
    {
        private async Task ResetLocalDataAsync()
        {
            _resettingLocalData = true;
            _mailPollTimer.Stop();
            _outboxTimer.Stop();
            Enabled = false;
            UseWaitCursor = true;
            await _replyImportLock.WaitAsync();
            try
            {
                while (_sendingOutbox) await Task.Delay(100);
                try
                {
                    await Task.Run(LocalDataReset.Reset);
                }
                finally
                {
                    _lastMailAnalysisResults.Clear();
                    _mailInbox.ResetMailbox();
                    MailDiagnostics.Clear();
                    LoadPracticesOnStartup();
                    RefreshVisiblePracticeList();
                    foreach (RawDataControl rawData in tabWorkspace.TabPages.Cast<TabPage>()
                                 .SelectMany(page => page.Controls.OfType<RawDataControl>()))
                    {
                        rawData.LoadData();
                    }
                    RefreshTaskViews();
                    RefreshMailActions();
                    _sentMailView.ShowMessages(_mailHistoryStore.LoadSentMails());
                    prgMailSend.Value = 0;
                    _outboxRetryAfter = DateTime.MinValue;
                }
            }
            finally
            {
                _replyImportLock.Release();
                _resettingLocalData = false;
                UseWaitCursor = false;
                Enabled = true;
                ConfigureMailPolling();
                _outboxTimer.Start();
            }
        }
    }
}
