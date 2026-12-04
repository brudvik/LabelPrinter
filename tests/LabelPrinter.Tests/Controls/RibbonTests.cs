namespace LabelPrinter.Tests;

/// <summary>The ribbon's groups: their commands keep their places when one is switched on or off.</summary>
public class RibbonTests
{
    /// <summary>Runs <paramref name="test"/> on a thread of its own that windows can live on (STA).</summary>
    private static void OnUiThread(Action test)
    {
        Exception? failed = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { failed = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failed is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
    }

    [Fact]
    public void Switching_a_command_on_moves_nothing_in_its_group() => OnUiThread(() =>
    {
        using var form = new Form { Width = 800, Height = 300 };
        var page = new RibbonPage(form.Font);
        form.Controls.Add(page);
        page.Dock = DockStyle.Fill;
        using var off = new Bitmap(16, 16);
        using var on = new Bitmap(16, 16);
        var buttons = Enumerable.Range(0, 3).Select(i => new ToolStripButton($"b{i}", off)
            { DisplayStyle = ToolStripItemDisplayStyle.Image, CheckOnClick = true }).ToArray();
        var strip = page.AddGroup("Vis", buttons);
        form.Show();
        Application.DoEvents();
        var before = buttons.Select(b => b.Bounds).ToArray();
        var group = strip.Parent!;

        buttons[0].Checked = true;
        buttons[0].Image = on;
        strip.PerformLayout();
        Application.DoEvents();

        Assert.Equal(before, buttons.Select(b => b.Bounds).ToArray());
        Assert.True(strip.Left > 0, $"the commands start at the group's edge: strip {strip.Bounds}, group {group.Bounds}");
    });
}
