namespace LabelPrinter.Tests;

/// <summary>Equal spacing while dragging: in the middle between two, or the same gap as others in the row.</summary>
public class SpacingTests
{
    private static void Near(float expected, float actual) => Assert.InRange(actual, expected - 0.01f, expected + 0.01f);

    [Fact]
    public void A_box_between_two_others_comes_to_rest_in_the_middle()
    {
        RectangleF[] others = [new(0, 10, 5, 5), new(25, 10, 5, 5)];
        // The gap 5..25 holds a 6 mm box in the middle at 12; dropped at 12.4 it moves back by 0.4.
        var result = Spacing.Equalize(new RectangleF(12.4f, 11, 6, 3), others, reach: 0.5f, across: true);
        Assert.NotNull(result);
        Near(-0.4f, result.Value.Shift);
        Assert.Equal(2, result.Value.Marks.Length);
        Assert.All(result.Value.Marks, m => Near(7, m.Length));
    }

    [Fact]
    public void A_box_takes_the_gap_the_others_in_its_row_already_have()
    {
        // Two boxes 3 mm apart; a third after them comes to rest 3 mm after the second.
        RectangleF[] others = [new(0, 0, 4, 4), new(7, 0, 4, 4)];
        var result = Spacing.Equalize(new RectangleF(14.3f, 0, 4, 4), others, reach: 0.5f, across: true);
        Assert.NotNull(result);
        Near(-0.3f, result.Value.Shift);
        var down = Spacing.Equalize(new RectangleF(0, 14.3f, 4, 4), [new(0, 0, 4, 4), new(0, 7, 4, 4)], reach: 0.5f, across: false);
        Near(-0.3f, down!.Value.Shift);
    }

    [Fact]
    public void Boxes_in_another_row_or_out_of_reach_do_not_count()
    {
        RectangleF[] others = [new(0, 20, 4, 4), new(7, 20, 4, 4)];
        Assert.Null(Spacing.Equalize(new RectangleF(14.3f, 0, 4, 4), others, reach: 0.5f, across: true));
        Assert.Null(Spacing.Equalize(new RectangleF(16, 20, 4, 4), others, reach: 0.5f, across: true));
    }
}
