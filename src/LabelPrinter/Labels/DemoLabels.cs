#if DEBUG
using System.Text;

namespace LabelPrinter;

/// <summary>
/// Debug builds only: the demo set shown in the documentation's screenshots (docs/demo): six labels of
/// different kinds and sizes (all 40 mm wide, the widest an M110's 48 mm head prints whole), each built of
/// several layers (frames, lines, texts, codes, a motif), and the product list one of them prints from. The companies and products are made up. Written by the snapshot
/// step <c>makedemo=folder</c>, so the screenshots can be made again from the same files.
/// </summary>
internal static class DemoLabels
{
    private const string Font = "Segoe UI";

    /// <summary>The demo labels' file names, in the order their tabs open.</summary>
    public static readonly string[] Files =
        ["Product label.label", "Shipping label.label", "Asset tag.label", "Freezer label.label", "Guest Wi-Fi.label", "Name badge.label"];

    /// <summary>The list the product label prints from.</summary>
    public const string ListFile = "products.csv";

    /// <summary>Writes the demo labels and their list into <paramref name="folder"/>.</summary>
    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ListFile), ProductList(), new UTF8Encoding(true));
        LabelDocument[] labels = [Product(), Shipping(), AssetTag(), Freezer(), GuestWifi(), NameBadge()];
        for (int i = 0; i < labels.Length; i++) labels[i].Save(Path.Combine(folder, Files[i]));
    }

    private static string ProductList()
    {
        (string Product, string Size, string BestBefore, string Price, string Code, int Copies)[] rows =
        [
            ("Wild Blueberry Jam", "350 g", "31.10.2027", "59,90", "200123400001", 6),
            ("Lingonberry Preserve", "350 g", "30.11.2027", "54,90", "200123400002", 4),
            ("Cloudberry Jam", "250 g", "31.12.2027", "119,00", "200123400003", 2),
            ("Rhubarb & Vanilla", "350 g", "31.10.2027", "49,90", "200123400004", 6),
            ("Blackcurrant Jelly", "300 g", "30.09.2027", "52,50", "200123400005", 3),
            ("Strawberry Jam", "350 g", "31.08.2027", "47,90", "200123400006", 8),
            ("Sea Buckthorn Marmalade", "250 g", "31.01.2028", "74,90", "200123400007", 2),
            ("Plum & Cinnamon", "350 g", "30.11.2027", "56,00", "200123400008", 4),
        ];
        var csv = new StringBuilder("Product;Size;BestBefore;Price;EAN;Copies\r\n");
        foreach (var r in rows) csv.Append($"{r.Product};{r.Size};{r.BestBefore};{r.Price};{Ean(r.Code)};{r.Copies}\r\n");
        return csv.ToString();
    }

    /// <summary>A twelve-digit number with its EAN-13 check digit (in the 200–299 range kept for in-store use).</summary>
    private static string Ean(string twelve)
    {
        int sum = twelve.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return twelve + (10 - sum % 10) % 10;
    }

    // A jar label from the product list: the brand, the product, its date, the price and size in a dark box, the barcode.
    private static LabelDocument Product() => Label(40, 30,
        Frame(40, 30),
        Text("FJORDHAVEN PANTRY", 3, 2.4f, 22.5f, 2.6f, bold: false, hAlign: 0, spacing: 15),
        Text("{Product}", 3, 5.4f, 22.5f, 7.6f, hAlign: 0),
        Text("Best before {BestBefore}", 3, 13.3f, 22.5f, 3, bold: false, hAlign: 0),
        Text("kr\n{Price}", 27, 2.4f, 10.6f, 10.6f, inverted: true),
        Text("{Size}", 27, 13, 10.6f, 3.2f, bold: false, inverted: true),
        Rule(3, 17.6f, 34),
        Code(CodeType.Ean13, "{EAN}", 6, 18.6f, 28, 9.4f)) with
    { DataFile = ListFile, CopiesColumn = "Copies" };

    // A parcel label: who it is from, who it is for (large), the tracking as a QR code, the order and the parcel.
    private static LabelDocument Shipping() => Label(40, 60,
        Frame(40, 60),
        Text("FROM", 3, 3, 14, 2.4f, bold: false, hAlign: 0, spacing: 15),
        Text("Fjordhaven Pantry\nHavnegata 12, 3187 Horten", 3, 6, 34, 6, bold: false, hAlign: 0),
        Rule(3, 13.6f, 34),
        Text("SHIP TO", 3, 15.2f, 14, 2.4f, bold: false, hAlign: 0, spacing: 15),
        Text("Ingrid Solberg\nBryggeveien 7\n0250 Oslo", 3, 18.4f, 34, 15, hAlign: 0),
        Rule(3, 35.4f, 34),
        Code(CodeType.QrCode, "https://track.example/FH-04811", 3, 37.6f, 17, 17),
        Text("ORDER", 22, 37.8f, 15, 2.4f, bold: false, hAlign: 0, spacing: 15),
        Text("FH-04811", 22, 40.6f, 15, 4.2f, hAlign: 0),
        Text("PARCEL", 22, 46.6f, 15, 2.4f, bold: false, hAlign: 0, spacing: 15),
        Text("1 of 2  ·  1.4 kg", 22, 49.4f, 15, 3.4f, hAlign: 0));

    // An inventory tag: an owner band, the asset number that counts up per copy as a barcode (digits only, so it
    // stays short enough for the label), and where to return it.
    private static LabelDocument AssetTag() => Label(40, 20,
        Text("PROPERTY OF BRIGHTLINE IT", 0, 0, 40, 4.6f, inverted: true, spacing: 8),
        Code(CodeType.Code128, "{counter:000000}", 2.5f, 5.6f, 35, 9),
        Rule(2.5f, 15.6f, 35, 0.2m),
        Text("If found, please return to it@brightline.example", 2.5f, 16.4f, 35, 2.4f, bold: false)) with
    { CounterNext = 142 };

    // A freezer label: a snowflake, what it is, when it was frozen and when to use it by (today's date and 3 months on).
    private static LabelDocument Freezer() => Label(40, 30,
        Frame(40, 30),
        Motif("snowflake", 3, 3, 10, 10),
        Text("Chicken &\nleek soup", 14.5f, 3, 22.5f, 10, hAlign: 0),
        Rule(3, 15.6f, 34),
        Text("Frozen", 3, 17.4f, 12, 3.4f, bold: false, hAlign: 0),
        Text("{date:yyyy-MM-dd}", 15, 17.4f, 22, 3.4f, hAlign: 2),
        Text("Use by", 3, 22.4f, 12, 3.4f, bold: false, hAlign: 0),
        Text("{date+3m:yyyy-MM-dd}", 15, 22.4f, 22, 3.4f, hAlign: 2));

    // A Wi-Fi card for guests: scan the code to join, or type the network and password.
    private static LabelDocument GuestWifi() => Label(40, 30,
        Frame(40, 30),
        Code(CodeType.QrCode, WifiCode.Build(new WifiNetwork("Fjordhaven-Guest", "berries-and-jam")), 2.8f, 2.8f, 16.5f, 16.5f),
        Text("Scan to join", 2.8f, 19.8f, 16.5f, 2.6f, bold: false),
        Text("Guest Wi-Fi", 21, 3, 16, 5),
        Rule(21, 9.6f, 16),
        Text("NETWORK", 21, 10.8f, 16, 2.1f, bold: false, hAlign: 0, spacing: 12),
        Text("Fjordhaven-Guest", 21, 13.1f, 16, 3, hAlign: 0),
        Text("PASSWORD", 21, 17, 16, 2.1f, bold: false, hAlign: 0, spacing: 12),
        Text("berries-and-jam", 21, 19.3f, 16, 3, hAlign: 0),
        Rule(3, 24, 34, 0.2m),
        Text("Fjordhaven Pantry  ·  guest network", 3, 24.8f, 34, 2.6f, bold: false));

    // An event badge: a dark band with the event, the name large, the role, the place and date between two stars.
    private static LabelDocument NameBadge() => Label(40, 30,
        Text("NORDIC MAKERS DAY 2026", 0, 0, 40, 6, inverted: true, spacing: 6),
        Text("Kari Nordmann", 3, 8, 34, 8.5f),
        Rule(12, 18, 16),
        Text("Speaker  ·  Workshop B", 3, 19.4f, 34, 3.4f, bold: false),
        Motif("star", 3, 24, 3.6f, 3.6f),
        Text("Horten  ·  12 March", 8, 24.2f, 24, 3.2f, bold: false),
        Motif("star", 33.4f, 24, 3.6f, 3.6f));

    private static LabelDocument Label(int width, int height, params LabelElement?[] elements) => new()
    {
        LabelSize = $"{width} × {height} mm", WidthMm = width, HeightMm = height, AutoArrange = false,
        Elements = new ElementList(elements.OfType<LabelElement>()),
    };

    // Every text fits its box (the box sets the size), as the app's own templates do.
    private static TextElement Text(string text, float x, float y, float w, float h, bool bold = true, int hAlign = 1,
        bool inverted = false, decimal spacing = 0) =>
        (TextElement)new TextElement
        {
            Text = LabelDocument.NormalizeText(text), FontFamily = Font, Bold = bold, HAlign = hAlign, Inverted = inverted,
            LetterSpacing = spacing,
        }.Placed(new RectangleF(x, y, w, h), 0);

    private static CodeElement Code(CodeType type, string data, float x, float y, float w, float h) =>
        (CodeElement)new CodeElement { CodeType = type, Data = data }.Placed(new RectangleF(x, y, w, h), 0);

    private static PictureElement? Motif(string key, float x, float y, float w, float h) =>
        Motifs.PictureData(key) is string data
            ? (PictureElement)new PictureElement { Picture = data, Dither = false }.Placed(new RectangleF(x, y, w, h), 0)
            : null;

    private static ShapeElement Frame(float width, float height) =>
        (ShapeElement)new ShapeElement { Shape = ShapeKind.Rectangle, Rounded = true, StrokeMm = 0.4m }
            .Placed(new RectangleF(1, 1, width - 2, height - 2), 0);

    private static ShapeElement Rule(float x, float y, float w, decimal stroke = 0.3m) =>
        (ShapeElement)new ShapeElement { Shape = ShapeKind.Line, StrokeMm = stroke }.Placed(new RectangleF(x, y - 0.5f, w, 1), 0);
}
#endif
