namespace LabelPrinter;

/// <summary>
/// The part of the main window that serves printing for other programs (see <see cref="AutomationHost"/>):
/// it lends the job list its printer (printing a job without asking anything: a printer that is off or out
/// of labels fails the job, saying why), shows the jobs in the status bar, opens the job list and its
/// settings, and, while the app takes jobs, hides beside the clock when closed instead of ending.
/// </summary>
public sealed partial class MainForm : IJobWindow
{
    private readonly ToolStripStatusLabel _jobsStatus = new() { Visible = false, IsLink = false };
    private readonly ToolStripSeparator _jobsSeparator = new() { Visible = false };
    private JobsDialog? _jobsDialog;
    private ToolStripButton? _pauseJobs, _openInbox;
    private bool _exiting;   // ending for real (from the tray's menu), not hiding beside the clock

    private static AutomationHost? AutoHost => AutomationHost.Current;

    /// <summary>
    /// The Jobs tab: printing for other programs has its own place, apart from the printer. The queue (the job
    /// list, pause) and the setup (the watched folder, the settings).
    /// </summary>
    private void BuildJobsPage(RibbonPage page)
    {
        _pauseJobs = BigButton(Strings.JobsPauseShort, Icons.Pause, () => { if (AutoHost is { } h) h.Queue.Paused = !h.Queue.Paused; }, Strings.JobsPause);
        page.AddGroup(Strings.JobsGroupQueue, BigButton(Strings.JobsList, Icons.Jobs, ShowJobs, Strings.JobsTip), _pauseJobs);
        _openInbox = BigButton(Strings.JobsInbox, Icons.Inbox, () => { if (AutoHost is { } h) JobsDialog.OpenInbox(this, h.Settings.InboxFolder); }, Strings.JobsInboxTip);
        page.AddGroup(Strings.JobsGroupSetup, _openInbox, BigButton(Strings.JobsSettings, Icons.Settings, ShowAutomationSettings, Strings.AutoTitle));
    }

    /// <summary>Lends the job list this window's printer and starts showing its jobs. Called once the window is shown.</summary>
    private void StartAutomation()
    {
        _jobsStatus.Image = _icons.Glyph(Icons.Jobs);
        _jobsStatus.BackColor = Theme.Surface;
        _jobsStatus.Click += (_, _) => ShowJobs();
        UpdateJobsStatus(); // without the app's automation (tests, snapshots): the Jobs tab greyed
        if (AutoHost is not { } host) return;
        host.SetWindow(this, PrintFromQueue);
        host.StateChanged += JobsChanged;
        host.Queue.Changed += JobsChanged;
        UpdateJobsStatus();
        if (host.StartHidden)
        {
            host.StartHidden = false; // started at sign-in: beside the clock only
            BeginInvoke(Hide);
        }
    }

    /// <summary>Takes the printer back from the job list (jobs wait for the next window).</summary>
    private void StopAutomation()
    {
        if (AutoHost is not { } host) return;
        host.StateChanged -= JobsChanged;
        host.Queue.Changed -= JobsChanged;
        host.SetWindow(null, null);
        _jobsDialog?.Close();
    }

    private void JobsChanged()
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(UpdateJobsStatus);
    }

    /// <summary>The jobs in the status bar while the app takes them: how many wait, paused, or what is wrong.</summary>
    private void UpdateJobsStatus()
    {
        if (_pauseJobs is not null && _openInbox is not null)
        {
            bool paused = AutoHost?.Queue.Paused == true;
            _pauseJobs.Text = paused ? Strings.JobsResume : Strings.JobsPauseShort;
            _pauseJobs.Image = Icons.Render(paused ? Icons.Play : Icons.Pause, BigIconPx, Theme.Text);
            _pauseJobs.Enabled = AutoHost is not null;
            _openInbox.Enabled = AutoHost is { Settings.InboxEnabled: true };
        }
        bool on = AutoHost is { Settings.TakesJobs: true };
        _jobsStatus.Visible = _jobsSeparator.Visible = on;
        if (!on || AutoHost is not { } host) return;
        int waiting = host.Queue.Waiting;
        _jobsStatus.ForeColor = host.Problem is not null ? Theme.Critical : Theme.Text;
        _jobsStatus.Text = host.Problem is not null ? Strings.JobsProblem
            : host.Queue.Paused ? Strings.JobsPaused
            : waiting > 0 ? string.Format(Strings.JobsWaiting, waiting) : Strings.JobsReady;
        _jobsStatus.ToolTipText = host.Problem ?? Strings.JobsTip;
    }

    /// <summary>
    /// When the window is closed while the app takes jobs (and should keep running): it hides beside the clock
    /// instead, and nothing is asked (the tabs are kept as they are). True if it hid.
    /// </summary>
    private bool HideToTray(FormClosingEventArgs e)
    {
        if (_exiting || ReopenWindow || e.CloseReason != CloseReason.UserClosing) return false;
        if (AutoHost is not { Settings: { TakesJobs: true, KeepRunningInTray: true } } host) return false;
        e.Cancel = true;
        Hide();
        host.TellStillRunning();
        return true;
    }

    /// <inheritdoc/>
    public void ShowFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    /// <inheritdoc/>
    public void ShowJobs()
    {
        if (AutoHost is not { } host) return;
        ShowFromTray();
        if (_jobsDialog is { IsDisposed: false })
        {
            _jobsDialog.Activate();
            return;
        }
        _jobsDialog = new JobsDialog(host, ShowAutomationSettings);
        _jobsDialog.FormClosed += (_, _) => _jobsDialog = null;
        _jobsDialog.Show(this);
    }

    /// <inheritdoc/>
    public void ExitApp()
    {
        _exiting = true;
        ShowFromTray(); // unsaved labels may be asked about
        Close();
        if (!IsDisposed && Visible) _exiting = false; // the user chose to stay
    }

    /// <summary>The settings for jobs; new ones are put in force and saved.</summary>
    private void ShowAutomationSettings()
    {
        if (AutoHost is not { } host) return;
        using var dialog = new AutomationDialog(host.Settings);
        if (dialog.ShowDialog(_jobsDialog is { IsDisposed: false } ? _jobsDialog : this) != DialogResult.OK) return;
        _settings.Automation = dialog.Result;
        host.Apply(dialog.Result);
        SaveSettings();
        if (host.Problem is { } problem) MessageDialog.Warning(this, problem, Strings.JobsTitle);
    }

    /// <summary>Prints a job for the job list, on this window's thread (the list calls from its own).</summary>
    private Task<string?> PrintFromQueue(PrintRun run)
    {
        var done = new TaskCompletionSource<string?>();
        BeginInvoke(async () =>
        {
            try { done.SetResult(await PrintJobRun(run)); }
            catch (Exception ex) { done.SetResult(ex.Message); }
        });
        return done.Task;
    }

    /// <summary>
    /// Prints a job's labels without asking anything: after a print already running here, and only if the
    /// printer is ready. Returns null when they were sent, or why not.
    /// </summary>
    private async Task<string?> PrintJobRun(PrintRun run)
    {
        while (_printing) await Task.Delay(500); // the user's own print first
        SetPrinting(true);
        try
        {
            _quietUntil = DateTime.MinValue;
            await _usb.WaitAsync(); // wait for a status query in flight
            _usb.Release();
            var state = await RefreshPrinterState();
            if (state?.Power == PrinterPower.Off) return Strings.PrinterOffTitle;
            if (state is { Power: PrinterPower.On, CoverOpen: true }) return Strings.LidOpenTitle;
            if (state is { Power: PrinterPower.On, PaperOk: false }) return Strings.NoLabelsTitle;
            _quietUntil = DateTime.UtcNow.AddSeconds(20);
            await Send(run.Total, run.Render, run.WidthMm, run.HeightMm, (float)_offsetX.Value);
            _messageLabel.Text = string.Format(Strings.JobSent, run.Total, DateTime.Now.ToString("HH:mm"));
            return null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return ex.Message;
        }
        finally
        {
            SetPrinting(false);
        }
    }
}
