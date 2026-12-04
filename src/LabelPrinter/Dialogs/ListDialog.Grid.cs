namespace LabelPrinter;

/// <summary>
/// The table of the list window: a tick, the row's place and the list's columns. A changed cell is tinted in
/// the accent colour and its tip shows what the file says; a click on a column's name sorts by it. Each row
/// remembers its row in the file (its Tag) and each column its name there, so changes stay tied to the right
/// cell however the table is sorted or moved. Drawn in the app's colours, light or dark.
/// </summary>
public sealed partial class ListDialog
{
    private readonly DataGridView _grid;
    private LabelData? _data;                                              // the list as its file has it; null for a new list
    private readonly Dictionary<(int Row, string Column), string> _edits = []; // typed-in cells, by file row and column
    private bool _reshaped;                                                // rows, their order or the columns changed
    private Dictionary<(int Row, string Column), string> _editsAtFill = []; // the typed cells the list came with
    private const int TickColumn = 0, NumberColumn = 1, FirstDataColumn = 2;

    private DataGridView BuildGrid()
    {
        var grid = new TickGrid
        {
            Margin = Padding.Empty, BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false, RowHeadersVisible = false, MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.CellSelect, EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            BackgroundColor = Theme.Card, GridColor = Theme.Border, EnableHeadersVisualStyles = false,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, Font = Font,
        };
        grid.RowTemplate.Height = Font.Height + S(12);
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Card, ForeColor = Theme.Text, SelectionBackColor = Theme.Checked.Blend(Theme.Card),
            SelectionForeColor = Theme.Text, Padding = new Padding(S(6), 0, S(6), 0), Font = Font,
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Surface, ForeColor = Theme.TextSecondary, SelectionBackColor = Theme.Surface,
            SelectionForeColor = Theme.TextSecondary, Padding = new Padding(S(6), S(6), S(6), S(6)), Font = Font,
        };
        grid.HandleCreated += (_, _) => WindowStyling.DarkScrollBars(grid);
        grid.CellPainting += PaintTick;
        grid.CellMouseClick += (_, e) =>
        {
            if (e.RowIndex < 0) return;
            if (e.Button == MouseButtons.Right) RowMenu(e.RowIndex, e.ColumnIndex).Show(Cursor.Position);
            else if (e.ColumnIndex is TickColumn or NumberColumn) Toggle(e.RowIndex);
        };
        // A left click on a column's name sorts by it; a right click opens its menu. (Renaming by a double click
        // sorted the column too: a double click is two clicks first.)
        grid.ColumnHeaderMouseClick += (_, e) =>
        {
            if (e.ColumnIndex < FirstDataColumn) return;
            if (e.Button == MouseButtons.Left) SortBy(e.ColumnIndex);
            else if (e.Button == MouseButtons.Right) ColumnMenu(e.ColumnIndex).Show(Cursor.Position);
        };
        grid.SpacePressed += Toggle;
        grid.DeletePressed += DeleteRows;
        grid.MovePressed += MoveRow;
        grid.CellEndEdit += (_, e) => CellEdited(e.RowIndex, e.ColumnIndex);
        return grid;
    }

    /// <summary>The list's column names, as the table has them now.</summary>
    private List<string> Columns => [.. _grid.Columns.Cast<DataGridViewColumn>().Skip(FirstDataColumn).Select(c => c.HeaderText)];

    /// <summary>A row's values, in column order.</summary>
    private string[] RowValues(int row) =>
        [.. _grid.Rows[row].Cells.Cast<DataGridViewCell>().Skip(FirstDataColumn).Select(c => c.Value as string ?? "")];

    /// <summary>Whether there is anything not in the file: a changed shape or typed cells.</summary>
    private bool Unsaved => _reshaped || _edits.Count > 0;

    /// <summary>
    /// Whether anything changed since the list was put in the table. Typed cells the label already had are not
    /// lost by cancelling (the label keeps them), so only these are worth asking about.
    /// </summary>
    private bool ChangedHere => _reshaped || _edits.Count != _editsAtFill.Count
        || _edits.Any(e => !_editsAtFill.TryGetValue(e.Key, out var v) || v != e.Value);

    /// <summary>Puts a list in the table: its columns, its rows with the changes laid over them, the ticks.</summary>
    private void Fill(string? file, LabelData data, DataEdits? edits, IReadOnlyList<int> chosen)
    {
        File = file;
        _data = data;
        _reshaped = false;
        _edits.Clear();
        foreach (var e in edits ?? new DataEdits([]))
            if (e.Row < data.Rows.Count && data.Columns.FirstOrDefault(c => c.Equals(e.Column, StringComparison.OrdinalIgnoreCase)) is { } name)
                _edits[(e.Row, name)] = e.Value;
        _editsAtFill = new(_edits);

        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Width = S(40), ReadOnly = true, Resizable = DataGridViewTriState.False });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "#", ReadOnly = true, Width = S(48), Resizable = DataGridViewTriState.False, SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { ForeColor = Theme.TextSecondary, Alignment = DataGridViewContentAlignment.MiddleRight },
        });
        foreach (string column in data.Columns) AddGridColumn(column, fileName: column);

        var ticked = chosen.ToHashSet();
        for (int r = 0; r < data.Rows.Count; r++)
        {
            object[] values = [ticked.Contains(r), r + 1, .. data.Columns.Select(c => _edits.GetValueOrDefault((r, c)) ?? data.Rows[r][c])];
            _grid.Rows[_grid.Rows.Add(values)].Tag = r;
            StyleRow(r);
        }
        FitColumns();
        _grid.ResumeLayout();
        FillCopiesChoice();
        UpdateSummary();
    }

    /// <summary>A new, empty list: one column and one empty row to start typing in (not yet a change).</summary>
    private void FillNew()
    {
        Fill(null, LabelData.FromRecords([[Strings.ListFirstColumn]]), null, []);
        _data = null;
        _grid.Columns[FirstDataColumn].Tag = null; // not a column of any file
        _grid.Rows.Add(true, 1, "");
        UpdateSummary();
    }

    /// <summary>Adds a column at the end; <paramref name="fileName"/> is its name in the file, null for a new one.</summary>
    private DataGridViewColumn AddGridColumn(string name, string? fileName)
    {
        var column = new DataGridViewTextBoxColumn
        {
            HeaderText = name, Name = name, MinimumWidth = S(60), SortMode = DataGridViewColumnSortMode.Programmatic, Tag = fileName,
        };
        _grid.Columns.Add(column);
        return column;
    }

    /// <summary>Columns as wide as their widest text (the first 500 rows), within reason.</summary>
    private void FitColumns()
    {
        int pad = S(6) * 2 + S(22); // the cell's padding and room for the sort arrow
        for (int c = FirstDataColumn; c < _grid.Columns.Count; c++)
        {
            int widest = TextRenderer.MeasureText(_grid.Columns[c].HeaderText, Font).Width;
            for (int r = 0; r < Math.Min(500, _grid.RowCount); r++)
                widest = Math.Max(widest, TextRenderer.MeasureText(_grid.Rows[r].Cells[c].Value as string ?? "", Font).Width);
            _grid.Columns[c].Width = Math.Clamp(widest + pad, S(80), S(320));
        }
        FillLast();
    }

    /// <summary>The last column takes the room left, so the table reaches the window's right side.</summary>
    private void FillLast()
    {
        var last = _grid.Columns.GetLastColumn(DataGridViewElementStates.None, DataGridViewElementStates.None);
        foreach (DataGridViewColumn c in _grid.Columns)
            if (c.Index >= FirstDataColumn)
                c.AutoSizeMode = c == last ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.None;
    }

    private bool IsTicked(int row) => _grid.Rows[row].Cells[TickColumn].Value is true;

    /// <summary>
    /// An unticked row in quiet text; a changed cell (typed in, while the row and column are still the file's)
    /// tinted, with what the file says as its tip.
    /// </summary>
    private void StyleRow(int row)
    {
        var gridRow = _grid.Rows[row];
        bool ticked = IsTicked(row);
        for (int c = FirstDataColumn; c < _grid.Columns.Count; c++)
        {
            var cell = gridRow.Cells[c];
            bool changed = gridRow.Tag is int fileRow && _grid.Columns[c].Tag is string name && _edits.ContainsKey((fileRow, name));
            cell.Style.ForeColor = ticked ? Theme.Text : Theme.TextDisabled;
            cell.Style.BackColor = changed ? Theme.Accent.WithAlpha(Theme.IsDark ? 60 : 36).Blend(Theme.Card) : Theme.Card;
            cell.ToolTipText = changed ? string.Format(Strings.ListEditedTip, _data!.Rows[(int)gridRow.Tag!][(string)_grid.Columns[c].Tag!]) : "";
        }
    }

    /// <summary>The tick column drawn as the app's own check box: an accent square with a tick, or an empty frame.</summary>
    private void PaintTick(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != TickColumn || e.Graphics is not { } g) return;
        e.PaintBackground(e.CellBounds, false);
        e.Handled = true;
        if (e.RowIndex < 0) return; // the header: empty
        int size = Math.Max(S(16), (int)(Font.Height * 0.85f)); // grows with the text, as the rows do
        var box = new RectangleF(e.CellBounds.X + (e.CellBounds.Width - size) / 2f, e.CellBounds.Y + (e.CellBounds.Height - size) / 2f, size, size);
        float radius = S(3);
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (e.Value is true)
        {
            Theme.FillRounded(g, Theme.Accent, box, radius);
            using var pen = new Pen(Theme.OnAccent, Math.Max(1.5f, size / 9f))
                { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            g.DrawLines(pen, [new PointF(box.X + size * 0.25f, box.Y + size * 0.52f), new PointF(box.X + size * 0.43f, box.Y + size * 0.7f),
                new PointF(box.X + size * 0.76f, box.Y + size * 0.32f)]);
        }
        else
        {
            Theme.FillRounded(g, Theme.Input, box, radius);
            Theme.DrawRounded(g, Theme.TextSecondary, box, radius);
        }
        g.SmoothingMode = smoothing;
    }

    /// <summary>
    /// The table, with keys of its own while no cell is open for typing: Space ticks the row, Delete deletes the
    /// chosen rows, Alt+Up and Alt+Down move the row. Caught before the table sees them: it would otherwise
    /// start typing a space into the cell. While a cell is open, they are typed as usual.
    /// </summary>
    private sealed class TickGrid : DataGridView
    {
        public event Action<int>? SpacePressed;
        public event Action? DeletePressed;
        public event Action<int>? MovePressed;

        protected override bool ProcessKeyEventArgs(ref Message m)
        {
            const int KeyDown = 0x0100, Char = 0x0102;
            if (m.Msg is KeyDown or Char && (int)m.WParam == ' ' && !IsCurrentCellInEditMode
                && ModifierKeys == Keys.None && CurrentCell is { } cell)
            {
                if (m.Msg == KeyDown) SpacePressed?.Invoke(cell.RowIndex);
                return true;
            }
            return base.ProcessKeyEventArgs(ref m);
        }

        protected override bool ProcessDataGridViewKey(KeyEventArgs e)
        {
            if (!IsCurrentCellInEditMode)
            {
                switch (e.KeyData)
                {
                    case Keys.Delete: DeletePressed?.Invoke(); return true;
                    case Keys.Alt | Keys.Up: MovePressed?.Invoke(-1); return true;
                    case Keys.Alt | Keys.Down: MovePressed?.Invoke(+1); return true;
                }
            }
            return base.ProcessDataGridViewKey(e);
        }
    }
}
