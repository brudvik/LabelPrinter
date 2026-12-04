namespace LabelPrinter.Tests;

/// <summary>The shared drop-down: choosing items behaves like the ComboBox it replaced.</summary>
public class SearchDropDownTests
{
    private static SearchDropDown WithItems(params object[] items)
    {
        var d = new SearchDropDown();
        d.Items.AddRange(items);
        return d;
    }

    [Fact]
    public void Starts_with_nothing_chosen()
    {
        using var d = WithItems("Arial", "Georgia");
        Assert.Equal(-1, d.SelectedIndex);
        Assert.Null(d.SelectedItem);
    }

    [Fact]
    public void Choosing_by_item_or_index_agrees_and_reports_each_change_once()
    {
        using var d = WithItems("Arial", "Georgia", "Verdana");
        int changes = 0;
        d.SelectedIndexChanged += (_, _) => changes++;

        d.SelectedItem = "Georgia";
        Assert.Equal(1, d.SelectedIndex);
        d.SelectedIndex = 1;               // same again: no change reported
        d.SelectedIndex = 2;
        Assert.Equal("Verdana", d.SelectedItem);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void An_item_not_in_the_list_changes_nothing()
    {
        using var d = WithItems("Arial", "Georgia");
        d.SelectedIndex = 0;
        d.SelectedItem = "Comic Sans";
        Assert.Equal("Arial", d.SelectedItem);
    }

    [Fact]
    public void Index_outside_the_list_is_refused()
    {
        using var d = WithItems("Arial");
        Assert.Throws<ArgumentOutOfRangeException>(() => d.SelectedIndex = 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => d.SelectedIndex = -2);
    }
}
