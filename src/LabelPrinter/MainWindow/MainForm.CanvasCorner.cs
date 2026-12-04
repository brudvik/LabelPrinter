using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// The part of the main window that rounds the canvas's top left corner, under the start of the tab row,
/// so the canvas reads as a page the tabs belong to (as the tabs' own corners are round). The corner is
/// painted in the window's surface colour over the canvas host, and over the preview when a large label
/// scrolled to its top left covers that corner.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>The corner's radius, in logical pixels; the first tab starts clear of it (DocumentTabs).</summary>
    public const int CanvasCornerRadius = 8;

    /// <summary>Paints the corner on the host, and on the preview over it.</summary>
    private void BuildCanvasCorner()
    {
        _previewHost.Paint += (_, e) => PaintCanvasCorner(e.Graphics, Point.Empty);
        // After the preview's own painting, so the corner lies over it.
        _preview.Paint += (_, e) => PaintCanvasCorner(e.Graphics, new Point(-_preview.Left, -_preview.Top));
        _preview.Move += (_, _) => _preview.Invalidate(new Rectangle(0, 0, Px(CanvasCornerRadius) + 1, Px(CanvasCornerRadius) + 1));
    }

    /// <summary>The surface colour outside a quarter circle at <paramref name="origin"/> (the host's top left, in <paramref name="g"/>'s units).</summary>
    private void PaintCanvasCorner(Graphics g, Point origin)
    {
        int r = Px(CanvasCornerRadius);
        if (origin.X + r < 0 || origin.Y + r < 0) return; // scrolled away: the corner is not on this control
        using var path = new GraphicsPath();
        path.AddLine(origin.X, origin.Y + r, origin.X, origin.Y);
        path.AddLine(origin.X, origin.Y, origin.X + r, origin.Y);
        path.AddArc(origin.X, origin.Y, 2 * r, 2 * r, 270, -90);
        path.CloseFigure();
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Theme.Surface);
        g.FillPath(brush, path);
        g.SmoothingMode = smoothing;
    }
}
