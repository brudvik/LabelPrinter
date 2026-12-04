namespace LabelPrinter;

/// <summary>
/// The table of the list window: a tick, the row's number and the list's columns. Cells can be typed in; a
/// changed cell is tinted in the accent colour and its tip shows what the file says. Drawn in the app's
/// colours, light or dark.
/// </summary>
public sealed partial class ListDialog
{
    private readonly DataGridView _grid;
    private LabelData _data = null!;                                       // the list as its file has it
    private readonly Dictionary<(int Row, string Column), string> _edits = []; // changed cells
    private const int TickColumn = 0, NumberColumn = 1, FirstDataColumn = 2;

    private DataGridView BuildGrid()
    {
        var grid = new TickGrid
        {
            Size = new Size(S(900), S(440)), Margin = Padding.Empty, BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false, RowHeadersVisible = false, MultiSelect = false,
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
        grid.CellMouseClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex is TickColumn or NumberColumn) Toggle(e.RowIndex); };
        grid.SpacePressed += Toggle;
        grid.CellEndEdit += (_, e) => CellEdited(e.RowIndex, e.ColumnIndex);
        return grid;
    }

    /// <summary>Puts a list in the table: its columns, its rows with the changes laid over them, the ticks.</summary>
    private void Fill(LabelData data, DataEdits? edits, IReadOnlyList<int> chosen)
    {
        _data = data;
        _edits.Clear();
        foreach (var e in edits ?? new DataEdits([]))
            if (e.Row < data.Rows.Count && data.Columns.Contains(e.Column, StringComparer.OrdinalIgnoreCase))
                _edits[(e.Row, data.Columns.First(c => c.Equals(e.Column, StringComparison.OrdinalIgnoreCase)))] = e.Value;

        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Width = S(40), ReadOnly = true, Resizable = DataGridViewTriState.False });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "#", ReadOnly = true, Width = S(48), Resizable = DataGridViewTriState.False,
            DefaultCellStyle = { ForeColor = Theme.TextSecondary, Alignment = DataGridViewContentAlignment.MiddleRight },
        });
        foreach (string column in data.Columns)
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = column, Name = column, MinimumWidth = S(60) });
        foreach (DataGridViewColumn c in _grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

        var ticked = chosen.ToHashSet();
        for (int r = 0; r < data.Rows.Count; r++)
        {
            var values = new object[data.Columns.Count + FirstDataColumn];
            values[TickColumn] = ticked.Contains(r);
            values[NumberColumn] = r + 1;
            for (int c = 0; c < data.Columns.Count; c++)
                values[c + FirstDataColumn] = _edits.GetValueOrDefault((r, data.Columns[c])) ?? data.Rows[r][data.Columns[c]];
            _grid.Rows.Add(values);
            StyleRow(r);
        }
        // Columns as wide as their widest text (the first 500 rows), within reason. The last does not fill the
        // rest: a changed cell's tint would then reach across the table and read as a chosen row.
        int pad = S(6) * 2 + S(10);
        for (int c = 0; c < data.Columns.Count; c++)
        {
            string column = data.Columns[c];
            int widest = TextRenderer.MeasureText(column, Font).Width;
            for (int r = 0; r < Math.Min(500, _grid.RowCount); r++)
                widest = Math.Max(widest, TextRenderer.MeasureText(_grid.Rows[r].Cells[c + FirstDataColumn].Value as string ?? "", Font).Width);
            _grid.Columns[c + FirstDataColumn].Width = Math.Clamp(widest + pad, S(60), S(320));
        }
        _grid.ResumeLayout();
        UpdateSummary();
    }

    private bool IsTicked(int row) => _grid.Rows[row].Cells[TickColumn].Value is true;

    private void Toggle(int row)
    {
        _grid.Rows[row].Cells[TickColumn].Value = !IsTicked(row);
        StyleRow(row);
        UpdateSummary();
    }

    /// <summary>Ticks or unticks every row the search shows.</summary>
    private void TickShown(bool tick)
    {
        foreach (DataGridViewRow row in _grid.Rows)
            if (row.Visible)
            {
                row.Cells[TickColumn].Value = tick;
                StyleRow(row.Index);
            }
        UpdateSummary();
    }

    /// <summary>Shows only the rows with the search text in a cell (all of them when it is blank).</summary>
    private void ApplySearch()
    {
        string q = _search.Text.Trim();
        _grid.CurrentCell = null; // a hidden row cannot hold the current cell
        foreach (DataGridViewRow row in _grid.Rows)
            row.Visible = q.Length == 0 || row.Cells.Cast<DataGridViewCell>().Skip(FirstDataColumn)
                .Any(c => (c.Value as string)?.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true);
    }

    /// <summary>A cell was typed in: kept as a change if it now differs from the file, forgotten if it is back.</summary>
    private void CellEdited(int row, int column)
    {
        if (row < 0 || column < FirstDataColumn) return;
        string name = _data.Columns[column - FirstDataColumn];
        string value = _grid.Rows[row].Cells[column].Value as string ?? "";
        if (value == _data.Rows[row][name]) _edits.Remove((row, name));
        else _edits[(row, name)] = value;
        StyleRow(row);
        UpdateSummary();
    }

    /// <summary>Puts every changed cell back to what the file says.</summary>
    private void ResetEdits()
    {
        _grid.EndEdit();
        foreach (var (row, column) in _edits.Keys.ToList())
            _grid.Rows[row].Cells[column].Value = _data.Rows[row][column];
        var rows = _edits.Keys.Select(k => k.Row).Distinct().ToList();
        _edits.Clear();
        foreach (int r in rows) StyleRow(r);
        UpdateSummary();
    }

    /// <summary>An unticked row in quiet text; a changed cell tinted, with what the file says as its tip.</summary>
    private void StyleRow(int row)
    {
        bool ticked = IsTicked(row);
        for (int c = FirstDataColumn; c < _grid.Columns.Count; c++)
        {
            var cell = _grid.Rows[row].Cells[c];
            string name = _data.Columns[c - FirstDataColumn];
            bool changed = _edits.ContainsKey((row, name));
            cell.Style.ForeColor = ticked ? Theme.Text : Theme.TextDisabled;
            cell.Style.BackColor = changed ? Theme.Accent.WithAlpha(Theme.IsDark ? 60 : 36).Blend(Theme.Card) : Theme.Card;
            cell.ToolTipText = changed ? string.Format(Strings.ListEditedTip, _data.Rows[row][name]) : "";
        }
    }

    /// <summary>
    /// The table, with Space ticking the row of the chosen cell wherever it is. Caught before the table sees
    /// the key: it would otherwise start typing a space into the cell (typing in a cell starts with a letter,
    /// or F2). A space typed while a cell is open is still a space.
    /// </summary>
    private sealed class TickGrid : DataGridView
    {
        /// <summary>Space was pressed on this row (0-based) while no cell was open for typing.</summary>
        public event Action<int>? SpacePressed;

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
}
