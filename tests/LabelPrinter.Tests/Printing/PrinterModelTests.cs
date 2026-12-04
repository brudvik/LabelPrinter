namespace LabelPrinter.Tests;

/// <summary>
/// The kinds of printer: the M110 keeps the placement measured on the real printer, a wider printer gets rows
/// as wide as its head, and a Windows printer is measured from its driver's paper sizes.
/// </summary>
public class PrinterModelTests
{
    [Theory]
    [InlineData(40f)]
    [InlineData(30f)]
    [InlineData(48f)]
    public void The_M110_places_labels_as_before(float widthMm) =>
        Assert.Equal(48 - widthMm + (widthMm < 48 ? 0.5f : 0), PrinterModel.M110.DefaultLeftMm(widthMm), precision: 3);

    [Fact]
    public void A_wide_printer_centres_a_narrow_label_and_prints_a_wide_one_to_its_head()
    {
        var m220 = PrinterModel.M220;
        Assert.Equal(16.05, m220.DefaultLeftMm(40), precision: 3);    // (72.1 − 40) / 2
        Assert.Equal(72.1f, m220.PrintWidthMm(80));
        Assert.Equal(576, LabelRenderer.MmToDots(m220.HeadWidthMm));
    }

    [Fact]
    public void A_job_for_a_wider_head_has_rows_that_wide()
    {
        using var label = new Bitmap(LabelRenderer.MmToDots(60), LabelRenderer.MmToDots(30));
        using (var g = Graphics.FromImage(label)) g.Clear(Color.Black);
        byte[] job = DirectPrinter.BuildJob(1, _ => (Bitmap)label.Clone(), 6, 30, headWidthMm: PrinterModel.M220.HeadWidthMm);
        int at = Convert.ToHexString(job).IndexOf("1D763000", StringComparison.Ordinal) / 2;
        Assert.Equal(72, job[at + 4] | job[at + 5] << 8); // 576 dots = 72 bytes a row
        Assert.Equal(48, DirectPrinter.RasterSize(30).WidthBytes); // the M110 as before
    }

    [Fact]
    public void Every_size_offered_fits_its_printer()
    {
        foreach (var model in PrinterModel.Known)
        {
            Assert.NotEmpty(model.Stock);
            Assert.All(model.Stock, s => Assert.InRange(s.WidthMm, PrinterModel.MinLabelWidthMm, model.HeadWidthMm + 8));
            Assert.Equal(model.Stock.Count, model.Stock.Select(s => s.Name).Distinct().Count());
        }
        Assert.Equal("40 × 30 mm", PrinterModel.M110.Stock[0].Name); // the key label files already store
    }

    [Fact]
    public void A_windows_printer_is_measured_from_its_paper_sizes_and_its_page_is_the_label()
    {
        var model = PrinterModel.FromDriver("Brother QL", [new SizeF(62, 29), new SizeF(29, 90.3f), new SizeF(210, 297)]);
        Assert.Equal(62, model.HeadWidthMm);                         // A4 left out: not a label
        Assert.Equal(["62 × 29 mm", "29 × 90.3 mm"], model.Stock.Select(s => s.Name));
        Assert.Equal(0, model.DefaultLeftMm(29));
        Assert.Equal(29, model.PageWidthMm(29));
        Assert.False(model.Direct);
    }
}
