namespace LabelPrinter.Tests;

/// <summary>Fitting the label in the preview pane, and zoom steps.</summary>
public class PreviewGeometryTests
{
    [Fact]
    public void Fit_is_not_rounded_to_a_whole_number()
    {
        // 545 px high, 32 margin, 74 for the bar: (545 - 32 - 74) / 240 = 1.83 (an int division gave 1).
        float scale = PreviewGeometry.FitScale(new Size(815, 545), new Size(320, 240), 32, 74);
        Assert.Equal(1.829f, scale, 0.01f);
    }

    [Fact]
    public void Fit_takes_the_narrower_direction()
    {
        // A long, low label in a square pane is limited by the width.
        float scale = PreviewGeometry.FitScale(new Size(600, 600), new Size(800, 100), 50, 0);
        Assert.Equal(500f / 800, scale, 0.001f);
    }

    [Fact]
    public void Fit_never_reaches_zero_in_a_tiny_pane()
    {
        Assert.True(PreviewGeometry.FitScale(new Size(10, 10), new Size(320, 240), 32, 74) > 0);
    }

    private static readonly float[] Steps = [0.5f, 1f, 2f, 4f];

    [Theory]
    [InlineData(1.3f, 1, 2f)]     // between steps (fit): up to the next
    [InlineData(1.3f, -1, 1f)]    // and down to the one below
    [InlineData(1f, 1, 2f)]       // on a step: the next one
    [InlineData(4f, 1, 4f)]       // at the top: stays
    [InlineData(0.2f, -1, 0.5f)]  // below the bottom: the bottom step
    public void Zoom_steps_from_the_current_scale(float current, int direction, float expected) =>
        Assert.Equal(expected, PreviewGeometry.NextZoom(Steps, current, direction));
}
