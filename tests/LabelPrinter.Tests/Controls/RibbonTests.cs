namespace LabelPrinter.Tests;

/// <summary>The ribbon's groups: their commands keep their places when one is switched on or off.</summary>
public class RibbonTests
{
    [Fact]
    public void Switching_a_command_on_moves_nothing_in_its_group() => UiThread.Run(() =>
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

    private static ToolStripButton Big(string text, Image icon) => new(text, icon)
    {
        DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, TextImageRelation = TextImageRelation.ImageAboveText,
    };

    [Fact]
    public void Big_buttons_show_only_their_icon_while_the_page_does_not_fit_in_one_row() => UiThread.Run(() =>
    {
        using var form = new Form { Width = 2600, Height = 300 };
        var ribbon = new Ribbon(form.Font, new Size(16, 16)) { Dock = DockStyle.Top };
        form.Controls.Add(ribbon);
        using var icon = new Bitmap(24, 24);
        var page = ribbon.AddPage("Page");
        var buttons = Enumerable.Range(0, 12).Select(i => Big($"Long command {i}", icon)).ToArray();
        for (int g = 0; g < 4; g++) page.AddGroup($"Group {g}", buttons[(g * 3)..(g * 3 + 3)]);
        ribbon.Show(0);
        form.Show();
        Application.DoEvents();
        Assert.All(buttons, b => Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, b.DisplayStyle));

        form.Width = 600;
        Application.DoEvents();
        Assert.All(buttons, b => Assert.Equal(ToolStripItemDisplayStyle.Image, b.DisplayStyle));
        Assert.All(buttons, b => Assert.StartsWith("Long command", b.ToolTipText));

        form.Width = 2600;
        Application.DoEvents();
        Assert.All(buttons, b => Assert.Equal(ToolStripItemDisplayStyle.ImageAndText, b.DisplayStyle));
    });
}
