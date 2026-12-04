using System.Drawing.Drawing2D;
using System.Drawing.Printing;

namespace LabelPrinter;

/// <summary>Prints rendered labels through the installed Windows printer driver.</summary>
public static class LabelPrintService
{
    public const string DefaultPrinterName = "M110S Printer";

    public static IEnumerable<string> InstalledPrinters() => PrinterSettings.InstalledPrinters.Cast<string>();

    /// <summary>Paper sizes the driver offers, e.g. "50 x 30mm".</summary>
    public static IReadOnlyList<PaperSize> PaperSizes(string printerName)
    {
        var ps = new PrinterSettings { PrinterName = printerName };
        return ps.IsValid ? ps.PaperSizes.Cast<PaperSize>().ToList() : [];
    }

    /// <summary>The paper sizes the driver offers, in millimetres (portrait: width across the head).</summary>
    public static IEnumerable<SizeF> PaperSizesMm(string printerName) =>
        PaperSizes(printerName).Select(p => new SizeF(p.Width * 0.254f, p.Height * 0.254f));

    /// <summary>Width of the M110's print head: 384 dots at 203 dpi (other printers: <see cref="PrinterModel.HeadWidthMm"/>).</summary>
    public const float HeadWidthMm = 48f;

    /// <summary>
    /// The cassette holds the roll about half a millimetre in from the head's right edge
    /// (tested on 40 × 30 mm labels: this placement prints them centred).
    /// </summary>
    public const float RightEdgeInsetMm = 0.5f;

    /// <summary>Where on the M110's head a label of this width starts, without fine adjustment.</summary>
    public static float DefaultLeftMm(float labelWidthMm) => PrinterModel.M110.DefaultLeftMm(labelWidthMm);

    /// <summary>
    /// Prints a label. The page is always as wide as the print head. A narrower label (e.g. 40 mm)
    /// is placed against the head's right edge: that is where the M110's cassette holds the roll
    /// (measured: a 40 mm label sits at about 8.5–48 mm of the 48 mm head).
    /// </summary>
    /// <param name="offsetXMm">Fine adjustment to the right (+) or left (-).</param>
    /// <param name="printToFile">For diagnosis: write what the driver produces to this file instead of the printer.</param>
    public static void Print(string printerName, Bitmap label, float widthMm, float heightMm, int copies,
        float offsetXMm = 0, string? printToFile = null) =>
        Print(printerName, Enumerable.Repeat(label, Math.Max(1, copies)).ToList(), widthMm, heightMm, offsetXMm, printToFile);

    /// <summary>
    /// Prints labels that differ from copy to copy (e.g. a counter) as one job: one page per bitmap, in order.
    /// The caller keeps the bitmaps.
    /// </summary>
    public static void Print(string printerName, IReadOnlyList<Bitmap> labels, float widthMm, float heightMm,
        float offsetXMm = 0, string? printToFile = null) =>
        Print(printerName, labels.Count, i => labels[i], disposeLabels: false, widthMm, heightMm, offsetXMm, printToFile);

    /// <summary>
    /// Prints <paramref name="count"/> labels as one job, drawing each with <paramref name="labelAt"/> as its
    /// page comes up and disposing it after, so a long list never has all its images in memory.
    /// </summary>
    /// <param name="model">The kind of printer (the M110 unless given): the page's width and where the label lies on it.</param>
    public static void Print(string printerName, int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm,
        float offsetXMm = 0, string? printToFile = null, PrinterModel? model = null) =>
        Print(printerName, count, labelAt, disposeLabels: true, widthMm, heightMm, offsetXMm, printToFile, model);

    private static void Print(string printerName, int count, Func<int, Bitmap> labelAt, bool disposeLabels,
        float widthMm, float heightMm, float offsetXMm, string? printToFile, PrinterModel? model = null)
    {
        model ??= PrinterModel.M110;
        if (count <= 0) return;
        using var doc = new PrintDocument();
        doc.DocumentName = Strings.PrintDocumentName;
        doc.PrintController = new StandardPrintController(); // no "Printing page 1" dialog
        doc.PrinterSettings.PrinterName = printerName;
        if (!doc.PrinterSettings.IsValid)
            throw new InvalidOperationException(string.Format(Strings.PrinterNotFound, printerName));
        if (printToFile is not null)
        {
            doc.PrinterSettings.PrintToFile = true;
            doc.PrinterSettings.PrintFileName = printToFile;
        }

        // PaperSize is in hundredths of an inch.
        static float Hi(float mm) => mm / 25.4f * 100f;
        float drawW = model.PrintWidthMm(widthMm), pageMm = model.PageWidthMm(drawW);
        int pageW = (int)Math.Round(Hi(pageMm));
        int pageH = (int)Math.Round(Hi(heightMm));

        // Use the driver's own paper size when one matches (e.g. "50 x 30mm"), otherwise a custom size.
        var paper = doc.PrinterSettings.PaperSizes.Cast<PaperSize>()
            .FirstOrDefault(p => Math.Abs(p.Width - pageW) <= 2 && Math.Abs(p.Height - pageH) <= 2)
            ?? new PaperSize($"{pageMm:0.#} x {heightMm:0.#}mm", pageW, pageH);

        doc.DefaultPageSettings.PaperSize = paper;
        doc.DefaultPageSettings.Landscape = false;
        doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        doc.OriginAtMargins = false;

        float leftMm = model.DefaultLeftMm(drawW) + offsetXMm;

        int page = 0;
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            // The origin sits at the printable area: move back to the paper's corner.
            g.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            var label = labelAt(page);
            try
            {
                g.DrawImage(label, new RectangleF(Hi(leftMm), 0, Hi(drawW), Hi(heightMm)));
            }
            finally
            {
                if (disposeLabels) label.Dispose();
            }

            page++;
            e.HasMorePages = page < count;
        };

        doc.Print();
    }
}
