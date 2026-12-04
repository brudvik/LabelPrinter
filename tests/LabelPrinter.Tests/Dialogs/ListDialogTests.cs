using System.Runtime.InteropServices;

namespace LabelPrinter.Tests;

/// <summary>The list window: rows start as chosen, Space ticks a row off and on, a typed cell is kept as a change.</summary>
public class ListDialogTests
{
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    private static LabelData Jam() => LabelData.Parse("Produkt;Pris\nBlåbær;49,90\nJordbær;45,00\nMulte;89,00");

    private static ListDialog Dialog(IReadOnlyList<int> chosen, DataEdits? edits = null) =>
        new("syltetøy.csv", Jam(), edits, chosen, () => null,
            (_, _) => throw new InvalidOperationException("no preview in this test"), (_, rows) => rows.Count);

    private static DataGridView Grid(Control root) =>
        root.Controls.Cast<Control>().Select(c => c as DataGridView ?? Grid(c)).FirstOrDefault(g => g is not null)!;

    [Fact]
    public void Rows_start_as_chosen_and_space_ticks_one_off_and_on() => UiThread.Run(() =>
    {
        using var dialog = Dialog([0, 2]);
        dialog.Show();
        Application.DoEvents();
        Assert.Equal([0, 2], dialog.Chosen);

        var grid = Grid(dialog);
        grid.CurrentCell = grid.Rows[1].Cells[2];
        void Space() { SendMessage(grid.Handle, 0x0100, 0x20, 0); SendMessage(grid.Handle, 0x0101, 0x20, 0); Application.DoEvents(); }
        Space();
        Assert.Equal([0, 1, 2], dialog.Chosen);
        Assert.False(grid.IsCurrentCellInEditMode);
        Space();
        Assert.Equal([0, 2], dialog.Chosen);
    });

    [Fact]
    public void A_typed_cell_is_a_change_and_typing_the_files_value_again_takes_it_back() => UiThread.Run(() =>
    {
        using var dialog = Dialog([0, 1, 2]);
        dialog.Show();
        Application.DoEvents();
        var grid = Grid(dialog);

        void Type(string value)
        {
            grid.CurrentCell = grid.Rows[0].Cells["Pris"];
            grid.BeginEdit(selectAll: true);
            grid.EditingControl!.Text = value;
            grid.EndEdit();
        }
        Type("59,90");
        Assert.Equal(new DataEdits([new(0, "Pris", "59,90")]), dialog.Edits);
        Type("49,90");
        Assert.Null(dialog.Edits);
    });

    [Fact]
    public void Earlier_changes_show_in_the_table() => UiThread.Run(() =>
    {
        using var dialog = Dialog([0, 1, 2], new DataEdits([new(2, "pris", "99,00")]));
        dialog.Show();
        Application.DoEvents();
        Assert.Equal("99,00", Grid(dialog).Rows[2].Cells["Pris"].Value);
        Assert.Equal(new DataEdits([new(2, "Pris", "99,00")]), dialog.Edits);
    });
}
