namespace LabelPrinter;

/// <summary>
/// The label's list: a CSV or Excel file to print one label per row from, its columns as variables, and the
/// row the preview shows (paged with the arrows on the preview's bar). It is opened, built and chosen from in
/// the list window (MainForm.ListWindow.cs); the main window shows it only in the status bar, as a button
/// that opens the window, with a menu to open another list or take it off the label.
/// </summary>
public sealed partial class MainForm
{
    private LabelData? _data;                     // the list, if one is open and could be read, with the edits laid over it
    private LabelData? _dataRaw;                  // the list as its file has it
    private DataEdits? _dataEdits;                // cells changed in the app (see ListDialog), kept with the label
    private string? _dataFile;                    // its file (kept even if it could not be read, to show why)
    private int _dataRow;                         // the row the preview shows
    private readonly List<ToolStripItem> _columnMenuItems = [];   // the list's columns in the Variables menu
    private readonly ToolStripSplitButton _listStatus = new() { Visible = false };
    private readonly ToolStripSeparator _listStatusSeparator = new() { Visible = false };

    /// <summary>
    /// The list's button in the status bar: a click opens the list window; its arrow offers the window,
    /// another list, or taking the list off the label.
    /// </summary>
    private void BuildListStatus()
    {
        _listStatus.Image = _icons.Glyph(Icons.Table);
        _listStatus.BackColor = Theme.Surface;
        _listStatus.ButtonClick += async (_, _) => await OpenListWindow();
        _listStatus.DropDown.Font = Font;
        _listStatus.DropDownItems.AddRange([
            new ToolStripMenuItem(Strings.ListShow, _icons.Glyph(Icons.Table), async (_, _) => await OpenListWindow()),
            new ToolStripMenuItem(Strings.ListOpen, _icons.Glyph(Icons.Open), (_, _) => OpenDataFile()),
            new ToolStripSeparator(),
            new ToolStripMenuItem(Strings.ListRemoveMenu, _icons.Glyph(Icons.Clear), (_, _) => RemoveList()),
        ]);
        _copies.ValueChanged += (_, _) => UpdateDataSection(); // the count of labels changes with it
    }

    /// <summary>The row of the list the preview shows, or null without a list.</summary>
    private IReadOnlyDictionary<string, string>? PreviewRow =>
        _data is { Rows.Count: > 0 } d ? d.Rows[Math.Clamp(_dataRow, 0, d.Rows.Count - 1)] : null;

    /// <summary>Lets the user pick a CSV or Excel file to print from, then shows it in the list window.</summary>
    private void OpenDataFile()
    {
        if (PickListFile() is not string path) return;
        // A new list: every row, and the copies from a column named for them, if it has one. The old list's
        // choices go first, so the undo step for the new list does not carry them.
        SetDataPicks(null, null);
        _dataEdits = null; // changes made to the old list's cells
        SetDataFile(path, showErrors: true);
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

    /// <summary>Takes the list off the label (the file itself is left as it is).</summary>
    private void RemoveList()
    {
        _dataEdits = null;
        SetDataPicks(null, null);
        SetDataFile(null);
    }

    /// <summary>
    /// Uses this file as the list (null removes it) and reads it. If it cannot be read the path is kept, so
    /// the status bar can say why and the label file still remembers it.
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

    /// <summary>
    /// Shows the list in the status bar (its name, the rows and labels chosen, or why it cannot be read;
    /// hidden without a list) and the row being previewed on the preview's bar.
    /// </summary>
    private void UpdateDataSection()
    {
        bool any = _dataFile is not null;
        _listStatus.Visible = _listStatusSeparator.Visible = any;
        if (any)
        {
            string name = Path.GetFileName(_dataFile)!;
            _listStatus.ForeColor = _data is null ? Theme.Critical : Theme.Text;
            _listStatus.Text = _data is null ? string.Format(Strings.ListStatusMissing, name)
                : string.Format(Strings.ListStatus, name, PickedRows().Count, _data.Rows.Count, ListLabelCount());
            _listStatus.ToolTipText = _dataFile + "\n" + Strings.ListStatusTip;
        }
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
