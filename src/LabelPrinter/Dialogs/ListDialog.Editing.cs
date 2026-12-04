using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// Editing in the list window: ticking rows, searching, typing in cells, adding, deleting, moving and sorting
/// rows, and adding, renaming and deleting columns. Typing in a cell of the file's is a change that can be
/// laid over the file; everything else changes the list's shape and must be saved (see <see cref="_reshaped"/>).
/// </summary>
public sealed partial class ListDialog
{
    private int _sortedColumn = -1;   // the column last sorted by, to sort the other way when clicked again
    private bool _sortedDown;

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

    /// <summary>
    /// A cell was typed in. In a row and column of the file's: kept as a change if it now differs from the file,
    /// forgotten if it is back. In a new row or column it is part of the new shape.
    /// </summary>
    private void CellEdited(int row, int column)
    {
        if (row < 0 || column < FirstDataColumn) return;
        string value = _grid.Rows[row].Cells[column].Value as string ?? "";
        if (_grid.Rows[row].Tag is int fileRow && _grid.Columns[column].Tag is string name && _data is not null)
        {
            if (value == _data.Rows[fileRow][name]) _edits.Remove((fileRow, name));
            else _edits[(fileRow, name)] = value;
        }
        else if (value.Length > 0)
        {
            _reshaped = true;
        }
        StyleRow(row);
        UpdateSummary();
    }

    /// <summary>Something changed the list's shape: it must be saved before it is used.</summary>
    private void Reshaped()
    {
        _reshaped = true;
        for (int r = 0; r < _grid.RowCount; r++) _grid.Rows[r].Cells[NumberColumn].Value = r + 1;
        UpdateSummary();
    }

    /// <summary>A new, ticked, empty row under the chosen one (or at the end), its first cell open for typing.</summary>
    private void AddRow()
    {
        if (_grid.Columns.Count <= FirstDataColumn) return;
        _grid.EndEdit();
        int at = _grid.CurrentCell is { } cell ? cell.RowIndex + 1 : _grid.RowCount;
        _grid.Rows.Insert(at, [true, at + 1, .. Enumerable.Repeat("", _grid.Columns.Count - FirstDataColumn)]);
        _grid.Rows[at].Tag = null; // not a row of the file
        StyleRow(at);
        Reshaped();
        _grid.CurrentCell = _grid.Rows[at].Cells[FirstDataColumn];
        _grid.BeginEdit(selectAll: true);
    }

    /// <summary>Deletes the rows with a chosen cell; typed changes in them go with them.</summary>
    private void DeleteRows()
    {
        _grid.EndEdit();
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().OrderDescending().ToList();
        if (rows.Count == 0) return;
        if (rows.Count > 1 && !MessageDialog.Confirm(this, string.Format(Strings.ListDeleteRowsText, rows.Count), Strings.ListTitle,
                Strings.ListDeleteRows, Strings.Cancel, DialogKind.Warning))
            return;
        foreach (int r in rows)
        {
            if (_grid.Rows[r].Tag is int fileRow)
                foreach (var key in _edits.Keys.Where(k => k.Row == fileRow).ToList()) _edits.Remove(key);
            _grid.Rows.RemoveAt(r);
        }
        Reshaped();
    }

    /// <summary>Moves the chosen row one place up (−1) or down (+1), keeping the same cell chosen.</summary>
    private void MoveRow(int by)
    {
        if (_grid.CurrentCell is not { } cell) return;
        _grid.EndEdit();
        int from = cell.RowIndex, to = from + by, column = cell.ColumnIndex;
        if (to < 0 || to >= _grid.RowCount) return;
        var row = _grid.Rows[from];
        _grid.Rows.RemoveAt(from);
        _grid.Rows.Insert(to, row);
        ClearSortArrow();
        Reshaped();
        _grid.CurrentCell = _grid.Rows[to].Cells[column];
    }

    /// <summary>
    /// Sorts the rows by a column, as a person expects (numbers by size, dates by time, text alphabetically);
    /// clicked again, the other way. Ticks and changes go with their rows.
    /// </summary>
    private void SortBy(int column) => SortBy(column, down: column == _sortedColumn && !_sortedDown);

    /// <summary>Sorts the rows by a column, up (A to Z, smallest first) or <paramref name="down"/>.</summary>
    private void SortBy(int column, bool down)
    {
        _grid.EndEdit();
        _sortedDown = down;
        _sortedColumn = column;
        var culture = CultureInfo.CurrentCulture;
        // A stable sort by the place each row has now, so rows with the same value keep their order.
        var rows = _grid.Rows.Cast<DataGridViewRow>().Select((r, i) => (Row: r, At: i)).ToList();
        rows.Sort((a, b) =>
        {
            int order = ListSort.Compare(a.Row.Cells[column].Value as string, b.Row.Cells[column].Value as string, culture, down);
            return order != 0 ? order : a.At.CompareTo(b.At);
        });
        _grid.Rows.Clear();
        foreach (var (row, _) in rows) _grid.Rows.Add(row);
        ClearSortArrow();
        _grid.Columns[column].HeaderCell.SortGlyphDirection = down ? SortOrder.Descending : SortOrder.Ascending;
        Reshaped();
    }

    private void ClearSortArrow()
    {
        foreach (DataGridViewColumn c in _grid.Columns) c.HeaderCell.SortGlyphDirection = SortOrder.None;
    }

    /// <summary>Asks for a name and adds a column of empty cells at the end.</summary>
    private void AddColumn()
    {
        if (AskColumnName(Strings.ListAddColumn, "", null) is not string name) return;
        _grid.EndEdit();
        var column = AddGridColumn(name, fileName: null);
        foreach (DataGridViewRow row in _grid.Rows) row.Cells[column.Index].Value = "";
        column.Width = Math.Max(S(120), TextRenderer.MeasureText(name, Font).Width + S(34));
        FillLast();
        Reshaped();
    }

    /// <summary>
    /// Renames the chosen column (from the ribbon; its menu names the column). A label using the old name as
    /// {name} must be changed too.
    /// </summary>
    private void RenameColumn() { if (_grid.CurrentCell is { ColumnIndex: >= FirstDataColumn } cell) RenameColumn(cell.ColumnIndex); }

    private void RenameColumn(int column)
    {
        string old = _grid.Columns[column].HeaderText;
        if (AskColumnName(Strings.ListRenameColumn, old, column) is not string name || name == old) return;
        _grid.Columns[column].HeaderText = _grid.Columns[column].Name = name;
        Reshaped();
    }

    /// <summary>Deletes the chosen column, after asking when it has anything in it.</summary>
    private void DeleteColumn() { if (_grid.CurrentCell is { ColumnIndex: >= FirstDataColumn } cell) DeleteColumn(cell.ColumnIndex); }

    private void DeleteColumn(int index)
    {
        if (_grid.Columns.Count <= FirstDataColumn + 1) return; // a list keeps one column
        var column = _grid.Columns[index];
        bool hasData = _grid.Rows.Cast<DataGridViewRow>().Any(r => (r.Cells[column.Index].Value as string)?.Length > 0);
        if (hasData && !MessageDialog.Confirm(this, string.Format(Strings.ListDeleteColumnText, column.HeaderText), Strings.ListTitle,
                Strings.ListDeleteColumn, Strings.Cancel, DialogKind.Warning))
            return;
        if (column.Tag is string fileName)
            foreach (var key in _edits.Keys.Where(k => k.Column == fileName).ToList()) _edits.Remove(key);
        _grid.Columns.Remove(column);
        FillLast();
        Reshaped();
    }

    /// <summary>A column's menu (a right click on its name): sorting, renaming, adding and deleting.</summary>
    private ContextMenuStrip ColumnMenu(int column)
    {
        var menu = new ContextMenuStrip { Font = Font, ImageScalingSize = new Size(IconPx, IconPx) };
        ToolStripMenuItem Item(string text, IconGlyph glyph, Action click) =>
            new(text, Icons.Render(glyph, IconPx, Theme.Text), (_, _) => click());
        menu.Items.AddRange([
            Item(Strings.ListSortUp, Icons.ArrowUp, () => SortBy(column, down: false)),
            Item(Strings.ListSortDown, Icons.ArrowDown, () => SortBy(column, down: true)),
            new ToolStripSeparator(),
            Item(Strings.ListRenameColumn + "…", Icons.Rename, () => RenameColumn(column)),
            Item(Strings.ListAddColumn + "…", Icons.ColumnAdd, AddColumn),
            Item(Strings.ListDeleteColumn, Icons.ColumnDelete, () => DeleteColumn(column)),
        ]);
        menu.Items[^1].Enabled = _grid.Columns.Count > FirstDataColumn + 1;
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose); // after the clicked item has run
        return menu;
    }

    /// <summary>Asks for a column name: not blank, and not one another column has. Null if cancelled.</summary>
    private string? AskColumnName(string caption, string initial, int? column)
    {
        string? Problem(string name) =>
            name.Length == 0 ? Strings.ListColumnNameEmpty
            : Columns.Where((_, i) => i + FirstDataColumn != column).Any(c => c.Equals(name, StringComparison.OrdinalIgnoreCase))
                ? Strings.ListColumnNameTaken : null;
        using var prompt = new TextPromptDialog(caption, Strings.ListColumnNamePrompt, Strings.ListColumnNameHint, Strings.ListColumnNameOk, initial, Problem);
        return prompt.ShowDialog(this) == DialogResult.OK ? prompt.Value : null;
    }
}
