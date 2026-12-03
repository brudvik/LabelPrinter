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

    /// <summary>Width of the print head: 384 dots at 203 dpi.</summary>
    public const float HeadWidthMm = 48f;

    /// <summary>
    /// The cassette holds the roll about half a millimetre in from the head's right edge
    /// (tested on 40 × 30 mm labels: this placement prints them centred).
    /// </summary>
    public const float RightEdgeInsetMm = 0.5f;

    /// <summary>Where on the head a label of this width starts, without fine adjustment.</summary>
    public static float DefaultLeftMm(float labelWidthMm) =>
        labelWidthMm >= HeadWidthMm ? 0f : HeadWidthMm - labelWidthMm + RightEdgeInsetMm;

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
    public static void Print(string printerName, int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm,
        float offsetXMm = 0, string? printToFile = null) =>
        Print(printerName, count, labelAt, disposeLabels: true, widthMm, heightMm, offsetXMm, printToFile);

    private static void Print(string printerName, int count, Func<int, Bitmap> labelAt, bool disposeLabels,
        float widthMm, float heightMm, float offsetXMm, string? printToFile)
    {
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
        int pageW = (int)Math.Round(Hi(HeadWidthMm));
        int pageH = (int)Math.Round(Hi(heightMm));

        // Use the driver's own paper size when one matches (e.g. "50 x 30mm"), otherwise a custom size.
        var paper = doc.PrinterSettings.PaperSizes.Cast<PaperSize>()
            .FirstOrDefault(p => Math.Abs(p.Width - pageW) <= 2 && Math.Abs(p.Height - pageH) <= 2)
            ?? new PaperSize($"{HeadWidthMm:0.#} x {heightMm:0.#}mm", pageW, pageH);

        doc.DefaultPageSettings.PaperSize = paper;
        doc.DefaultPageSettings.Landscape = false;
        doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        doc.OriginAtMargins = false;

        float drawW = Math.Min(widthMm, HeadWidthMm);
        float leftMm = DefaultLeftMm(drawW) + offsetXMm;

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
