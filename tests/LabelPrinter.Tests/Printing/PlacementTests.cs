namespace LabelPrinter.Tests;

/// <summary>Where a label lands on the 48 mm print head.</summary>
public class PlacementTests
{
    [Theory]
    [InlineData(40f, 8.5f)]  // measured on the real printer: 40 mm labels sit against the right edge, 0.5 mm in
    [InlineData(30f, 18.5f)]
    [InlineData(48f, 0f)]    // full head width
    [InlineData(50f, 0f)]    // wider than the head: print what fits, from the left
    public void Narrow_labels_sit_against_the_right_edge(float labelWidthMm, float expectedLeftMm)
    {
        Assert.Equal(expectedLeftMm, LabelPrintService.DefaultLeftMm(labelWidthMm), precision: 3);
    }

    [Fact]
    public void Head_is_384_dots_wide()
    {
        Assert.Equal(384, LabelRenderer.MmToDots(LabelPrintService.HeadWidthMm));
    }
}
