namespace LabelPrinter;

/// <summary>The sums behind the preview's zoom, kept apart from the window so they can be tested.</summary>
public static class PreviewGeometry
{
    /// <summary>
    /// The scale (screen pixels per printer dot) at which a label fits a pane: inside a margin on every side,
    /// with <paramref name="barRoom"/> kept free at the bottom for the floating bar.
    /// </summary>
    public static float FitScale(Size pane, Size label, int margin, int barRoom)
    {
        if (label.Width <= 0 || label.Height <= 0) return 1;
        // In floating point throughout: with whole numbers the scale would be rounded down to 1, 2, 3 …
        float byWidth = (pane.Width - 2f * margin) / label.Width;
        float byHeight = (pane.Height - (float)margin - barRoom) / label.Height;
        return Math.Max(0.01f, Math.Min(byWidth, byHeight));
    }

    /// <summary>
    /// The next zoom step above (<paramref name="direction"/> &gt; 0) or below the current zoom, which may lie
    /// between steps (as "fit" usually does); at the ends, the end step.
    /// </summary>
    public static float NextZoom(IReadOnlyList<float> steps, float current, int direction) => direction > 0
        ? steps.FirstOrDefault(s => s > current * 1.01f, steps[^1])
        : steps.LastOrDefault(s => s < current * 0.99f, steps[0]);
}
