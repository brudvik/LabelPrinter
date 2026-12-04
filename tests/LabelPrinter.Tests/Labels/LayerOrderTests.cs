namespace LabelPrinter.Tests;

/// <summary>
/// Moving layers in front of and behind each other, and groups: members always lie together, a step passes
/// a whole group, a member dragged out leaves its group, and a group of one is none.
/// </summary>
public class LayerOrderTests
{
    /// <summary>Elements named by their text, so an order reads as a string ("ABC": A at the back).</summary>
    private static List<LabelElement> Layers(string names, params (char Name, int Group)[] groups) =>
        [.. names.Select(c => (LabelElement)new TextElement { Text = c.ToString(), Group = groups.FirstOrDefault(g => g.Name == c).Group })];

    private static string Order(IEnumerable<LabelElement> list) => string.Concat(list.Select(e => ((TextElement)e).Text));

    private static string Groups(IEnumerable<LabelElement> list) => string.Concat(list.Select(e => e.Group == 0 ? "." : "g"));

    [Theory]
    [InlineData(OrderMove.ToFront, "ACDB")]
    [InlineData(OrderMove.Forward, "ACBD")]
    [InlineData(OrderMove.Backward, "BACD")]
    [InlineData(OrderMove.ToBack, "BACD")]
    public void One_layer_moves(OrderMove move, string expected)
    {
        Assert.Equal(expected, Order(LayerOrder.Move(Layers("ABCD"), [1], move)));
    }

    [Fact]
    public void A_step_forward_passes_a_whole_group()
    {
        var list = Layers("ABCD", ('B', 1), ('C', 1));
        var moved = LayerOrder.Move(list, [0], OrderMove.Forward);
        Assert.Equal("BCAD", Order(moved));
        Assert.Equal("gg..", Groups(moved));
    }

    [Fact]
    public void A_group_chosen_whole_moves_whole()
    {
        var moved = LayerOrder.Move(Layers("ABCD", ('A', 1), ('B', 1)), [0, 1], OrderMove.Forward);
        Assert.Equal("CABD", Order(moved));
        Assert.Equal(".gg.", Groups(moved));
    }

    [Fact]
    public void Grouping_brings_the_members_together_where_the_frontmost_lies()
    {
        var grouped = LayerOrder.Group(Layers("ABCD"), [0, 2]);
        Assert.Equal("BACD", Order(grouped));
        Assert.Equal(".gg.", Groups(grouped));
    }

    [Fact]
    public void Ungrouping_frees_every_member()
    {
        var list = Layers("ABCD", ('B', 1), ('C', 1));
        Assert.Equal("....", Groups(LayerOrder.Ungroup(list, [1])));
    }

    [Fact]
    public void A_member_moved_to_the_front_leaves_its_group_and_a_group_of_one_is_none()
    {
        var moved = LayerOrder.Move(Layers("ABCD", ('B', 1), ('C', 1)), [1], OrderMove.ToFront);
        Assert.Equal("ACDB", Order(moved));
        Assert.Equal("....", Groups(moved));
    }

    [Fact]
    public void A_layer_dropped_between_two_members_joins_their_group()
    {
        var list = Layers("ABCD", ('B', 1), ('C', 1));
        var moved = LayerOrder.MoveAfter(list, [3], 1); // D just in front of B: between B and C
        Assert.Equal("ABDC", Order(moved));
        Assert.Equal(".ggg", Groups(moved));
    }

    [Fact]
    public void A_group_dropped_inside_another_goes_in_front_of_it()
    {
        var list = Layers("ABCDE", ('A', 1), ('B', 1), ('C', 2), ('D', 2));
        var moved = LayerOrder.MoveAfter(list, [0, 1], 2); // between C and D
        Assert.Equal("CDABE", Order(moved));
        Assert.Equal(1, moved[2].Group);
        Assert.Equal(2, moved[0].Group);
    }

    [Fact]
    public void A_layer_dragged_to_the_back()
    {
        Assert.Equal("CABD", Order(LayerOrder.MoveAfter(Layers("ABCD"), [2], -1)));
    }
}
