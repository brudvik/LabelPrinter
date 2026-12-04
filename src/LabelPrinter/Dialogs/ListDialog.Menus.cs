namespace LabelPrinter;

/// <summary>
/// The list window's right-click menus: a column's (on its name) for sorting, renaming, adding and deleting,
/// and a row's (on any of its cells) for a new row, deleting, moving and ticking. Each menu does what the
/// ribbon's commands do, for the column or rows clicked.
/// </summary>
public sealed partial class ListDialog
{
    /// <summary>A column's menu (a right click on its name): sorting, renaming, adding and deleting.</summary>
    private ContextMenuStrip ColumnMenu(int column)
    {
        var menu = NewMenu();
        menu.Items.AddRange([
            MenuItem(Strings.ListSortUp, Icons.ArrowUp, () => SortBy(column, down: false)),
            MenuItem(Strings.ListSortDown, Icons.ArrowDown, () => SortBy(column, down: true)),
            new ToolStripSeparator(),
            MenuItem(Strings.ListRenameColumn + "…", Icons.Rename, () => RenameColumn(column)),
            MenuItem(Strings.ListAddColumn + "…", Icons.ColumnAdd, AddColumn),
            MenuItem(Strings.ListDeleteColumn, Icons.ColumnDelete, () => DeleteColumn(column)),
        ]);
        menu.Items[^1].Enabled = _grid.Columns.Count > FirstDataColumn + 1; // a list keeps one column
        return menu;
    }

    /// <summary>
    /// A row's menu (a right click on one of its cells): a new row under it, deleting, moving, and ticking or
    /// unticking. A click outside the chosen cells chooses the clicked one first, as Excel does, so the menu
    /// acts on what was clicked; a click inside them keeps them, to act on all those rows.
    /// </summary>
    private ContextMenuStrip RowMenu(int row, int column)
    {
        _grid.EndEdit();
        var cell = _grid.Rows[row].Cells[Math.Max(column, FirstDataColumn)];
        if (!_grid.Rows[row].Cells[Math.Max(column, 0)].Selected)
        {
            _grid.ClearSelection();
            _grid.CurrentCell = cell;
        }
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().Order().ToList();
        if (rows.Count == 0) rows = [row];
        bool all = rows.All(IsTicked);

        var menu = NewMenu();
        menu.Items.AddRange([
            MenuItem(all ? Strings.ListUntickRows : Strings.ListTickRows, all ? Icons.Clear : Icons.Checkmark, () => Tick(rows, !all)),
            new ToolStripSeparator(),
            MenuItem(Strings.ListAddRowBelow, Icons.RowAdd, AddRow),
            MenuItem(rows.Count > 1 ? Strings.ListDeleteRows : Strings.ListDeleteRow, Icons.RowDelete, DeleteRows),
            new ToolStripSeparator(),
            MenuItem(Strings.ListMoveUp, Icons.ArrowUp, () => MoveRow(-1)),
            MenuItem(Strings.ListMoveDown, Icons.ArrowDown, () => MoveRow(+1)),
        ]);
        // Moving takes one row at a time, and not past the ends.
        menu.Items[^2].Enabled = rows.Count == 1 && row > 0;
        menu.Items[^1].Enabled = rows.Count == 1 && row < _grid.RowCount - 1;
        return menu;
    }

    /// <summary>Ticks or unticks <paramref name="rows"/>.</summary>
    private void Tick(IEnumerable<int> rows, bool tick)
    {
        foreach (int r in rows)
        {
            _grid.Rows[r].Cells[TickColumn].Value = tick;
            StyleRow(r);
        }
        UpdateSummary();
    }

    /// <summary>An empty menu in the window's font, thrown away once closed (after the clicked item has run).</summary>
    private ContextMenuStrip NewMenu()
    {
        var menu = new ContextMenuStrip { Font = Font, ImageScalingSize = new Size(IconPx, IconPx) };
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        return menu;
    }

    private ToolStripMenuItem MenuItem(string text, IconGlyph glyph, Action click) =>
        new(text, Icons.Render(glyph, IconPx, Theme.Text), (_, _) => click());
}
