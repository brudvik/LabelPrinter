namespace LabelPrinter.Tests;

/// <summary>A print job's labels, as printing and the print preview both use them.</summary>
public class PrintRunTests
{
    private static LabelScene Content(string text) =>
        new LabelDocument().WithMain(new TextElement { Text = text }, null, null).ToScene(DateTime.Now);

    private static string TextOf(LabelScene scene) => scene.Items.OfType<SceneText>().Single().Text;

    [Fact]
    public void Identical_copies_share_one_label()
    {
        var run = new PrintRun(40, 30, [Content("Hei")], Total: 5, Copies: 5, Rows: 1, FirstCounter: 1, UsesCounter: false, FromList: false);

        Assert.False(run.Varies);
        Assert.Equal("Hei", TextOf(run.SceneAt(4)));
    }

    [Fact]
    public void Varying_labels_are_taken_in_print_order()
    {
        var run = new PrintRun(40, 30, [Content("1"), Content("2"), Content("3")], 3, 1, 3, 1, true, true);

        Assert.True(run.Varies);
        Assert.Equal("3", TextOf(run.SceneAt(2)));
        using var label = run.Render(1);
        Assert.Equal(LabelRenderer.MmToDots(40), label.Width);
    }
}
