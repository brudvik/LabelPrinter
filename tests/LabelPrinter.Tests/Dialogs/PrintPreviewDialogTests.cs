using System.Runtime.InteropServices;

namespace LabelPrinter.Tests;

/// <summary>Printing a job again: every label starts chosen, a click takes one out or puts it back.</summary>
public class PrintPreviewDialogTests
{
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    private static PrintRun Run(int total)
    {
        var scenes = Enumerable.Range(1, total)
            .Select(n => new LabelScene(40, 30, Invert: false, Border: false,
                [new SceneText(new RectangleF(2, 2, 36, 26), 0, n.ToString(), "Arial", true, 12, true, StringAlignment.Center, StringAlignment.Center)]))
            .ToList();
        return new PrintRun(40, 30, scenes, total, null, 1, UsesCounter: true);
    }

    /// <summary>The dialog's grid of labels (a private class: found by its name).</summary>
    private static Control? Grid(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c.GetType().Name == "LabelGrid") return c;
            if (Grid(c) is { } inside) return inside;
        }
        return null;
    }

    [Fact]
    public void Clicking_a_label_leaves_it_out_and_clicking_again_puts_it_back() => UiThread.Run(() =>
    {
        using var dialog = new PrintPreviewDialog(Run(2), choose: true);
        dialog.Show();
        Application.DoEvents();
        Assert.Equal([0, 1], dialog.Chosen);

        var grid = Grid(dialog)!;
        // Room for three labels a row, the row centred: two labels start 96 px in, 200 px wide each.
        int x = grid.LogicalToDeviceUnits(150), y = grid.LogicalToDeviceUnits(40);
        var at = (IntPtr)((y << 16) | x);
        void Click() { SendMessage(grid.Handle, 0x0201, 1, at); SendMessage(grid.Handle, 0x0202, 0, at); }

        Click();
        Assert.Equal([1], dialog.Chosen);
        Click();
        Assert.Equal([0, 1], dialog.Chosen);
    });

    [Fact]
    public void An_ordinary_preview_prints_every_label() => UiThread.Run(() =>
    {
        using var dialog = new PrintPreviewDialog(Run(3));
        Assert.Equal([0, 1, 2], dialog.Chosen);
    });
}
