namespace LabelPrinter;

/// <summary>Where a label narrower than the print head lands on it.</summary>
public enum HeadPlacement
{
    /// <summary>Against the head's right edge, as the M110's cassette holds the roll.</summary>
    Right,
    /// <summary>In the middle of the head, as a roll held by guides on both sides is.</summary>
    Centre,
    /// <summary>The driver's page is the label itself (a Windows printer that knows its labels): no placing.</summary>
    Page,
}

/// <summary>A size of label sold on rolls, in millimetres as it is sold (a 50 mm label may print narrower).</summary>
public sealed record LabelStock(float WidthMm, float HeightMm)
{
    /// <summary>
    /// "40 × 30 mm": the name in the size list, and the key a label file stores, so written the same in every
    /// language (a point for decimals, as sizes rarely have any).
    /// </summary>
    public string Name => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{WidthMm:0.#} × {HeightMm:0.#} mm");
}

/// <summary>
/// What the app needs to know about a kind of printer: how wide it prints, where a label lies on its head,
/// whether it takes the app's own commands (USB and Bluetooth without a driver), and the label sizes sold
/// for it. The M110 is the one tested; the others are set from what is known of them and marked untested.
/// </summary>
/// <param name="Key">How the model is stored in the settings.</param>
/// <param name="Name">The name shown to the user.</param>
/// <param name="HeadWidthMm">How wide the head prints (a label wider than this is printed this wide).</param>
/// <param name="RightInsetMm">With <see cref="HeadPlacement.Right"/>: how far in from the head's edge the roll lies.</param>
/// <param name="Direct">Whether it takes the M110's commands, so it can print without a Windows driver.</param>
/// <param name="Tested">Whether it has been tried with this app.</param>
/// <param name="Stock">Label sizes sold for it, most common first.</param>
public sealed record PrinterModel(string Key, string Name, float HeadWidthMm, HeadPlacement Placement, float RightInsetMm,
    bool Direct, bool Tested, IReadOnlyList<LabelStock> Stock)
{
    /// <summary>The narrowest label the printers take.</summary>
    public const float MinLabelWidthMm = 10;

    /// <summary>
    /// The Phomemo M110 / M110S (Clas Ohlson BT-M110): 48 mm head (384 dots at 203 dpi), labels 20–50 mm wide.
    /// Its cassette holds the roll half a millimetre in from the head's right edge (measured on 40 × 30 mm).
    /// </summary>
    public static readonly PrinterModel M110 = new("m110", "Phomemo M110 / M110S", 48, HeadPlacement.Right, 0.5f,
        Direct: true, Tested: true, Stock50);

    /// <summary>The Phomemo M120: the M110's commands and widths (reported by phomemo-tools). Not tested.</summary>
    public static readonly PrinterModel M120 = M110 with { Key = "m120", Name = "Phomemo M120", Tested = false };

    /// <summary>
    /// The Phomemo M220 / M221: labels up to 80 mm on a 72 mm head (576 dots at 203 dpi, so 72.1 mm), the roll
    /// held in the middle. Said to take the M110's commands. Not tested.
    /// </summary>
    public static readonly PrinterModel M220 = new("m220", "Phomemo M220 / M221", 72.1f, HeadPlacement.Centre, 0,
        Direct: true, Tested: false, [.. Stock50, new(60, 40), new(70, 40), new(80, 50), new(80, 80)]);

    /// <summary>The models that can be chosen, the tested one first.</summary>
    public static IReadOnlyList<PrinterModel> Known => [M110, M120, M220];

    /// <summary>The known model stored as <paramref name="key"/>, or null.</summary>
    public static PrinterModel? Find(string? key) => Known.FirstOrDefault(m => m.Key == key);

    /// <summary>
    /// Any other Windows printer, measured from its driver: as wide as the widest paper it offers (at most
    /// 120 mm, a big label printer), its pages the labels themselves, and its own paper sizes as the labels.
    /// </summary>
    public static PrinterModel FromDriver(string printerName, IEnumerable<SizeF> paperMm)
    {
        var stock = paperMm.Where(p => p.Width >= MinLabelWidthMm && p.Width <= 120 && p.Height >= 5 && p.Height <= 300)
            .Select(p => new LabelStock(MathF.Round(p.Width, 1), MathF.Round(p.Height, 1)))
            .Distinct().ToList();
        float head = stock.Count > 0 ? stock.Max(s => s.WidthMm) : 100;
        return new("driver", printerName, head, HeadPlacement.Page, 0, Direct: false, Tested: false, stock);
    }

    /// <summary>The usual Phomemo rolls up to 50 mm wide, the commonest first.</summary>
    private static LabelStock[] Stock50 =>
    [
        new(40, 30), new(50, 30), new(30, 20), new(40, 20), new(40, 40), new(40, 60),
        new(50, 20), new(50, 25), new(50, 50), new(50, 70), new(50, 80),
    ];

    /// <summary>How wide a label of <paramref name="labelWidthMm"/> prints: no wider than the head.</summary>
    public float PrintWidthMm(float labelWidthMm) => Math.Min(labelWidthMm, HeadWidthMm);

    /// <summary>The width of the page sent: the whole head, or the label itself when the page is the label.</summary>
    public float PageWidthMm(float printWidthMm) => Placement == HeadPlacement.Page ? printWidthMm : HeadWidthMm;

    /// <summary>Where on the page a label of this (printed) width starts, before the user's fine adjustment.</summary>
    public float DefaultLeftMm(float printWidthMm)
    {
        if (printWidthMm >= HeadWidthMm || Placement == HeadPlacement.Page) return 0;
        return Placement == HeadPlacement.Right ? HeadWidthMm - printWidthMm + RightInsetMm : (HeadWidthMm - printWidthMm) / 2;
    }
}
