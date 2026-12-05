namespace LabelPrinter;

/// <summary>
/// The main window's part of updating (see <see cref="AppUpdater"/>): the Updates menu under View › Help,
/// the quiet look for a newer version at start, and closing the window to restart into a downloaded one.
/// </summary>
public sealed partial class MainForm
{
    private ToolStripDropDownButton? _updatesMenu;
    private ToolStripMenuItem? _restartForUpdateItem;
    private bool _checkingForUpdates;

    /// <summary>
    /// Set when the window was closed to restart into a downloaded update: <see cref="Program"/> then starts
    /// the app again once the update is in place.
    /// </summary>
    public bool RestartForUpdate { get; private set; }

    /// <summary>The Updates menu: look now, look at every start, and restart into a downloaded version.</summary>
    private ToolStripDropDownButton BuildUpdatesMenu()
    {
        var checkNow = new ToolStripMenuItem(Strings.UpdatesCheckNow, null, async (_, _) => await CheckForUpdatesAsked());
        var atStart = new ToolStripMenuItem(Strings.UpdatesCheckAtStart) { CheckOnClick = true, Checked = _settings.CheckForUpdates };
        atStart.CheckedChanged += (_, _) => _settings.CheckForUpdates = atStart.Checked;
        _restartForUpdateItem = new ToolStripMenuItem(Strings.UpdatesRestartNow, null, (_, _) => RestartIntoUpdate()) { Enabled = false };
        return _updatesMenu = SmallMenu(Strings.UpdatesMenu, Icons.Refresh, [checkNow, atStart, new ToolStripSeparator(), _restartForUpdateItem]);
    }

    /// <summary>
    /// At start (if the user has not turned it off): looks for a newer version in the background and downloads
    /// it. Nothing is asked: a line in the status bar says it is ready and is put in place when the app closes.
    /// </summary>
    private async Task CheckForUpdatesQuietly()
    {
        if (!_settings.CheckForUpdates || !AppUpdater.IsInstalled) return;
        var result = await CheckForUpdates();
        if (result?.State == UpdateState.Ready) ShowUpdateReady(result.Version);
    }

    /// <summary>Updates › Look for updates now: the same, but the answer is always shown.</summary>
    private async Task CheckForUpdatesAsked()
    {
        string caption = Strings.UpdatesMenu;
        UseWaitCursor = true;
        var result = await CheckForUpdates();
        UseWaitCursor = false;
        if (result is null) return; // a look already under way answers for itself
        switch (result.State)
        {
            case UpdateState.NotInstalled:
                MessageDialog.Info(this, Strings.UpdatesNotInstalled, caption);
                break;
            case UpdateState.UpToDate:
                MessageDialog.Info(this, string.Format(Strings.UpdatesUpToDate, result.Version ?? CurrentVersion), caption);
                break;
            case UpdateState.Failed:
                MessageDialog.Warning(this, string.Format(Strings.UpdatesFailed, result.Error), caption);
                break;
            case UpdateState.Ready:
                ShowUpdateReady(result.Version);
                if (MessageDialog.Confirm(this, string.Format(Strings.UpdatesReadyAsk, result.Version), caption,
                        Strings.UpdatesRestartButton, Strings.UpdatesLaterButton))
                    RestartIntoUpdate();
                break;
        }
    }

    // One look at a time; null when one is already under way.
    private async Task<UpdateCheck?> CheckForUpdates()
    {
        if (_checkingForUpdates) return null;
        _checkingForUpdates = true;
        try { return await AppUpdater.CheckAndDownloadAsync(); }
        finally { _checkingForUpdates = false; }
    }

    private void ShowUpdateReady(string? version)
    {
        if (IsDisposed) return;
        if (_restartForUpdateItem is not null) _restartForUpdateItem.Enabled = true;
        _messageLabel.Text = string.Format(Strings.UpdatesReadyStatus, version);
    }

    /// <summary>
    /// Closes the app to restart into the downloaded version, as Exit does: open files with changes are asked
    /// about, the tabs are kept. Not while printing, which would be cut off.
    /// </summary>
    private void RestartIntoUpdate()
    {
        if (_printing)
        {
            MessageDialog.Info(this, Strings.UpdatesWaitForPrint, Strings.UpdatesMenu);
            return;
        }
        RestartForUpdate = true;
        ExitApp();
        if (!IsDisposed && Visible) RestartForUpdate = false; // the user chose to stay
    }

    private static string CurrentVersion => Application.ProductVersion.Split('+')[0];
}
