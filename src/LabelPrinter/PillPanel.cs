namespace LabelPrinter;

/// <summary>
/// A small floating bar with rounded ends and a soft border, for controls laid over the preview
/// (zoom, list rows). Lays its controls out in a row and sizes itself to them.
/// </summary>
public sealed class PillPanel : FlowLayoutPanel
{
    public PillPanel()
    {
        DoubleBuffered = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        BackColor = Theme.Card;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Padding = new Padding(LogicalToDeviceUnits(4));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var under = new SolidBrush(Parent?.BackColor ?? Theme.Canvas))
            g.FillRectangle(under, ClientRectangle);
        var r = new RectangleF(0, 0, Width, Height);
        float radius = LogicalToDeviceUnits(8);
        Theme.FillRounded(g, Theme.Card, r, radius);
        Theme.DrawRounded(g, Theme.Border, r, radius);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        // A rounded window region: what lies under the bar (a zoomed label) shows in its corners.
        using var path = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), LogicalToDeviceUnits(8));
        Region = new Region(path);
        Invalidate();
    }
}
