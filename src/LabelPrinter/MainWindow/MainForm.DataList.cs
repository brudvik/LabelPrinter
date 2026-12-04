namespace LabelPrinter;

/// <summary>
/// The list card: a CSV file to print one label per row from, its columns as variables, and the row the
/// preview shows.
/// </summary>
public sealed partial class MainForm
{
    // The list section: a CSV file to print one label per row from.
    private LabelData? _data;                     // the list, if one is open and could be read, with the edits laid over it
    private LabelData? _dataRaw;                  // the list as its file has it
    private DataEdits? _dataEdits;                // cells changed in the app (see ListDialog), kept with the label
    private string? _dataFile;                    // its file (kept even if it could not be read, to show why)
    private int _dataRow;                         // the row the preview shows
    private readonly Label _dataInfo = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly Label _dataRowLabel = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 6, 0) };
    private readonly ModernButton _dataRemove = new();
    private readonly ModernButton _dataShow = new();
    private readonly FlowLayoutPanel _dataNavigator = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
    private readonly List<ToolStripItem> _columnMenuItems = [];   // the list's columns in the Variables menu

    /// <summary>
    /// The list section at the bottom of the text column: open or remove a CSV list, what it holds,
    /// and arrows to page through its rows in the preview.
    /// </summary>
    private Control BuildDataSection()
    {
        _dataCard = new Card(Strings.DataHeader, Icons.Table, _icons, collapsible: true);
        var section = _dataCard.Body;
        var open = new ModernButton { Text = Strings.DataOpen, Image = _icons.Glyph(Icons.DocumentTable), Margin = new Padding(0, Px(2), Px(8), 0) };
        open.Click += (_, _) => OpenDataFile();
        _dataRemove.Text = Strings.DataClose;
        _dataRemove.Image = _icons.Glyph(Icons.Clear);
        _dataRemove.Margin = new Padding(0, Px(2), 0, 0);
        _dataRemove.Click += (_, _) => { _dataEdits = null; SetDataFile(null); };
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        buttons.Controls.AddRange([open, _dataRemove]);
        section.Controls.Add(buttons);
        // The list as a table: tick rows, correct cells, preview (see MainForm.ListWindow.cs).
        _dataShow.Text = Strings.ListShow;
        _dataShow.Image = _icons.Glyph(Icons.Table);
        _dataShow.Margin = new Padding(0, Px(8), 0, 0);
        _dataShow.Click += async (_, _) => await OpenListWindow();
        section.Controls.Add(_dataShow);

        _dataInfo.ForeColor = Theme.TextSecondary;
        _dataInfo.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_dataInfo);
        section.Controls.Add(BuildDataPicks());
        _copies.ValueChanged += (_, _) => UpdateDataPicks(); // the count of labels changes with it
        ModernButton Arrow(IconGlyph glyph, string tip, int step)
        {
            var b = new ModernButton { Image = _icons.Glyph(glyph), Margin = Padding.Empty, AccessibleName = tip };
            new ToolTip().SetToolTip(b, tip);
            b.Click += (_, _) => ShowDataRow(_dataRow + step);
            return b;
        }
        _dataNavigator.Controls.AddRange([Arrow(Icons.ChevronLeft, Strings.DataPrevTip, -1), _dataRowLabel,
            Arrow(Icons.ChevronRight, Strings.DataNextTip, +1)]);
        _dataNavigator.Margin = new Padding(0, Px(8), 0, 0);
        section.Controls.Add(_dataNavigator);
        section.Resize += (_, _) => _dataInfo.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        UpdateDataSection();
        return _dataCard;
    }

    /// <summary>The row of the list the preview shows, or null without a list.</summary>
    private IReadOnlyDictionary<string, string>? PreviewRow =>
        _data is { Rows.Count: > 0 } d ? d.Rows[Math.Clamp(_dataRow, 0, d.Rows.Count - 1)] : null;

    /// <summary>Lets the user pick a CSV file to print from.</summary>
    private void OpenDataFile()
    {
        string? folder = _dataFile is not null ? Path.GetDirectoryName(_dataFile) : null;
        using var dlg = new OpenFileDialog
        {
            Filter = Strings.DataFilter,
            InitialDirectory = folder is not null && Directory.Exists(folder) ? folder : SuggestedFolder(),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        // A new list: every row, and the copies from a column named for them, if it has one. The old list's
        // choices go first, so the undo step for the new list does not carry them.
        SetDataPicks(null, null);
        _dataEdits = null; // changes made to the old list's cells
        SetDataFile(dlg.FileName, showErrors: true);
        if (_data is { } d && ListPicks.GuessCopiesColumn(d.Columns) is { } column)
        {
            SetDataPicks(null, column);
            // Part of opening the list, not an edit of its own: the undo step just taken takes it in.
            _rebasing = true;
            try { UpdatePreview(); UpdateTitle(); }
            finally { _rebasing = false; }
        }
        // A new list is shown as a table straight away, to look over before anything prints.
        if (_data is { Rows.Count: > 0 }) BeginInvoke(async () => await OpenListWindow());
    }

    /// <summary>
    /// Uses this CSV file as the list (null removes it) and reads it. If it cannot be read the path is kept,
    /// so the section can say why and the label file still remembers it.
    /// </summary>
    private void SetDataFile(string? path, bool showErrors = false)
    {
        _dataFile = path;
        _data = _dataRaw = null;
        _dataRow = 0;
        if (path is not null)
            ReloadData(showErrors);
        UpdateDataSection();
        if (!_loading)
        {
            UpdatePreview();
            UpdateTitle();
        }
    }

    /// <summary>Reads the list file again (it may have been edited since). Returns false if it could not be read.</summary>
    private bool ReloadData(bool showErrors)
    {
        if (_dataFile is null) return true;
        try
        {
            _dataRaw = LabelData.Load(_dataFile);
            _data = _dataRaw.WithEdits(_dataEdits);
            _dataRow = Math.Clamp(_dataRow, 0, Math.Max(0, _data.Rows.Count - 1));
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _data = _dataRaw = null;
            if (showErrors) MessageDialog.Error(this, ex.Message, Strings.DataOpenFailed);
            return false;
        }
    }

    /// <summary>Shows what the list holds (or why it could not be read) and the row being previewed.</summary>
    private void UpdateDataSection()
    {
        _dataRemove.Enabled = _dataFile is not null;
        _dataShow.Visible = _data is { Rows.Count: > 0 };
        _dataNavigator.Visible = _data is { Rows.Count: > 1 };
        _dataInfo.ForeColor = _dataFile is not null && _data is null ? _codeProblem.ForeColor : Theme.TextSecondary;
        _dataInfo.Text = (_dataFile, _data) switch
        {
            (null, _) => Strings.DataNone,
            (_, null) => string.Format(Strings.DataNotFound, _dataFile),
            (_, LabelData d) => string.Format(Strings.DataInfo, Path.GetFileName(_dataFile), d.Rows.Count,
                string.Join(", ", d.Columns)),
        };
        if (_data is { Rows.Count: > 0 } data)
            _dataRowLabel.Text = string.Format(Strings.DataRow, _dataRow + 1, data.Rows.Count);
        UpdateDataPicks();
        UpdateCards();
        UpdatePreviewBar();
    }

    /// <summary>Shows another row of the list in the preview (wrapping around at the ends).</summary>
    private void ShowDataRow(int row)
    {
        if (_data is not { Rows.Count: > 0 } d) return;
        _dataRow = (row % d.Rows.Count + d.Rows.Count) % d.Rows.Count;
        UpdateDataSection();
        UpdatePreview();
    }
}
