namespace LabelPrinter;

/// <summary>
/// The job list: what other programs have asked to print, newest first, with when it came, from where, the
/// template, how many labels and how it went (or why not). Laid out as the main window: a ribbon (let a
/// waiting job print, cancel one, print one again, pause the jobs, the settings, the watched folder), the
/// list, and a status bar saying how jobs come in. Stays open beside the main window and follows the jobs.
/// </summary>
public sealed class JobsDialog : AppDialog
{
    private readonly AutomationHost _host;
    private readonly DataGridView _grid = new()
    {
        ReadOnly = true, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
    };
    private readonly ToolStripStatusLabel _ways = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Surface };
    private ToolStripButton _approve = null!, _cancel = null!, _retry = null!, _pause = null!, _inbox = null!;

    /// <param name="host">The app's automation: its job list and settings.</param>
    /// <param name="showSettings">Opens the settings for jobs.</param>
    public JobsDialog(AutomationHost host, Action showSettings) : base(Strings.JobsTitle)
    {
        _host = host;
        GridStyle.Apply(_grid, Font, S);
        (string Name, int Width)[] columns = [(Strings.JobsColNumber, 56), (Strings.JobsColTime, 80), (Strings.JobsColSource, 120),
            (Strings.JobsColFrom, 180), (Strings.JobsColTemplate, 160), (Strings.JobsColLabels, 80), (Strings.JobsColStatus, 130),
            (Strings.JobsColMessage, 200)];
        foreach (var (name, width) in columns)
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                // As wide as their text (larger text, wider columns), at least the usual width.
                HeaderText = name, MinimumWidth = S(width), AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
        _grid.Columns[^1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.Columns[0].DefaultCellStyle.Alignment = _grid.Columns[5].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.SelectionChanged += (_, _) => UpdateCommands();

        var table = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Surface,
            Padding = new Padding(S(Ribbon.SideGap), 0, S(Ribbon.SideGap), S(Ribbon.SideGap)),
        };
        _grid.Dock = DockStyle.Fill;
        table.Controls.Add(_grid);
        var window = new Panel { BackColor = Theme.Surface };
        window.Controls.Add(table);
        window.Controls.Add(BuildRibbon(showSettings));
        var status = new StatusStrip
        {
            SizingGrip = false, Font = Font, BackColor = Theme.Surface, RenderMode = ToolStripRenderMode.ManagerRenderMode,
            Padding = new Padding(S(10), S(2), S(10), S(2)),
        };
        status.Items.Add(_ways);
        window.Controls.Add(status);
        SetWindowContent(window, new Size(1060, 520));

        _host.Queue.Changed += Changed;
        _host.StateChanged += Changed;
        FormClosed += (_, _) => { _host.Queue.Changed -= Changed; _host.StateChanged -= Changed; };
        Fill();
    }

    private Ribbon BuildRibbon(Action showSettings)
    {
        int icon = S(16) * 3 / 2;
        ToolStripButton Big(string text, string tip, IconGlyph glyph, Action click)
        {
            var b = new ToolStripButton(text, Icons.Render(glyph, icon, Theme.Text))
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
                ImageScaling = ToolStripItemImageScaling.None, ToolTipText = tip, Padding = new Padding(S(4), 0, S(4), 0),
            };
            b.Click += (_, _) => click();
            return b;
        }
        var ribbon = new Ribbon(Font, new Size(S(16), S(16)));
        var page = ribbon.AddPage(Strings.JobsTitle);
        _approve = Big(Strings.Print, Strings.JobsApproveTip, Icons.Print, () => Act(_host.Queue.Approve));
        _cancel = Big(Strings.Cancel, Strings.JobsCancelTip, Icons.Clear, () => Act(_host.Queue.Cancel));
        _retry = Big(Strings.JobsRetry, Strings.JobsRetryTip, Icons.Reprint, () => Act(j => _host.Queue.Retry(j)));
        page.AddGroup(Strings.JobsGroupJob, _approve, _cancel, _retry);
        _pause = Big(Strings.JobsPauseShort, Strings.JobsPause, Icons.Pause, () => _host.Queue.Paused = !_host.Queue.Paused);
        page.AddGroup(Strings.JobsGroupQueue, _pause);
        _inbox = Big(Strings.JobsInbox, Strings.JobsInboxTip, Icons.Inbox, () => OpenInbox(this, _host.Settings.InboxFolder));
        page.AddGroup(Strings.JobsGroupSetup, Big(Strings.JobsSettings, Strings.AutoTitle, Icons.Settings, showSettings), _inbox);
        return ribbon;
    }

    private PrintJob? Selected => _grid.CurrentRow?.Tag as PrintJob;

    private void Act(Action<PrintJob> action)
    {
        if (Selected is { } job) action(job);
    }

    private void Changed()
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(Fill);
    }

    /// <summary>The jobs as they are now (the chosen one kept chosen), and how jobs come in.</summary>
    private void Fill()
    {
        int? chosen = Selected?.Id;
        var jobs = _host.Queue.Jobs;
        _grid.Rows.Clear();
        foreach (var job in jobs)
        {
            int r = _grid.Rows.Add(job.Id, job.Received.ToString("HH:mm:ss"), SourceText(job.Request.Source), job.Request.From,
                job.Request.Template, job.Labels > 0 ? job.Labels : "", StatusText(job.Status), job.Message ?? "");
            var row = _grid.Rows[r];
            row.Tag = job;
            row.Cells[6].Style.ForeColor = job.Status switch
            {
                JobStatus.Failed => Theme.Critical,
                JobStatus.NeedsApproval => Theme.Caution,
                JobStatus.Done => Theme.Success,
                _ => Theme.Text,
            };
            if (job.Id == chosen) _grid.CurrentCell = row.Cells[0];
        }
        var s = _host.Settings;
        var ways = new List<string>();
        if (s.InboxEnabled) ways.Add(string.Format(Strings.JobsWayFolder, s.InboxFolder));
        if (s.HttpEnabled) ways.Add(string.Format(Strings.JobsWayHttp, s.HttpPort));
        _ways.ForeColor = _host.Problem is not null ? Theme.Critical : Theme.TextSecondary;
        _ways.Text = _host.Problem ?? (ways.Count > 0 ? string.Join("   ·   ", ways) : Strings.JobsNoWays);
        _pause.Text = _host.Queue.Paused ? Strings.JobsResume : Strings.JobsPauseShort;
        _pause.Image = Icons.Render(_host.Queue.Paused ? Icons.Play : Icons.Pause, S(16) * 3 / 2, Theme.Text);
        _inbox.Visible = s.InboxEnabled;
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        var job = Selected;
        _approve.Enabled = job?.Status == JobStatus.NeedsApproval;
        _cancel.Enabled = job?.Status is JobStatus.Queued or JobStatus.NeedsApproval;
        _retry.Enabled = job is { Open: false };
    }

    /// <summary>Opens the watched folder in Explorer (made first, if it is not there yet).</summary>
    public static void OpenInbox(IWin32Window owner, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            System.Diagnostics.Process.Start("explorer.exe", $"\"{folder}\"");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            MessageDialog.Error(owner, ex.Message, Strings.JobsTitle);
        }
    }

    /// <summary>Where a job came from, in words.</summary>
    public static string SourceText(JobSource source) => source switch
    {
        JobSource.Folder => Strings.JobSourceFolder,
        JobSource.CommandLine => Strings.JobSourceCommandLine,
        _ => Strings.JobSourceHttp,
    };

    /// <summary>Where a job is, in words.</summary>
    public static string StatusText(JobStatus status) => status switch
    {
        JobStatus.Queued => Strings.JobStatusQueued,
        JobStatus.NeedsApproval => Strings.JobStatusApproval,
        JobStatus.Printing => Strings.JobStatusPrinting,
        JobStatus.Done => Strings.JobStatusDone,
        JobStatus.Failed => Strings.JobStatusFailed,
        _ => Strings.JobStatusCancelled,
    };
}
