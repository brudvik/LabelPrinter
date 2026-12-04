namespace LabelPrinter;

/// <summary>
/// The app's icon beside the clock, while it takes jobs from other programs: a click shows the window, its
/// menu opens the job list, pauses the jobs or ends the app. A job that fails while the window is hidden is
/// told in a notification, so a turned-away job is not missed.
/// </summary>
public sealed class AutomationTray : IDisposable
{
    private readonly AutomationHost _host;
    private readonly NotifyIcon _icon = new();
    private readonly ToolStripMenuItem _pause;
    private readonly HashSet<int> _told = [];
    private bool _toldHidden;   // said once a run that closing the window left the app running
    private readonly SynchronizationContext? _ui; // the window's thread: the queue tells changes from its own

    public AutomationTray(AutomationHost host)
    {
        _host = host;
        _icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _icon.Text = Strings.AppTitle;
        var menu = new ContextMenuStrip { Font = Theme.UiFont() };
        _pause = new ToolStripMenuItem(Strings.JobsPause, null, (_, _) => _host.Queue.Paused = !_host.Queue.Paused);
        menu.Items.AddRange([
            new ToolStripMenuItem(Strings.TrayShow, null, (_, _) => _host.Window?.ShowFromTray()) { Font = Theme.HeadingFont(9f) },
            new ToolStripMenuItem(Strings.JobsTitle + "…", null, (_, _) => _host.Window?.ShowJobs()),
            _pause,
            new ToolStripSeparator(),
            new ToolStripMenuItem(Strings.TrayExit, null, (_, _) => _host.Window?.ExitApp()),
        ]);
        menu.Opening += (_, _) => _pause.Checked = _host.Queue.Paused;
        _ui = SynchronizationContext.Current; // made by the menu above, a control, on the window's thread
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) _host.Window?.ShowFromTray(); };
        _host.Queue.Changed += QueueChanged;
    }

    private void QueueChanged()
    {
        if (_ui is null) { Update(); TellFailures(); }
        else _ui.Post(_ => { Update(); TellFailures(); }, null);
    }

    /// <summary>Shown while the app takes jobs (or its window is hidden there), with how many wait.</summary>
    public void Update()
    {
        _icon.Visible = _host.Settings.TakesJobs;
        int waiting = _host.Queue.Waiting;
        _icon.Text = waiting > 0 ? $"{Strings.AppTitle} – {string.Format(Strings.JobsWaiting, waiting)}" : Strings.AppTitle;
    }

    /// <summary>Says, once a run, that closing the window left the app running here.</summary>
    public void TellStillRunning()
    {
        if (_toldHidden || !_icon.Visible) return;
        _toldHidden = true;
        _icon.ShowBalloonTip(5000, Strings.AppTitle, Strings.TrayStillRunning, ToolTipIcon.Info);
    }

    /// <summary>A notification for each job that failed, once.</summary>
    private void TellFailures()
    {
        foreach (var job in _host.Queue.Jobs.Where(j => j.Status == JobStatus.Failed))
        {
            if (!_told.Add(job.Id)) continue;
            if (_icon.Visible) _icon.ShowBalloonTip(5000, string.Format(Strings.JobFailedTitle, job.Request.Template), job.Message ?? "", ToolTipIcon.Warning);
        }
    }

    public void Dispose()
    {
        _host.Queue.Changed -= QueueChanged;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
