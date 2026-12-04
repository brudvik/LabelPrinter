namespace LabelPrinter;

/// <summary>
/// One tab's page of the ribbon: its groups side by side. When they do not fit in one row (a narrow window,
/// larger text) but would with the big buttons as their icon only, those show only their icon (their name
/// stays as the tip), as Office does. When even that is too wide, the names stay and the groups wrap to a
/// second row: icons without names and still two rows would be the worst of both.
/// </summary>
public sealed class RibbonPage : FlowLayoutPanel
{
    private int _fittedTo = -1;   // the width the page was last fitted to (so a layout does not fit it again)
    private bool _fitting;        // groups change size because of FitTo itself: not a reason to fit again

    public RibbonPage(Font font)
    {
        Font = font;
        BackColor = Theme.Card;
        WrapContents = true;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
    }

    /// <summary>The height a group's row of commands has (big buttons: icon over text), so captions line up.</summary>
    public int RowHeight => Math.Max(LogicalToDeviceUnits(48), Font.Height * 2 + LogicalToDeviceUnits(18));

    /// <summary>A named group of commands; returns its toolbar (items can be added later).</summary>
    public ToolStrip AddGroup(string name, params ToolStripItem[] items)
    {
        var group = new RibbonGroup(name, RowHeight, Font);
        group.Strip.Items.AddRange(items);
        group.Fit();
        Controls.Add(group);
        // A group that grows or shrinks on its own (larger text, a command shown or hidden) may change what
        // fits: the ribbon fits the page again.
        void Refit(object? sender, EventArgs e)
        {
            if (_fitting) return;
            _fittedTo = -1;
            Parent?.PerformLayout();
        }
        group.SizeChanged += Refit;
        group.VisibleChanged += Refit; // a contextual tab shows only the groups for what is chosen
        _fittedTo = -1;
        return group.Strip;
    }

    /// <summary>Shows the big buttons whole if every group then fits in <paramref name="width"/>, else as icons.</summary>
    public void FitTo(int width)
    {
        // Not before the page is on screen: until then Visible is false for every group, which would count none.
        if (width == _fittedTo || width <= 0 || !Visible) return;
        _fittedTo = width;
        _fitting = true;
        try
        {
            // Worked out, not tried: switching the buttons back and forth to measure upset the groups' rows.
            var groups = Controls.OfType<RibbonGroup>().Where(g => g.Visible).ToList();
            int whole = groups.Sum(g => g.WidthWhen(compact: false) + g.Margin.Horizontal);
            int snug = groups.Sum(g => g.WidthWhen(compact: true) + g.Margin.Horizontal);
            bool compact = whole > width && snug <= width;
            foreach (var g in Controls.OfType<RibbonGroup>()) g.SetCompact(compact);
        }
        finally { _fitting = false; }
    }
}
