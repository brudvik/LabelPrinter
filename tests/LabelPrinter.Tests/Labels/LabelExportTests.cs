using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace LabelPrinter.Tests;

/// <summary>Labels exported as a PDF with a page per label, the label's size, and as a PNG at the printer's resolution.</summary>
public class LabelExportTests
{
    private static Bitmap Label(string text) => LabelRenderer.Render(
        new LabelDocument().WithMain(new TextElement { Text = text }, null, null).ToScene(DateTime.Now), out _);

    private static (byte[] Bytes, string Text) Pdf(int count)
    {
        using var stream = new MemoryStream();
        LabelExport.WritePdf(stream, count, i => Label($"Nr {i + 1}"), 40, 30);
        var bytes = stream.ToArray();
        return (bytes, Encoding.Latin1.GetString(bytes));
    }

    [Fact]
    public void A_pdf_has_a_page_per_label_of_the_labels_size()
    {
        var (_, text) = Pdf(3);
        Assert.StartsWith("%PDF-1.4", text);
        Assert.EndsWith("%%EOF\n", text);
        Assert.Contains("/Count 3", text);
        Assert.Equal(3, Regex.Matches(text, "/Type /Page ").Count);
        Assert.Contains("/MediaBox [0 0 113.386 85.039]", text); // 40 × 30 mm in points
    }

    [Fact]
    public void The_cross_reference_table_points_at_every_object()
    {
        var (bytes, text) = Pdf(2);
        int xref = int.Parse(Regex.Match(text, @"startxref\n(\d+)").Groups[1].Value);
        Assert.StartsWith("xref", text[xref..]);
        var entries = Regex.Matches(text[xref..], @"(\d{10}) 00000 n").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.Equal(2 + 2 * 3, entries.Count); // catalogue, pages, and page + contents + picture per label
        for (int i = 0; i < entries.Count; i++)
            Assert.StartsWith($"{i + 1} 0 obj", Encoding.Latin1.GetString(bytes, entries[i], 12));
    }

    [Fact]
    public void Each_page_holds_the_label_in_the_printers_dots()
    {
        var (bytes, text) = Pdf(1);
        var image = Regex.Match(text, @"/Width (\d+) /Height (\d+).*?/Length (\d+) >>\nstream\n", RegexOptions.Singleline);
        int w = int.Parse(image.Groups[1].Value), h = int.Parse(image.Groups[2].Value), length = int.Parse(image.Groups[3].Value);
        Assert.Equal((LabelRenderer.MmToDots(40), LabelRenderer.MmToDots(30)), (w, h));
        using var z = new ZLibStream(new MemoryStream(bytes, image.Index + image.Length, length), CompressionMode.Decompress);
        using var grey = new MemoryStream();
        z.CopyTo(grey);
        Assert.Equal(w * h, grey.Length);
        Assert.Contains(grey.ToArray(), b => b < 128); // the text is there
    }

    [Fact]
    public void A_png_opens_at_the_printers_resolution()
    {
        string path = Path.Combine(Path.GetTempPath(), $"export-{Guid.NewGuid():N}.png");
        try
        {
            using (var label = Label("PNG")) LabelExport.SavePng(label, path);
            using var back = new Bitmap(path);
            Assert.Equal(LabelRenderer.Dpi, back.HorizontalResolution, 0);
            Assert.Equal(LabelRenderer.MmToDots(40), back.Width);
        }
        finally { File.Delete(path); }
    }
}
