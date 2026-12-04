namespace LabelPrinter;

/// <summary>
/// Prints straight to the M110S over USB or Bluetooth, without the printer maker's Windows driver. It sends the same
/// commands that driver sends (captured from its output), so the printer cannot tell the difference. Printers
/// said to take the same commands with a wider head (see <see cref="PrinterModel"/>) get rows that wide.
/// </summary>
public static class DirectPrinter
{
    /// <summary>
    /// The driver's print density, which Phomemo's own app calls "Normal". Higher is darker:
    /// the printer takes <see cref="MinDensity"/> (lightest) to <see cref="MaxDensity"/> (thickest).
    /// </summary>
    public const byte DefaultDensity = 6;

    /// <summary>The density range the printer accepts, as in Phomemo's app: 1 lightest to 15 thickest.</summary>
    public const byte MinDensity = 1, MaxDensity = 15;

    /// <summary>
    /// The printer commands for a job, byte for byte as the driver builds them:
    /// <code>
    /// per label:   1F 11 23 05   1B 4E 04 &lt;density&gt;   1F 11 0A    set-up (meaning of 1F 11 23 unknown), density, labels with gaps
    ///              1D 76 30 00 &lt;width bytes&gt; &lt;lines&gt; &lt;image&gt;   the label as one raster image, full head width
    ///              1F F0 05 00                               label done
    /// at the end:  1F F0 03 00                               job done
    /// </code>
    /// </summary>
    /// <param name="label">The label at 203 dpi, black and white.</param>
    /// <param name="leftMm">Where on the 48 mm head the label's left edge goes.</param>
    public static byte[] BuildJob(Bitmap label, float leftMm, float heightMm, int copies, byte density = DefaultDensity) =>
        BuildJob(Enumerable.Repeat(label, Math.Max(1, copies)).ToList(), leftMm, heightMm, density);

    /// <summary>
    /// As above, for labels that differ from copy to copy (e.g. a counter): one label printed per bitmap,
    /// in order. The same bitmap appearing several times is converted only once. The caller keeps the bitmaps.
    /// </summary>
    public static byte[] BuildJob(IReadOnlyList<Bitmap> labels, float leftMm, float heightMm, byte density = DefaultDensity)
    {
        var rasters = new Dictionary<Bitmap, byte[]>(ReferenceEqualityComparer.Instance);
        return WriteJob(labels.Select(label =>
        {
            if (!rasters.TryGetValue(label, out var raster))
                rasters[label] = raster = Raster(label, leftMm, heightMm, out _, out _);
            return raster;
        }), heightMm, density);
    }

    /// <summary>
    /// As above for long runs, e.g. a list of hundreds of rows: <paramref name="labelAt"/> draws label
    /// number i when it is needed, and it is converted and disposed at once, so only one label image
    /// is in memory at a time.
    /// </summary>
    /// <param name="headWidthMm">How wide the printer's head prints (the M110's 48 mm unless given).</param>
    public static byte[] BuildJob(int count, Func<int, Bitmap> labelAt, float leftMm, float heightMm, byte density = DefaultDensity,
        float headWidthMm = LabelPrintService.HeadWidthMm) =>
        WriteJob(Enumerable.Range(0, count).Select(i =>
        {
            using var label = labelAt(i);
            return Raster(label, leftMm, heightMm, out _, out _, headWidthMm);
        }), heightMm, density, headWidthMm);

    /// <summary>Wraps print-head rows in the job commands described at <see cref="BuildJob(Bitmap, float, float, int, byte)"/>.</summary>
    private static byte[] WriteJob(IEnumerable<byte[]> rasters, float heightMm, byte density,
        float headWidthMm = LabelPrintService.HeadWidthMm)
    {
        var (widthBytes, lines) = RasterSize(heightMm, headWidthMm);
        using var job = new MemoryStream();
        foreach (var raster in rasters)
        {
            job.Write([0x1F, 0x11, 0x23, 0x05]);
            job.Write([0x1B, 0x4E, 0x04, density]);
            job.Write([0x1F, 0x11, 0x0A]);
            job.Write([0x1D, 0x76, 0x30, 0x00, (byte)widthBytes, (byte)(widthBytes >> 8), (byte)lines, (byte)(lines >> 8)]);
            job.Write(raster);
            job.Write([0x1F, 0xF0, 0x05, 0x00]);
        }
        job.Write([0x1F, 0xF0, 0x03, 0x00]);
        return job.ToArray();
    }

    /// <summary>
    /// Size of one label's print-head rows: the full head width (48 bytes = 384 dots), and the label height
    /// rounded down, as the driver does (30 mm = 239 lines).
    /// </summary>
    internal static (int WidthBytes, int Lines) RasterSize(float heightMm, float headWidthMm = LabelPrintService.HeadWidthMm) =>
        (LabelRenderer.MmToDots(headWidthMm) / 8, (int)(heightMm / 25.4f * LabelRenderer.Dpi));

    /// <summary>
    /// The label as print-head rows: 384 dots (48 bytes) wide, one bit per dot, first dot in the high bit,
    /// 1 = black. Lines = the label height rounded down, as the driver does (30 mm = 239 lines).
    /// </summary>
    internal static byte[] Raster(Bitmap label, float leftMm, float heightMm, out int widthBytes, out int lines,
        float headWidthMm = LabelPrintService.HeadWidthMm)
    {
        int headDots = LabelRenderer.MmToDots(headWidthMm);
        (widthBytes, lines) = RasterSize(heightMm, headWidthMm);
        // The driver's page is 383 dots wide (M1xx.GPD), so it never prints the head's last dot. Do the same.
        int printableDots = headDots - 1;
        int left = (int)Math.Round(leftMm / 25.4f * LabelRenderer.Dpi);

        var raster = new byte[widthBytes * lines];
        var rect = new Rectangle(0, 0, label.Width, label.Height);
        var data = label.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            int stride = data.Stride;
            var pixels = new byte[stride * label.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

            for (int y = 0; y < Math.Min(lines, label.Height); y++)
            {
                for (int x = 0; x < label.Width; x++)
                {
                    int headX = left + x;
                    if (headX < 0 || headX >= printableDots) continue;   // outside the printed area
                    int i = y * stride + x * 4;                      // B, G, R, A
                    bool black = pixels[i] + pixels[i + 1] + pixels[i + 2] < 3 * 128;
                    if (black)
                        raster[y * widthBytes + headX / 8] |= (byte)(0x80 >> (headX % 8));
                }
            }
        }
        finally
        {
            label.UnlockBits(data);
        }
        return raster;
    }

    /// <summary>Sends a label to the printer. Throws with a message for the user if it cannot.</summary>
    public static Task PrintAsync(Bitmap label, float widthMm, float heightMm, int copies, float offsetXMm,
        CancellationToken ct = default) =>
        PrintAsync(Enumerable.Repeat(label, Math.Max(1, copies)).ToList(), widthMm, heightMm, offsetXMm, ct);

    /// <summary>Sends labels to the printer as one job, one label per bitmap, in order.</summary>
    public static Task PrintAsync(IReadOnlyList<Bitmap> labels, float widthMm, float heightMm, float offsetXMm,
        CancellationToken ct = default, byte density = DefaultDensity, PrinterPort port = default)
    {
        float leftMm = LabelPrintService.DefaultLeftMm(widthMm) + offsetXMm;
        return SendAsync(BuildJob(labels, leftMm, heightMm, ClampDensity(density)), port, ct);
    }

    /// <summary>
    /// Sends <paramref name="count"/> labels as one job, drawing each with <paramref name="labelAt"/> when
    /// it is needed and disposing it after; see <see cref="BuildJob(int, Func{int, Bitmap}, float, float, byte)"/>.
    /// </summary>
    /// <param name="model">The kind of printer (the M110 unless given): how wide its head is, where the label lies.</param>
    public static Task PrintAsync(int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm, float offsetXMm,
        CancellationToken ct = default, byte density = DefaultDensity, PrinterPort port = default, PrinterModel? model = null)
    {
        model ??= PrinterModel.M110;
        float leftMm = model.DefaultLeftMm(model.PrintWidthMm(widthMm)) + offsetXMm;
        return SendAsync(BuildJob(count, labelAt, leftMm, heightMm, ClampDensity(density), model.HeadWidthMm), port, ct);
    }

    /// <summary>A density the printer accepts: values outside its range are moved to the nearest end.</summary>
    internal static byte ClampDensity(int density) => (byte)Math.Clamp(density, MinDensity, MaxDensity);

    /// <summary>Sends a finished job over USB or Bluetooth. Throws with a message for the user if it cannot.</summary>
    private static async Task SendAsync(byte[] job, PrinterPort port, CancellationToken ct)
    {
        var (link, problem) = await PrinterLink.OpenAsync(port, ct);
        if (link is null)
            throw new IOException(problem);

        await using (link)
        {
            if (!await link.WriteAsync(job, TimeSpan.FromSeconds(10), ct))
                throw new IOException(Strings.PrintTimeout);

            // Over Bluetooth, closing the connection straight after the last byte loses the job: data can
            // still be on its way, and the printer drops a job cut off mid-way. So ask the battery level and
            // wait for the answer: the printer handles commands in order, so once it answers, it has the job.
            if (port.IsBluetooth && !await WaitUntilReceivedAsync(link, job.Length, ct))
                throw new IOException(Strings.PrintTimeout);
        }
    }

    /// <summary>
    /// Sends a battery query after a job and waits for its answer (1A 04 ..). Allows time in proportion to the
    /// job, since the printer may answer only when it has worked through it. False if no answer came.
    /// </summary>
    private static async Task<bool> WaitUntilReceivedAsync(IPrinterLink link, int jobBytes, CancellationToken ct)
    {
        if (!await link.WriteAsync(new byte[] { 0x1F, 0x11, 0x08 }, TimeSpan.FromSeconds(10), ct))
            return false;
        // About 3 s per label (11.5 kB at 30 mm) and 5 s to spare.
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(5 + 3.0 * jobBytes / 11_500);
        var received = new List<byte>();
        while (DateTime.UtcNow < until)
        {
            received.AddRange(await link.ReadForAsync(TimeSpan.FromMilliseconds(500), ct));
            for (int i = 0; i + 1 < received.Count; i++)
                if (received[i] == 0x1A && received[i + 1] == 0x04) return true;
        }
        return false;
    }
}
