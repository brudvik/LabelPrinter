namespace LabelPrinter.Tests;

/// <summary>A locked element stays put: clicks and selection rectangles go through it.</summary>
public class LockTests
{
    [Fact]
    public void A_click_goes_through_a_locked_element_to_what_lies_under_it()
    {
        var back = new ShapeElement { Shape = ShapeKind.Rectangle, Filled = true }.Placed(new RectangleF(0, 0, 40, 30), 0);
        var text = new TextElement { Text = "x" }.Placed(new RectangleF(5, 5, 10, 5), 0);
        LabelElement[] elements = [text, back with { Locked = true }]; // the locked one on top
        Assert.Equal(0, ElementHit.Topmost(elements, new PointF(8, 7), 0.5f));
        Assert.Equal(-1, ElementHit.Topmost(elements, new PointF(30, 20), 0.5f));
        Assert.Equal([0], SelectionBox.Caught(elements, new RectangleF(0, 0, 40, 30)));
    }

    [Fact]
    public void Locked_is_kept_in_the_file_and_left_out_when_not_set()
    {
        string json = ElementClipboard.Write([new TextElement { Text = "a", Locked = true }, new TextElement { Text = "b" }]);
        Assert.Equal(1, json.Split("Locked").Length - 1);
        Assert.True(ElementClipboard.Read(json)![0].Locked);
    }
}
