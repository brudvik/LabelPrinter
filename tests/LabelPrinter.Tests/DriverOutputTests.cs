namespace LabelPrinter.Tests;

/// <summary>
/// Integration test with the installed Windows driver: prints to a file (no paper is used) and
/// checks the printer commands the driver produced. Skipped on machines without the M110S driver.
/// </summary>
[Collection(PrinterDriverCollection.Name)]
public class DriverOutputTests
{
    [Fact]
    public void A_40mm_label_lands_on_the_right_part_of_the_head()
    {
        Assert.SkipUnless(LabelPrintService.InstalledPrinters().Contains(LabelPrintService.DefaultPrinterName),
            $"The printer driver '{LabelPrintService.DefaultPrinterName}' is not installed.");

        string file = Path.Combine(Path.GetTempPath(), $"labelprinter-test-{Guid.NewGuid():N}.prn");
        try
        {
            var content = new LabelContent("Test", "Arial", true, 14, true,
                StringAlignment.Center, StringAlignment.Center, 1.5f, Border: true, Invert: false, Rotate90: false);
            using var label = LabelRenderer.Render(40, 30, content);

            LabelPrintService.Print(LabelPrintService.DefaultPrinterName, label, 40, 30, copies: 1, printToFile: file);
            byte[] data = WaitForFile(file);

            // Job header: paper type "labels with gaps" (1F 11 0A) before the image.
            int raster = IndexOf(data, [0x1D, 0x76, 0x30, 0x00]);
            Assert.True(raster > 0, "no raster image (GS v 0) in the driver output");
            Assert.True(IndexOf(data.AsSpan(0, raster).ToArray(), [0x1F, 0x11, 0x0A]) >= 0, "paper type command missing");

            // Image: the full head width, 48 bytes = 384 dots, one label high.
            int widthBytes = data[raster + 4] | data[raster + 5] << 8;
            int lines = data[raster + 6] | data[raster + 7] << 8;
            Assert.Equal(48, widthBytes);
            Assert.InRange(lines, 238, 240);

            // The border's left line: label starts at 8.5 mm (68 dots), border 0.5 mm (4 dots) in.
            var (minX, maxX) = InkSpan(data, raster + 8, widthBytes, lines);
            Assert.InRange(minX, 70, 74);
            Assert.True(maxX >= 380, $"right border expected at the head's right edge, ink ends at {maxX}");

            // Job end: feed to the next label.
            Assert.EndsWith("1FF005001FF00300", Convert.ToHexString(data));
        }
        finally
        {
            File.Delete(file);
        }
    }

    internal static byte[] WaitForFile(string path)
    {
        for (int i = 0; i < 100; i++)
        {
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 0)
                {
                    Thread.Sleep(200); // let the spooler finish writing
                    return File.ReadAllBytes(path);
                }
            }
            catch (IOException) { /* still being written */ }
            Thread.Sleep(100);
        }
        throw new TimeoutException("The driver did not write the print file.");
    }

    private static (int Min, int Max) InkSpan(byte[] d, int start, int widthBytes, int lines)
    {
        int min = int.MaxValue, max = -1;
        for (int y = 0; y < lines; y++)
            for (int x = 0; x < widthBytes * 8; x++)
                if ((d[start + y * widthBytes + x / 8] & (0x80 >> (x % 8))) != 0)
                {
                    min = Math.Min(min, x);
                    max = Math.Max(max, x);
                }
        return (min, max);
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        return -1;
    }
}
