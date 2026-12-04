using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace LabelPrinter;

/// <summary>
/// Labels as files for other programs: a PNG picture of one label, or a PDF with one page per label, each
/// page the label's own size. Both hold the labels exactly as the printer makes them (its dots, at its
/// resolution), so what is sent to a print shop or put in a document is what the label printer prints.
/// The PDF is written here (one picture per page, compressed), without a PDF library.
/// </summary>
public static class LabelExport
{
    /// <summary>Saves a rendered label as PNG, marked with the printer's resolution so it opens at its real size.</summary>
    public static void SavePng(Bitmap label, string path)
    {
        label.SetResolution(LabelRenderer.Dpi, LabelRenderer.Dpi);
        label.Save(path, ImageFormat.Png);
    }

    /// <summary>
    /// Writes a PDF of <paramref name="count"/> labels, label i drawn by <paramref name="labelAt"/> (and disposed
    /// here), each on a page of <paramref name="widthMm"/> × <paramref name="heightMm"/>.
    /// </summary>
    public static void SavePdf(string path, int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm)
    {
        using var file = File.Create(path);
        WritePdf(file, count, labelAt, widthMm, heightMm);
    }

    /// <summary>The PDF itself, to any stream (see <see cref="SavePdf"/>).</summary>
    public static void WritePdf(Stream output, int count, Func<int, Bitmap> labelAt, float widthMm, float heightMm)
    {
        var pdf = new PdfWriter(output);
        float w = widthMm / 25.4f * 72, h = heightMm / 25.4f * 72; // points
        // Objects: 1 catalogue, 2 page list, then for each page: page, contents, picture.
        int firstPage = 3;
        var pageIds = Enumerable.Range(0, count).Select(i => firstPage + i * 3).ToList();
        pdf.Header();
        pdf.Object(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Object(2, $"<< /Type /Pages /Count {count} /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] >>");
        for (int i = 0; i < count; i++)
        {
            int page = pageIds[i], contents = page + 1, image = page + 2;
            using var label = labelAt(i);
            var (grey, pw, ph) = Grey(label);
            string size = $"{Num(w)} {Num(h)}";
            pdf.Object(page, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {size}] " +
                $"/Resources << /XObject << /L {image} 0 R >> >> /Contents {contents} 0 R >>");
            pdf.Stream(contents, "", Encoding.ASCII.GetBytes($"q {size.Replace(" ", " 0 0 ")} 0 0 cm /L Do Q"));
            pdf.Stream(image, $"/Type /XObject /Subtype /Image /Width {pw} /Height {ph} /ColorSpace /DeviceGray " +
                "/BitsPerComponent 8 /Interpolate false", grey);
        }
        pdf.End(rootId: 1);
    }

    private static string Num(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The label's pixels as grey bytes, row by row from the top.</summary>
    private static (byte[] Grey, int Width, int Height) Grey(Bitmap label)
    {
        int w = label.Width, h = label.Height;
        var data = label.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new byte[data.Stride];
            var grey = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (int x = 0; x < w; x++)
                {
                    int i = x * 4; // B, G, R, A
                    grey[y * w + x] = (byte)((row[i] * 114 + row[i + 1] * 587 + row[i + 2] * 299) / 1000);
                }
            }
            return (grey, w, h);
        }
        finally { label.UnlockBits(data); }
    }

    /// <summary>Writes numbered objects, remembering where each starts for the cross-reference table at the end.</summary>
    private sealed class PdfWriter(Stream output)
    {
        private readonly SortedDictionary<int, long> _offsets = [];

        private void Write(string text) => Write(Encoding.ASCII.GetBytes(text));
        private void Write(byte[] bytes) => output.Write(bytes);

        public void Header()
        {
            Write("%PDF-1.4\n");
            Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']); // marks the file as binary
        }

        public void Object(int id, string body)
        {
            _offsets[id] = output.Position;
            Write($"{id} 0 obj\n{body}\nendobj\n");
        }

        /// <summary>A stream object, compressed (zlib, as /FlateDecode).</summary>
        public void Stream(int id, string dictionary, byte[] data)
        {
            using var packed = new MemoryStream();
            using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
            _offsets[id] = output.Position;
            Write($"{id} 0 obj\n<< {dictionary} /Filter /FlateDecode /Length {packed.Length} >>\nstream\n");
            Write(packed.ToArray());
            Write("\nendstream\nendobj\n");
        }

        public void End(int rootId)
        {
            long xref = output.Position;
            int size = _offsets.Keys.Max() + 1;
            var table = new StringBuilder($"xref\n0 {size}\n0000000000 65535 f \n");
            for (int id = 1; id < size; id++)
                table.Append(_offsets.TryGetValue(id, out long at) ? $"{at:D10} 00000 n \n" : "0000000000 65535 f \n");
            Write(table.ToString());
            Write($"trailer\n<< /Size {size} /Root {rootId} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        }
    }
}
