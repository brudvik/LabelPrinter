using System.Reflection;

namespace LabelPrinter.Tests;

/// <summary>
/// Building a list in the list window: rows added, moved, sorted and deleted, ticks and typed changes following
/// their rows, a new list, and saving it as a CSV file that reads back as shown.
/// </summary>
public class ListDialogEditingTests
{
    private static LabelData Jam() => LabelData.Parse("Produkt;Pris\nBlåbær;49,90\nJordbær;145,00\nMulte;9,00");

    private static ListDialog Dialog(string? file, LabelData? data, IReadOnlyList<int> chosen) =>
        new(file, data, null, chosen, null, () => null,
            (_, _, _) => throw new InvalidOperationException("no preview in this test"), (_, rows, _) => rows.Count);

    private static DataGridView Grid(Control root) =>
        root.Controls.Cast<Control>().Select(c => c as DataGridView ?? Grid(c)).FirstOrDefault(g => g is not null)!;

    private static IEnumerable<Control> All(Control root) => root.Controls.Cast<Control>().SelectMany(c => All(c).Prepend(c));

    private static ToolStripItem Tool(Control root, string text) =>
        All(root).OfType<ToolStrip>().SelectMany(t => t.Items.Cast<ToolStripItem>()).First(i => i.ToolTipText == text);

    private static void Call(ListDialog dialog, string method, params object[] args) =>
        typeof(ListDialog).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance, [.. args.Select(a => a.GetType())])!
            .Invoke(dialog, args);

    private static string[] Products(DataGridView grid) =>
        [.. grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells["Produkt"].Value as string ?? "")];

    private static (ListDialog Dialog, DataGridView Grid) Shown(string? file, LabelData? data, IReadOnlyList<int> chosen)
    {
        var dialog = Dialog(file, data, chosen);
        dialog.Show();
        Application.DoEvents();
        return (dialog, Grid(dialog));
    }

    [Fact]
    public void Sorting_by_a_price_orders_by_size_and_the_ticks_go_with_their_rows() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown("syltetøy.csv", Jam(), [1]); // Jordbær ticked
        using var _ = dialog;
        Call(dialog, "SortBy", grid.Columns["Pris"]!.Index);
        Assert.Equal(["Multe", "Blåbær", "Jordbær"], Products(grid));
        Assert.Equal([2], dialog.Chosen);
        Call(dialog, "SortBy", grid.Columns["Pris"]!.Index); // again: the other way
        Assert.Equal(["Jordbær", "Blåbær", "Multe"], Products(grid));
        Assert.Equal([0], dialog.Chosen);
    });

    [Fact]
    public void A_columns_menu_sorts_it_either_way_without_a_second_click_turning_it() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown("syltetøy.csv", Jam(), [0, 1, 2]);
        using var _ = dialog;
        int price = grid.Columns["Pris"]!.Index;
        ContextMenuStrip Menu() => (ContextMenuStrip)typeof(ListDialog)
            .GetMethod("ColumnMenu", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, [price])!;
        using (var menu = Menu()) menu.Items[1].PerformClick(); // largest first
        Assert.Equal(["Jordbær", "Blåbær", "Multe"], Products(grid));
        using (var menu = Menu()) menu.Items[1].PerformClick(); // again: still largest first
        Assert.Equal(["Jordbær", "Blåbær", "Multe"], Products(grid));
        using (var menu = Menu()) menu.Items[0].PerformClick();
        Assert.Equal(["Multe", "Blåbær", "Jordbær"], Products(grid));
    });

    [Fact]
    public void A_rows_menu_acts_on_the_chosen_rows_or_the_one_clicked() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown("syltetøy.csv", Jam(), [0, 1, 2]);
        using var _ = dialog;
        ContextMenuStrip Menu(int row) => (ContextMenuStrip)typeof(ListDialog)
            .GetMethod("RowMenu", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, [row, 2])!;

        // Two rows chosen, the click inside them: both are unticked, and they cannot be moved as one.
        grid.CurrentCell = grid.Rows[0].Cells["Produkt"];
        grid.Rows[1].Cells["Produkt"].Selected = true;
        using (var menu = Menu(1))
        {
            Assert.Equal(Strings.ListUntickRows, menu.Items[0].Text);
            Assert.Equal(Strings.ListDeleteRows, menu.Items[3].Text);
            Assert.False(menu.Items[^1].Enabled);
            menu.Items[0].PerformClick();
        }
        Assert.Equal([2], dialog.Chosen);

        // A click outside them chooses the clicked row alone.
        using (var menu = Menu(2))
        {
            Assert.Equal(Strings.ListDeleteRow, menu.Items[3].Text);
            Assert.False(menu.Items[^1].Enabled); // the last row cannot go further down
            menu.Items[^2].PerformClick();       // up
        }
        Assert.Equal(["Blåbær", "Multe", "Jordbær"], Products(grid));
        using (var menu = Menu(0)) menu.Items[3].PerformClick(); // delete
        Assert.Equal(["Multe", "Jordbær"], Products(grid));
    });

    [Fact]
    public void A_row_moves_up_and_down_and_is_deleted() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown("syltetøy.csv", Jam(), [0, 1, 2]);
        using var _ = dialog;
        grid.CurrentCell = grid.Rows[2].Cells["Produkt"];
        Tool(dialog, Strings.ListMoveUp).PerformClick();
        Assert.Equal(["Blåbær", "Multe", "Jordbær"], Products(grid));
        Assert.Equal("Multe", grid.CurrentCell!.Value); // the same cell stays chosen, to move it again
        Tool(dialog, Strings.ListMoveDown).PerformClick();
        Assert.Equal(["Blåbær", "Jordbær", "Multe"], Products(grid));

        grid.ClearSelection();
        grid.CurrentCell = grid.Rows[0].Cells["Produkt"];
        Tool(dialog, Strings.ListDeleteRows).PerformClick();
        Assert.Equal(["Jordbær", "Multe"], Products(grid));
        Assert.Equal(1, grid.Rows[0].Cells[1].Value); // numbered again
    });

    [Fact]
    public void An_added_row_is_ticked_and_an_empty_one_is_left_out() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown("syltetøy.csv", Jam(), []);
        using var _ = dialog;
        grid.CurrentCell = grid.Rows[0].Cells["Produkt"];
        Tool(dialog, Strings.ListAddRow).PerformClick();
        Assert.Equal(4, grid.RowCount);
        Assert.True(grid.IsCurrentCellInEditMode);
        grid.EndEdit();
        Assert.Empty(dialog.Chosen); // still empty: not a row of the list

        grid.CurrentCell = grid.Rows[1].Cells["Produkt"];
        grid.BeginEdit(selectAll: true);
        grid.EditingControl!.Text = "Rips";
        grid.EndEdit();
        Assert.Equal([1], dialog.Chosen);
        Assert.Null(dialog.Edits); // a new row is not a change laid over the file
    });

    [Fact]
    public void A_built_list_saves_as_csv_and_reads_back_as_shown() => UiThread.Run(() =>
    {
        string folder = Directory.CreateTempSubdirectory("listsave").FullName;
        try
        {
            string path = Path.Combine(folder, "syltetøy.csv");
            File.WriteAllText(path, "Produkt;Pris\nBlåbær;49,90\nJordbær;145,00\nMulte;9,00");
            var (dialog, grid) = Shown(path, LabelData.Load(path), [0, 2]);
            using var _ = dialog;
            Call(dialog, "SortBy", grid.Columns["Produkt"]!.Index);
            grid.CurrentCell = grid.Rows[0].Cells["Pris"];
            grid.BeginEdit(selectAll: true);
            grid.EditingControl!.Text = "55; med \"tilbud\"";
            grid.EndEdit();

            Tool(dialog, Strings.ListSave).PerformClick();
            var saved = LabelData.Load(path);
            Assert.Equal(["Produkt", "Pris"], saved.Columns);
            Assert.Equal(["Blåbær", "Jordbær", "Multe"], saved.Rows.Select(r => r["Produkt"]));
            Assert.Equal("55; med \"tilbud\"", saved.Rows[0]["Pris"]);
            Assert.Null(dialog.Edits); // in the file now
            Assert.True(dialog.Saved);
            Assert.Equal([0, 2], dialog.Chosen);
        }
        finally { Directory.Delete(folder, recursive: true); }
    });

    [Fact]
    public void A_new_list_starts_with_one_column_and_one_empty_ticked_row() => UiThread.Run(() =>
    {
        var (dialog, grid) = Shown(null, null, []);
        using var _ = dialog;
        Assert.Null(dialog.File);
        Assert.Equal(1, grid.RowCount);
        Assert.Equal(Strings.ListFirstColumn, grid.Columns[2].HeaderText);
        Assert.Empty(dialog.Chosen);
        Assert.Null(dialog.Edits);
    });
}
