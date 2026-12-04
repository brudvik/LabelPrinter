namespace LabelPrinter;

/// <summary>
/// The list window: a list to print labels from, shown and built as a table. A CSV or Excel list is opened
/// here, or a new one made; rows are ticked for printing, typed in, added, deleted, moved and sorted, columns
/// added, renamed and deleted, and the list saved as a CSV file. The labels the ticked rows make can be
/// previewed and printed from here. Laid out as the main window: a ribbon at the top, the table filling the
/// rest, a status bar at the bottom; it can be resized and maximised.
/// <para>
/// Only typing in cells can be used without saving: those changes are kept with the label and laid over the
/// file (see <see cref="DataEdits"/>). Anything that changes the list's shape (rows, order, columns) must be
/// saved first, as the file is what is printed from. The parts: the window and results here, the ribbon and
/// status bar in ListDialog.Ribbon.cs, the table in ListDialog.Grid.cs, editing in ListDialog.Editing.cs,
/// files in ListDialog.Files.cs.
/// </para>
/// </summary>
public sealed partial class ListDialog : AppDialog
{
    private readonly Func<string?> _pickFile;
    private readonly Func<LabelData, IReadOnlyList<int>, string?, PrintRun> _buildRun;
    private readonly Func<LabelData, IReadOnlyList<int>, string?, int> _countLabels;
    private readonly bool _onLabel; // the window shows the label's list (so Remove can take it off)

    /// <param name="file">The list's file; null for a new list.</param>
    /// <param name="data">The list as its file has it (no edits); null for a new list.</param>
    /// <param name="edits">Cells changed before, or null.</param>
    /// <param name="chosen">The rows ticked to start with (0-based).</param>
    /// <param name="copiesColumn">The column each row's copies come from; null for the Copies field.</param>
    /// <param name="pickFile">Asks for a list file to open (null if none was chosen).</param>
    /// <param name="buildRun">The labels a list, rows and copies column make, for the preview.</param>
    /// <param name="countLabels">How many labels a list, rows and copies column make.</param>
    public ListDialog(string? file, LabelData? data, DataEdits? edits, IReadOnlyList<int> chosen, string? copiesColumn,
        Func<string?> pickFile, Func<LabelData, IReadOnlyList<int>, string?, PrintRun> buildRun,
        Func<LabelData, IReadOnlyList<int>, string?, int> countLabels)
        : base(Strings.ListTitle)
    {
        _pickFile = pickFile;
        _buildRun = buildRun;
        _countLabels = countLabels;
        _copiesColumn = copiesColumn;
        _onLabel = file is not null;

        _grid = BuildGrid();
        // The table in from the sides as the ribbon's panel is, so their edges line up.
        var table = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Surface,
            Padding = new Padding(S(Ribbon.SideGap), 0, S(Ribbon.SideGap), S(Ribbon.SideGap)),
        };
        _grid.Dock = DockStyle.Fill;
        table.Controls.Add(_grid);
        var window = new Panel { BackColor = Theme.Surface };
        // Docking: the fill area first, then the bars from the inside out, as in the main window.
        window.Controls.Add(table);
        window.Controls.Add(BuildRibbon());
        window.Controls.Add(BuildStatusBar());
        SetWindowContent(window, new Size(1280, 680));

        if (data is null) FillNew();
        else Fill(file, data, edits, chosen);
        ActiveControl = _grid; // the search box keeps its hint until it is clicked
    }

    /// <summary>The list's file (another one if the user opened or saved one here).</summary>
    public string? File { get; private set; }

    /// <summary>The ticked rows, 0-based, among the rows with something in them, in the table's order (the file's once closed).</summary>
    public IReadOnlyList<int> Chosen => Table().Chosen;

    /// <summary>
    /// Whether the list was saved to its file here: then the file's rows may have moved, and changes the label
    /// kept for it no longer fit, even if the window is then cancelled.
    /// </summary>
    public bool Saved { get; private set; }

    /// <summary>The column each row's copies come from (one of the list's), or null for the Copies field.</summary>
    public string? CopiesColumn => Columns.FirstOrDefault(c => c.Equals(_copiesColumn, StringComparison.OrdinalIgnoreCase));

    /// <summary>The changed cells to lay over the file, or null when none are (or they were saved into it).</summary>
    public DataEdits? Edits => _edits.Count > 0 ? new DataEdits(_edits.Select(e => new DataEdit(e.Key.Row, e.Key.Column, e.Value))) : null;

    /// <summary>
    /// The list as it would be saved and printed: the table's columns and its rows with something in them (a
    /// list file has no empty rows, so they are left out here too), and the ticked ones among those.
    /// </summary>
    private (LabelData Data, List<int> Chosen, List<string[]> Rows) Table()
    {
        var rows = new List<string[]>();
        var chosen = new List<int>();
        for (int r = 0; r < _grid.RowCount; r++)
        {
            var values = RowValues(r);
            if (values.All(v => v.Trim().Length == 0)) continue;
            if (IsTicked(r)) chosen.Add(rows.Count);
            rows.Add(values);
        }
        return (LabelData.FromRecords([[.. Columns], .. rows.Select(v => v.ToList())]), chosen, rows);
    }

    /// <summary>The status bar (file, rows and labels ticked, changes) and the commands that need rows or changes.</summary>
    private void UpdateSummary()
    {
        _fileLabel.Text = (File is null ? Strings.ListUntitled : Path.GetFileName(File)) + (Unsaved ? " *" : "");
        _fileLabel.ToolTipText = File ?? "";
        var (data, chosen, _) = Table();
        int labels = chosen.Count == 0 ? 0 : _countLabels(data, chosen, CopiesColumn);
        _summary.Text = string.Format(Strings.ListSummary, chosen.Count, data.Rows.Count, labels);
        _changes.Text = _reshaped ? Strings.ListUnsaved
            : _edits.Count switch { 0 => "", 1 => Strings.ListEditOne, int n => string.Format(Strings.ListEditCount, n) };
        _changesSeparator.Visible = _changes.Text.Length > 0;
        _print.Text = string.Format(Strings.PrintCount, labels);
        _print.Enabled = _preview.Enabled = labels > 0;
        _saveTool.Enabled = Unsaved || File is null || IsExcel(File);
    }

    /// <summary>Shows the labels the ticked rows make (unsaved changes too); printing from there prints from here.</summary>
    private void ShowPreview()
    {
        _grid.EndEdit();
        var (data, chosen, _) = Table();
        using var preview = new PrintPreviewDialog(_buildRun(data, chosen, CopiesColumn));
        if (preview.ShowDialog(this) == DialogResult.OK) Finish(DialogResult.Yes);
    }

    /// <summary>
    /// Closes the window with <paramref name="result"/>: Yes prints, OK uses the list, Abort takes it off the
    /// label, Cancel leaves it.
    /// </summary>
    private void Finish(DialogResult result)
    {
        _grid.EndEdit();
        DialogResult = result; // a modal window closes on this, unless OnFormClosing refuses
        if (!Modal) Close();
    }

    /// <summary>Esc closes the window (as Cancel), unless a cell is being typed in: there it puts the cell back.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && !_grid.IsCurrentCellInEditMode)
        {
            Finish(DialogResult.Cancel);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Before the list is used (Use, Print): a list whose shape changed is saved first, as the file is what
    /// prints. Before it is left (Cancel, Esc, the close box): changes made here are confirmed away.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grid.EndEdit();
        if (DialogResult is DialogResult.OK or DialogResult.Yes)
        {
            if ((_reshaped || File is null) && !SaveBeforeUse()) e.Cancel = true;
        }
        else if (ChangedHere && !MessageDialog.Confirm(this, Strings.ListDiscardText, Strings.ListTitle, Strings.ListDiscard, Strings.Cancel,
                     DialogKind.Warning))
        {
            e.Cancel = true;
        }
        if (e.Cancel) DialogResult = DialogResult.None;
        base.OnFormClosing(e);
    }
}
