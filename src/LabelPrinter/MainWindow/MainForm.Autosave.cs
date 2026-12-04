namespace LabelPrinter;

/// <summary>
/// Keeping work safe if the app or the PC stops without warning. The open tabs, unsaved changes and all,
/// are already kept in the settings when the app closes and opened again at the next start; here they are
/// also kept every half minute while something has changed, so after a crash or a power cut the labels come
/// back as they were moments before (marked as changed where they differ from their files). The user's own
/// .label files are never written without being asked. A mark in the settings while the app runs tells the
/// next start that it did not close properly, so it can say the work was brought back.
/// </summary>
public sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer _autosaveTimer = new() { Interval = 30_000 };
    private bool _unsavedSession;   // something changed since the session was last kept

    /// <summary>Starts keeping the session, and says so if the last run ended without closing.</summary>
    private void StartAutosave()
    {
#if DEBUG
        if (_snapshotRun) return; // a debug snapshot run leaves the settings alone
#endif
        // Another window of the app (a .label file opened from Explorer) also sets the mark: only a start
        // with no other window running can tell the last run stopped without closing.
        if (_settings.Running && !OtherWindowsRunning) _messageLabel.Text = Strings.RecoveredSession;
        _settings.Running = true;
        _settings.Save();
        _autosaveTimer.Tick += (_, _) =>
        {
            if (!_unsavedSession || _printing) return; // nothing new; or a job is reading the window
            _unsavedSession = false;
            SaveSettings();
        };
        _autosaveTimer.Start();
    }

    /// <summary>Notes that the session has something new to keep (called with every change to a label).</summary>
    private void NoteSessionChange() => _unsavedSession = true;

    /// <summary>The app is closing properly: no more keeping, and no crash to report next time.</summary>
    private void StopAutosave()
    {
        _autosaveTimer.Stop();
        if (!OtherWindowsRunning) _settings.Running = false; // the others still run: their mark stays
    }

    /// <summary>Whether another window of the app (another process) is open.</summary>
    private static bool OtherWindowsRunning
    {
        get
        {
            using var me = System.Diagnostics.Process.GetCurrentProcess();
            var all = System.Diagnostics.Process.GetProcessesByName(me.ProcessName);
            foreach (var p in all) p.Dispose();
            return all.Length > 1;
        }
    }
}
