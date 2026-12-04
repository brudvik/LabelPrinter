namespace LabelPrinter.Tests;

/// <summary>Which letter each ribbon command gets as its key tip.</summary>
public class KeyTipsTests
{
    [Fact]
    public void Each_item_gets_its_own_letter_from_its_name_first()
    {
        ToolStripItem[] items = [new ToolStripButton("Skriv ut"), new ToolStripButton("Sett inn"), new ToolStripButton("Ærlig"), new ToolStripButton { ToolTipText = "Lim inn" }];
        var tips = KeyTips.Assign(items);
        Assert.Same(items[0], tips['S']);
        Assert.Same(items[1], tips['I']); // S is taken: the next word's first letter
        Assert.Same(items[3], tips['L']); // no text: from its tooltip
        Assert.Equal(4, tips.Count);
        Assert.All(tips.Keys, c => Assert.True(char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)));
    }
}
