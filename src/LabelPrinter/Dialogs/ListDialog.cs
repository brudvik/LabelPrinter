namespace LabelPrinter;

/// <summary>
/// The list window: a CSV or Excel list shown as a table before anything prints. Every row starts ticked;
/// untick the ones not wanted, change a cell where something is wrong (the change is kept with the label,
/// the file is left as it is), search to find rows, and preview or print the labels the ticked rows make.
/// The table itself is in ListDialog.Grid.cs.
/// </summary>
public sealed partial class ListDialog : AppDialog
{
    private readonly Func<string?> _pickFile;
    private readonly Func<LabelData, IReadOnlyList<int>, PrintRun> _buildRun;
    private readonly Func<LabelData, IReadOnlyList<int>, int> _countLabels;
    private readonly Label _fileLabel = new() { AutoSize = true };
    private readonly Label _summary = new() { AutoSize = true };
    private readonly TextBox _search = new() { PlaceholderText = Strings.ListSearch };
    private readonly Button _print, _preview, _reset;

    /// <param name="file">The list's file.</param>
    /// <param name="data">The list as its file has it (no edits).</param>
    /// <param name="edits">Cells changed before, or null.</param>
    /// <param name="chosen">The rows ticked to start with (0-based).</param>
    /// <param name="pickFile">Asks for another list file (null if none was chosen).</param>
    /// <param name="buildRun">The labels a list (edits laid over) and rows make, for the preview.</param>
    /// <param name="countLabels">How many labels a list and rows make (the rows' copies counted).</param>
    public ListDialog(string file, LabelData data, DataEdits? edits, IReadOnlyList<int> chosen, Func<string?> pickFile,
        Func<LabelData, IReadOnlyList<int>, PrintRun> buildRun, Func<LabelData, IReadOnlyList<int>, int> countLabels)
        : base(Strings.ListTitle)
    {
        _pickFile = pickFile;
        _buildRun = buildRun;
        _countLabels = countLabels;
        File = file;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(BuildTop());
        _grid = BuildGrid();
        layout.Controls.Add(_grid);
        _summary.ForeColor = Theme.TextSecondary;
        _summary.Margin = new Padding(0, S(10), 0, 0);
        layout.Controls.Add(_summary);
        SetContent(layout);

        _print = AddButton(Strings.Print, DialogResult.Yes);
        _preview = AddButton(Strings.ListPreview, DialogResult.None);
        _preview.Click += (_, _) => ShowPreview();
        _reset = AddButton(Strings.ListResetEdits, DialogResult.None);
        _reset.Click += (_, _) => ResetEdits();
        AddButton(Strings.ListApply, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);

        Fill(data, edits, chosen);
        ActiveControl = _grid; // the search box keeps its hint until it is clicked
    }

    /// <summary>The list's file (another one if the user opened one here).</summary>
    public string File { get; private set; }

    /// <summary>The ticked rows, 0-based, in list order.</summary>
    public IReadOnlyList<int> Chosen => [.. Enumerable.Range(0, _grid.RowCount).Where(IsTicked)];

    /// <summary>The changed cells, or null when none are.</summary>
    public DataEdits? Edits => _edits.Count > 0 ? new DataEdits(_edits.Select(e => new DataEdit(e.Key.Row, e.Key.Column, e.Value))) : null;

    /// <summary>The file name, "Open another list…", the search box and ticking all or none.</summary>
    private Control BuildTop()
    {
        var top = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(10)) };
        _fileLabel.Anchor = AnchorStyles.Left;
        _fileLabel.Margin = new Padding(0, 0, S(12), 0);
        _fileLabel.Font = new Font(Font, FontStyle.Bold);
        var open = new ModernButton { Text = Strings.ListOpenOther, Margin = new Padding(0, 0, S(16), 0) };
        open.Click += (_, _) => OpenOther();
        var search = new FieldFrame(_search) { Width = S(220), Margin = new Padding(0, 0, S(12), 0) };
        _search.TextChanged += (_, _) => ApplySearch();
        var all = new ModernButton { Text = Strings.ChooseAll, Margin = new Padding(0, 0, S(6), 0) };
        all.Click += (_, _) => TickShown(true);
        var none = new ModernButton { Text = Strings.ChooseNone, Margin = Padding.Empty };
        none.Click += (_, _) => TickShown(false);
        top.Controls.AddRange([_fileLabel, open, search, all, none]);
        return top;
    }

    /// <summary>Opens another list in the table: every row ticked, no changes.</summary>
    private void OpenOther()
    {
        if (_pickFile() is not string path) return;
        try
        {
            var data = LabelData.Load(path);
            File = path;
            _search.Text = "";
            Fill(data, null, [.. Enumerable.Range(0, data.Rows.Count)]);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.DataOpenFailed);
        }
    }

    /// <summary>The list as it will print: the file's values with the changes laid over them.</summary>
    private LabelData Edited => _data.WithEdits(Edits);

    /// <summary>How many rows and labels are ticked, and the buttons that need some.</summary>
    private void UpdateSummary()
    {
        _fileLabel.Text = Path.GetFileName(File);
        var chosen = Chosen;
        int labels = chosen.Count == 0 ? 0 : _countLabels(Edited, chosen);
        _summary.Text = string.Format(Strings.ListSummary, chosen.Count, _grid.RowCount, labels)
            + _edits.Count switch { 0 => "", 1 => "  ·  " + Strings.ListEditOne, int n => "  ·  " + string.Format(Strings.ListEditCount, n) };
        _print.Text = string.Format(Strings.PrintCount, labels);
        _print.Enabled = _preview.Enabled = labels > 0;
        _reset.Enabled = _edits.Count > 0;
    }

    /// <summary>Shows the labels the ticked rows make; printing from there prints from here.</summary>
    private void ShowPreview()
    {
        _grid.EndEdit();
        using var preview = new PrintPreviewDialog(_buildRun(Edited, Chosen));
        if (preview.ShowDialog(this) == DialogResult.OK)
        {
            DialogResult = DialogResult.Yes;
            Close();
        }
    }
}
