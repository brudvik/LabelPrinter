namespace LabelPrinter.Tests;

/// <summary>Printing without the driver: the commands must be exactly what the driver would send.</summary>
[Collection(PrinterDriverCollection.Name)]
public class DirectUsbPrinterTests
{
    private static LabelContent Content(string text = "Blåbærsyltetøy") =>
        new(text, "Arial", true, 14, true, StringAlignment.Center, StringAlignment.Center, 1.5f,
            Border: true, Invert: false, Rotate90: false);

    [Theory]
    [InlineData(40f, 30f, 1)]
    [InlineData(40f, 30f, 2)]
    [InlineData(48f, 70f, 1)]
    public void Job_is_byte_for_byte_what_the_driver_sends(float widthMm, float heightMm, int copies)
    {
        Assert.SkipUnless(LabelPrintService.InstalledPrinters().Contains(LabelPrintService.DefaultPrinterName),
            $"The printer driver '{LabelPrintService.DefaultPrinterName}' is not installed.");

        using var label = LabelRenderer.Render(widthMm, heightMm, Content());
        string file = Path.Combine(Path.GetTempPath(), $"labelprinter-direct-{Guid.NewGuid():N}.prn");
        try
        {
            LabelPrintService.Print(LabelPrintService.DefaultPrinterName, label, widthMm, heightMm, copies, printToFile: file);
            byte[] driver = DriverOutputTests.WaitForFile(file);

            byte[] ours = DirectUsbPrinter.BuildJob(label, LabelPrintService.DefaultLeftMm(widthMm), heightMm, copies);

            Assert.Equal(Convert.ToHexString(driver), Convert.ToHexString(ours));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Copies_that_differ_match_the_driver_too()
    {
        Assert.SkipUnless(LabelPrintService.InstalledPrinters().Contains(LabelPrintService.DefaultPrinterName),
            $"The printer driver '{LabelPrintService.DefaultPrinterName}' is not installed.");

        // Three numbered labels, as {counter} produces them: each copy is its own image.
        var labels = Enumerable.Range(1, 3).Select(n => LabelRenderer.Render(40, 30, Content($"Nr {n}"))).ToList();
        string file = Path.Combine(Path.GetTempPath(), $"labelprinter-direct-{Guid.NewGuid():N}.prn");
        try
        {
            LabelPrintService.Print(LabelPrintService.DefaultPrinterName, labels, 40, 30, printToFile: file);
            byte[] driver = DriverOutputTests.WaitForFile(file);
            byte[] ours = DirectUsbPrinter.BuildJob(labels, LabelPrintService.DefaultLeftMm(40), 30);

            Assert.Equal(Convert.ToHexString(driver), Convert.ToHexString(ours));
        }
        finally
        {
            File.Delete(file);
            labels.ForEach(l => l.Dispose());
        }
    }

    [Fact]
    public void Labels_drawn_on_demand_give_the_same_job_and_are_disposed_one_by_one()
    {
        var kept = Enumerable.Range(1, 3).Select(n => LabelRenderer.Render(40, 30, Content($"Nr {n}"))).ToList();
        var made = new List<Bitmap>();
        try
        {
            byte[] fromList = DirectUsbPrinter.BuildJob(kept, 8.5f, 30);
            byte[] onDemand = DirectUsbPrinter.BuildJob(3, i =>
            {
                var b = LabelRenderer.Render(40, 30, Content($"Nr {i + 1}"));
                made.Add(b);
                return b;
            }, 8.5f, 30);

            Assert.Equal(fromList, onDemand);
            Assert.Equal(3, made.Count);
            // A disposed Bitmap throws when its size is read.
            Assert.All(made, b => Assert.Throws<ArgumentException>(() => b.Width));
        }
        finally
        {
            kept.ForEach(b => b.Dispose());
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 10)]
    [InlineData(0, 1)]      // below the range: lightest
    [InlineData(40, 15)]    // above the range: darkest
    public void Density_goes_into_every_label_and_stays_in_range(int asked, int sent)
    {
        using var label = LabelRenderer.Render(40, 30, Content());
        byte[] job = DirectUsbPrinter.BuildJob(label, 8.5f, 30, copies: 2, DirectUsbPrinter.ClampDensity(asked));

        // The density command 1B 4E 04 <n>, once per label.
        var found = Enumerable.Range(0, job.Length - 3)
            .Where(i => job[i] == 0x1B && job[i + 1] == 0x4E && job[i + 2] == 0x04)
            .Select(i => (int)job[i + 3]).ToList();
        Assert.Equal([sent, sent], found);
    }

    [Theory]
    [InlineData(@"\\?\usb#vid_0483&pid_5740#0001#{28d78fad-5a12-11d1-ae5b-0000f803a8c2}", true)]    // Clas Ohlson BT-M110 (tested)
    [InlineData(@"\\?\USB#VID_0493&PID_8760#ABC#{28d78fad-5a12-11d1-ae5b-0000f803a8c2}", true)]    // Phomemo M110 (reported), case ignored
    [InlineData(@"\\?\usb#vid_04b8&pid_0202#1#{28d78fad-5a12-11d1-ae5b-0000f803a8c2}", false)]    // some other USB printer
    public void Only_printers_of_the_M110_family_are_used(string devicePath, bool known) =>
        Assert.Equal(known, UsbPrinterConnection.IsKnownPrinter(devicePath));

    [Fact]
    public void Job_has_set_up_image_and_end_commands()
    {
        using var label = LabelRenderer.Render(40, 30, Content());
        string hex = Convert.ToHexString(DirectUsbPrinter.BuildJob(label, 8.5f, 30, copies: 1));

        Assert.StartsWith("1F112305" + "1B4E0406" + "1F110A" + "1D763000" + "3000" + "EF00", hex); // 48 bytes x 239 lines
        Assert.EndsWith("1FF00500" + "1FF00300", hex);
    }

    [Fact]
    public void Each_copy_repeats_the_label_and_the_job_ends_once()
    {
        using var label = LabelRenderer.Render(40, 30, Content());
        string one = Convert.ToHexString(DirectUsbPrinter.BuildJob(label, 8.5f, 30, copies: 1));
        string three = Convert.ToHexString(DirectUsbPrinter.BuildJob(label, 8.5f, 30, copies: 3));

        string perLabel = one[..^8];   // without the final 1FF00300
        Assert.Equal(perLabel + perLabel + perLabel + "1FF00300", three);
    }

    [Fact]
    public void Label_lands_at_its_place_on_the_head()
    {
        // A fully black 40 mm label placed 8.5 mm in: dots 68..382 black, 0..67 white; the rest is off the head,
        // and dot 383 is never printed (like the driver, whose page is 383 dots wide).
        using var black = new Bitmap(320, 240);
        using (var g = Graphics.FromImage(black)) g.Clear(Color.Black);

        byte[] raster = DirectUsbPrinter.Raster(black, 8.5f, 30, out int widthBytes, out int lines);

        Assert.Equal(48, widthBytes);
        Assert.Equal(239, lines);
        for (int x = 0; x < 384; x++)
        {
            bool isBlack = (raster[x / 8] & (0x80 >> (x % 8))) != 0;
            bool expected = x is >= 68 and < 383;
            Assert.True(isBlack == expected, $"dot {x} should be {(expected ? "black" : "white")}");
        }
    }

    [Fact]
    public void Calibration_ruler_fills_the_whole_head_width()
    {
        using var ruler = LabelRenderer.RenderCalibration(48, 30);
        byte[] raster = DirectUsbPrinter.Raster(ruler, 0, 30, out int widthBytes, out _);

        // first row: the 0 mm tick at the far left
        Assert.Equal(48, widthBytes);
        Assert.NotEqual(0, raster[0] & 0x80);
    }
}
