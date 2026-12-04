namespace LabelPrinter.Tests;

/// <summary>Elements on the clipboard: written and read back whole, and placed when pasted.</summary>
public class ElementClipboardTests
{
    private static LabelElement Box(float x, float y, int group = 0) =>
        new ShapeElement { Shape = ShapeKind.Rectangle, Rounded = true, Group = group }.Placed(new RectangleF(x, y, 4, 4), 0);

    [Fact]
    public void Elements_come_back_from_the_clipboard_as_they_were()
    {
        LabelElement[] elements = [new TextElement { Text = "Hei æøå", Bold = false }.Placed(new RectangleF(1, 2, 3, 4), 90), Box(5, 5)];
        var back = ElementClipboard.Read(ElementClipboard.Write(elements));
        Assert.NotNull(back);
        Assert.Equal(elements, back);
    }

    [Fact]
    public void Something_else_on_the_clipboard_is_no_elements()
    {
        Assert.Null(ElementClipboard.Read("hello"));
        Assert.Null(ElementClipboard.Read("[]"));
        Assert.Null(ElementClipboard.Read(null));
    }

    [Fact]
    public void A_paste_onto_its_own_place_moves_down_and_right()
    {
        var placed = ElementClipboard.Placed([Box(5, 5)], [Box(5, 5)], new SizeF(40, 30));
        Assert.Equal(7m, placed[0].X);
        Assert.Equal(7m, placed[0].Y);
        var elsewhere = ElementClipboard.Placed([Box(1, 1)], [Box(5, 5)], new SizeF(40, 30));
        Assert.Equal(5m, elsewhere[0].X);
    }

    [Fact]
    public void A_pasted_group_is_a_new_group_and_hidden_elements_show()
    {
        var placed = ElementClipboard.Placed([Box(0, 0, group: 1)], [Box(10, 10, group: 1), Box(15, 10, group: 1) with { Hidden = true }], new SizeF(40, 30));
        Assert.All(placed, e => Assert.Equal(2, e.Group));
        Assert.All(placed, e => Assert.False(e.Hidden));
    }
}
