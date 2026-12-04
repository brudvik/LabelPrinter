namespace LabelPrinter;

/// <summary>
/// The settings for jobs from other programs: the watched folder (on, where), the web address (on, port,
/// key), whether each job waits for a click, the ceiling on labels per job, keeping the app beside the
/// clock, and starting it at sign-in. On OK, <see cref="Result"/> holds them; nothing changes before.
/// </summary>
public sealed class AutomationDialog : AppDialog
{
    private readonly CheckBox _inboxOn = Check(Strings.AutoInboxOn);
    private readonly TextBox _inboxFolder = new() { BorderStyle = BorderStyle.None };
    private readonly CheckBox _httpOn = Check(Strings.AutoHttpOn);
    private readonly NumberBox _port = new() { Minimum = 1024, Maximum = 65535 };
    private readonly TextBox _key = new() { BorderStyle = BorderStyle.None, ReadOnly = true };
    private readonly CheckBox _confirm = Check(Strings.AutoConfirm);
    private readonly NumberBox _max = new() { Minimum = 1, Maximum = 10000 };
    private readonly CheckBox _tray = Check(Strings.AutoTray);
    private readonly CheckBox _startup = Check(Strings.AutoStartup);
    private readonly TableLayoutPanel _layout = new() { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };

    public AutomationDialog(AutomationSettings settings) : base(Strings.AutoTitle)
    {
        Heading(Strings.AutoInboxHeading, first: true);
        Add(_inboxOn);
        var inboxRow = Row(Field(_inboxFolder, 380), Button(Strings.AutoBrowse, Browse));
        Add(inboxRow);
        Hint(Strings.AutoInboxHint);

        Heading(Strings.AutoHttpHeading);
        Add(Row(_httpOn, _port));
        var keyRow = Row(new Label { Text = Strings.AutoKey, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(8), 0) },
            Field(_key, 260), Button(Strings.CopyCommand, () => Clipboard.SetText(_key.Text)),
            Button(Strings.AutoNewKey, () => _key.Text = AutomationSettings.NewKey()));
        Add(keyRow);
        Hint(Strings.AutoHttpHint);

        Heading(Strings.AutoJobsHeading);
        Add(_confirm);
        Add(Row(new Label { Text = Strings.AutoMax, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(8), 0) }, _max));
        Add(_tray);
        Add(_startup);
        SetContent(_layout);
        AddButton(Strings.ListColumnNameOk, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);

        _inboxOn.Checked = settings.InboxEnabled;
        _inboxFolder.Text = settings.InboxFolder;
        _httpOn.Checked = settings.HttpEnabled;
        _port.Value = settings.HttpPort;
        _key.Text = settings.HttpKey;
        _confirm.Checked = settings.ConfirmEachJob;
        _max.Value = settings.MaxLabelsPerJob;
        _tray.Checked = settings.KeepRunningInTray;
        _startup.Checked = settings.StartWithWindows;
        // Each way in is off until turned on: what belongs to it stays grey till then, and so does running
        // beside the clock and at sign-in, which do nothing while there are no jobs to take.
        void Follow()
        {
            (inboxRow.Enabled, _port.Enabled, keyRow.Enabled) = (_inboxOn.Checked, _httpOn.Checked, _httpOn.Checked);
            _tray.Enabled = _startup.Enabled = _inboxOn.Checked || _httpOn.Checked;
        }
        _inboxOn.CheckedChanged += (_, _) => Follow();
        _httpOn.CheckedChanged += (_, _) => Follow();
        Follow();
        foreach (var box in new NumberBox[] { _port, _max })
        {
            box.Font = Font;
            box.Size = new Size(S(90), box.FittingHeight);
            box.Anchor = AnchorStyles.Left;
        }
    }

    /// <summary>The settings as chosen (once closed with OK).</summary>
    public AutomationSettings Result => new()
    {
        InboxEnabled = _inboxOn.Checked,
        InboxFolder = string.IsNullOrWhiteSpace(_inboxFolder.Text) ? AutomationSettings.DefaultInboxFolder : _inboxFolder.Text.Trim(),
        HttpEnabled = _httpOn.Checked,
        HttpPort = (int)_port.Value,
        HttpKey = _key.Text,
        ConfirmEachJob = _confirm.Checked,
        MaxLabelsPerJob = (int)_max.Value,
        KeepRunningInTray = _tray.Checked,
        StartWithWindows = _startup.Checked && _startup.Enabled, // no start at sign-in with nothing to take
    };

    // Top left: a check box only anchored left sits in the middle of a row made taller than it needs.
    private static CheckBox Check(string text) => new() { Text = text, AutoSize = true, ForeColor = Theme.Text, Anchor = AnchorStyles.Top | AnchorStyles.Left };

    private void Add(Control control)
    {
        control.Margin = new Padding(0, S(4), 0, S(4));
        _layout.Controls.Add(control);
    }

    private void Heading(string text, bool first = false) => _layout.Controls.Add(new Label
    {
        Text = text, AutoSize = true, Font = Theme.HeadingFont(10f), Margin = new Padding(0, first ? 0 : S(16), 0, S(4)),
    });

    private void Hint(string text) => _layout.Controls.Add(new Label
    {
        Text = text, AutoSize = true, ForeColor = Theme.TextSecondary, MaximumSize = new Size(S(520), 0), Margin = new Padding(0, S(2), 0, S(4)),
    });

    private Control Field(TextBox box, int width) => new FieldFrame(box) { Width = S(width), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(8), 0) };

    private Button Button(string text, Action click)
    {
        var b = new ModernButton { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(8), 0) };
        b.Click += (_, _) => click();
        return b;
    }

    private Control Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        foreach (var c in controls) c.Anchor = AnchorStyles.Left;
        row.Controls.AddRange(controls);
        return row;
    }

    private void Browse()
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = _inboxFolder.Text, UseDescriptionForTitle = true, Description = Strings.AutoInboxHeading };
        if (dlg.ShowDialog(this) == DialogResult.OK) _inboxFolder.Text = dlg.SelectedPath;
    }
}
