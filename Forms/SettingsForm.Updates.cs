namespace TherapieTerminPlaner
{
    public partial class SettingsForm
    {
        internal Func<UpdateInstallation, bool>? RestartForUpdate { get; set; }

        private GroupBox BuildUpdateOptions()
        {
            GroupBox group = new() { Text = "Programmupdates", Dock = DockStyle.Fill, Padding = new Padding(10) };
            FlowLayoutPanel controls = new()
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            chkUsePrivateUpdateChannel = CreateDebugCheckBox("Privaten Update-Kanal verwenden");
            FlowLayoutPanel actions = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            btnCheckForUpdates = new Button { Text = "Nach Updates suchen", AutoSize = true, MinimumSize = new Size(0, 34) };
            btnCheckForUpdates.Click += async (_, _) => await UpdateCheck.RunAsync(this, chkUsePrivateUpdateChannel.Checked,
                RestartForUpdate, SetUpdateControlsBusy);
            actions.Controls.Add(btnCheckForUpdates);
            actions.Controls.Add(new Label
            {
                Text = $"Installierte Version {ReleaseUpdater.InstalledVersion.ToString(3)}",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(9, 0, 0, 0)
            });
            controls.Controls.Add(chkUsePrivateUpdateChannel);
            controls.Controls.Add(actions);
            group.Controls.Add(controls);
            return group;
        }

        private void SetUpdateControlsBusy(string? message)
        {
            chkUsePrivateUpdateChannel.Enabled = message == null;
            btnCheckForUpdates.Enabled = message == null;
            btnCheckForUpdates.Text = message ?? "Nach Updates suchen";
        }
    }
}
