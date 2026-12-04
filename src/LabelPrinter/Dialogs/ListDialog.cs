namespace LabelPrinter;

/// <summary>
/// The list window: a list to print labels from, shown and built as a table. A CSV or Excel list is opened
/// here, or a new one made; rows are ticked for printing, typed in, added, deleted, moved and sorted, columns
/// added, renamed and deleted, and the list saved as a CSV file. The labels the ticked rows make can be
/// previewed and printed from here.
/// <para>
/// Only typing in cells can be used without saving: those changes are kept with the label and laid over the
/// file (see <see cref="DataEdits"/>). Anything that changes the list's shape (rows, order, columns) must be
/// saved first, as the file is what is printed from. The parts: the toolbar and results here, the table in
/// ListDialog.Grid.cs, editing in ListDialog.Editing.cs, files in ListDialog.Files.cs.
/// </para>
/// </summary>
public sealed partial class ListDialog : AppDialog
{
    private readonly Func<string?> _pickFile;
    private readonly Func<LabelData, IReadOnlyList<int>, PrintRun> _buildRun;
    private readonly Func<LabelData, IReadOnlyList<int>, int> _countLabels;
    private readonly Label _fileLabel = new() { AutoSize = true };
    private readonly Label _summary = new() { AutoSize = true };
    private readonly TextBox _search = new() { PlaceholderText = Strings.ListSearch };
    private readonly Button _print, _preview;

    /// <param name="file">The list's file; null for a new list.</param>
    /// <param name="data">The list as its file has it (no edits); null for a new list.</param>
    /// <param name="edits">Cells changed before, or null.</param>
    /// <param name="chosen">The rows ticked to start with (0-based).</param>
    /// <param name="pickFile">Asks for a list file to open (null if none was chosen).</param>
    /// <param name="buildRun">The labels a list and rows make, for the preview.</param>
    /// <param name="countLabels">How many labels a list and rows make (the rows' copies counted).</param>
    public ListDialog(string? file, LabelData? data, DataEdits? edits, IReadOnlyList<int> chosen, Func<string?> pickFile,
        Func<LabelData, IReadOnlyList<int>, PrintRun> buildRun, Func<LabelData, IReadOnlyList<int>, int> countLabels)
        : base(Strings.ListTitle)
    {
        _pickFile = pickFile;
        _buildRun = buildRun;
        _countLabels = countLabels;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(BuildTop());
        layout.Controls.Add(BuildTools());
        _grid = BuildGrid();
        layout.Controls.Add(_grid);
        _summary.ForeColor = Theme.TextSecondary;
        _summary.Margin = new Padding(0, S(10), 0, 0);
        layout.Controls.Add(_summary);
        SetContent(layout);

        _print = AddButton(Strings.Print, DialogResult.Yes);
        _preview = AddButton(Strings.ListPreview, DialogResult.None);
        _preview.Click += (_, _) => ShowPreview();
        AddButton(Strings.ListApply, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);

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

    /// <summary>The changed cells to lay over the file, or null when none are (or they were saved into it).</summary>
    public DataEdits? Edits => _edits.Count > 0 ? new DataEdits(_edits.Select(e => new DataEdit(e.Key.Row, e.Key.Column, e.Value))) : null;

    /// <summary>The file's name, and the search box.</summary>
    private Control BuildTop()
    {
        var top = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(8)) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _fileLabel.Anchor = AnchorStyles.Left;
        _fileLabel.Font = new Font(Font, FontStyle.Bold);
        top.Controls.Add(_fileLabel);
        top.Controls.Add(new FieldFrame(_search) { Width = S(240), Anchor = AnchorStyles.Right, Margin = Padding.Empty });
        _search.TextChanged += (_, _) => ApplySearch();
        return top;
    }

    /// <summary>
    /// The toolbar: the file (new, open, save, save as), rows (add, delete, up, down), columns (add, rename,
    /// delete) and ticking all or none.
    /// </summary>
    private ToolStrip BuildTools()
    {
        int icon = Math.Max(S(16), Font.Height); // grows with larger text, as the text beside it does
        var tools = new ToolStrip
        {
            Dock = DockStyle.None, GripStyle = ToolStripGripStyle.Hidden, BackColor = Theme.Card, Font = Font, AutoSize = true,
            Padding = Padding.Empty, Margin = new Padding(0, 0, 0, S(8)), ImageScalingSize = new Size(icon, icon),
        };
        ToolStripButton Tool(string text, IconGlyph glyph, Action click, bool withText = false) =>
            new(text, Icons.Render(glyph, icon, Theme.Text), (_, _) => click())
            {
                DisplayStyle = withText ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image, ToolTipText = text,
            };
        _saveTool = Tool(Strings.ListSave, Icons.Save, () => Save(saveAs: false), withText: true);
        tools.Items.AddRange([
            Tool(Strings.ListNew, Icons.NewDoc, NewList), Tool(Strings.ListOpen, Icons.Open, OpenOther),
            _saveTool, Tool(Strings.ListSaveAs, Icons.SaveAs, () => Save(saveAs: true)),
            new ToolStripSeparator(),
            Tool(Strings.ListAddRow, Icons.RowAdd, AddRow, withText: true), Tool(Strings.ListDeleteRows, Icons.RowDelete, DeleteRows),
            Tool(Strings.ListMoveUp, Icons.ArrowUp, () => MoveRow(-1)), Tool(Strings.ListMoveDown, Icons.ArrowDown, () => MoveRow(+1)),
            new ToolStripSeparator(),
            Tool(Strings.ListAddColumn, Icons.ColumnAdd, AddColumn), Tool(Strings.ListRenameColumn, Icons.Rename, RenameColumn),
            Tool(Strings.ListDeleteColumn, Icons.ColumnDelete, DeleteColumn),
            new ToolStripSeparator(),
            Tool(Strings.ChooseAll, Icons.Checkmark, () => TickShown(true), withText: true),
            Tool(Strings.ChooseNone, Icons.Clear, () => TickShown(false), withText: true),
        ]);
        return tools;
    }

    private ToolStripButton _saveTool = null!;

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

    /// <summary>How many rows and labels are ticked, whether there are unsaved changes, and the buttons that need rows.</summary>
    private void UpdateSummary()
    {
        _fileLabel.Text = (File is null ? Strings.ListUntitled : Path.GetFileName(File)) + (Unsaved ? " *" : "");
        var (data, chosen, _) = Table();
        int labels = chosen.Count == 0 ? 0 : _countLabels(data, chosen);
        string changes = _reshaped ? Strings.ListUnsaved
            : _edits.Count switch { 0 => "", 1 => Strings.ListEditOne, int n => string.Format(Strings.ListEditCount, n) };
        _summary.Text = string.Format(Strings.ListSummary, chosen.Count, data.Rows.Count, labels) + (changes.Length > 0 ? "  ·  " + changes : "");
        _print.Text = string.Format(Strings.PrintCount, labels);
        _print.Enabled = _preview.Enabled = labels > 0;
        _saveTool.Enabled = Unsaved || File is null || IsExcel(File);
    }

    /// <summary>Shows the labels the ticked rows make (unsaved changes too); printing from there prints from here.</summary>
    private void ShowPreview()
    {
        _grid.EndEdit();
        var (data, chosen, _) = Table();
        using var preview = new PrintPreviewDialog(_buildRun(data, chosen));
        if (preview.ShowDialog(this) != DialogResult.OK) return;
        DialogResult = DialogResult.Yes;
        Close();
    }

    /// <summary>
    /// Before the list is used (Use, Print): a list whose shape changed is saved first, as the file is what
    /// prints. Before it is left (Cancel, the close box): unsaved changes are confirmed away.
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
