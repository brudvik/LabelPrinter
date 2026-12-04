using System.Text;
using ZXing;
using ZXing.OneD;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace LabelPrinter;

/// <summary>The kinds of code a label can carry.</summary>
public enum CodeType
{
    /// <summary>No code: a text-only label.</summary>
    None,

    /// <summary>A square 2D code. Holds any text, e.g. a web address; phones read it with the camera.</summary>
    QrCode,

    /// <summary>A linear barcode for letters, digits and punctuation (ASCII), as used on shelves and parcels.</summary>
    Code128,

    /// <summary>The 13-digit retail barcode (EAN-13 / GTIN-13) found on products in shops.</summary>
    Ean13,
}

/// <summary>
/// A code as a grid of modules (the smallest black or white squares or bars), before it is given a size.
/// The renderer turns each module into a whole number of printer dots, so edges stay sharp and scannable.
/// </summary>
public sealed class BarcodeMatrix
{
    private readonly bool[,] _modules;

    internal BarcodeMatrix(bool[,] modules, string? humanReadable)
    {
        _modules = modules;
        HumanReadable = humanReadable;
    }

    /// <summary>Modules across.</summary>
    public int Width => _modules.GetLength(0);

    /// <summary>Modules down: 1 for a linear barcode, whose bars simply run the full height.</summary>
    public int Height => _modules.GetLength(1);

    /// <summary>True for a linear barcode (Code 128, EAN-13), false for a 2D code (QR).</summary>
    public bool IsLinear => Height == 1;

    /// <summary>True where the module is black.</summary>
    public bool this[int x, int y] => _modules[x, y];

    /// <summary>
    /// The text to print under a linear barcode, e.g. all 13 digits of an EAN-13 including the check digit;
    /// null for a QR code.
    /// </summary>
    public string? HumanReadable { get; }
}

/// <summary>
/// Turns text into QR codes and barcodes, using the ZXing.Net library for the encoding itself.
/// Checks the input first so the user gets a clear message instead of a library exception.
/// </summary>
public static class BarcodeEncoder
{
    /// <summary>
    /// Quiet zone (white margin) kept around a code, in modules. The standards ask for more (QR 4 modules,
    /// EAN-13 11 on the left and 7 on the right), but on a 30 mm label that would leave little room for text,
    /// and phone cameras and hand scanners read reliably with these. The label's margin counts towards it.
    /// </summary>
    public static int QuietZoneModules(CodeType type) => type == CodeType.QrCode ? 2 : 7;

    /// <summary>
    /// Encodes <paramref name="data"/> as the given code type.
    /// Returns the modules, or null and a message for the user saying what is wrong with the input.
    /// Empty data gives neither: there is simply no code to draw.
    /// </summary>
    public static (BarcodeMatrix? Matrix, string? Error) Encode(CodeType type, string? data)
    {
        data = (data ?? "").Trim();
        if (type == CodeType.None || data.Length == 0)
            return (null, null);

        string? problem = Validate(type, data);
        if (problem is not null)
            return (null, problem);

        try
        {
            return (type switch
            {
                CodeType.QrCode => EncodeQr(data),
                CodeType.Code128 => Linear(new Code128Writer().encode(data), data),
                CodeType.Ean13 => Linear(new EAN13Writer().encode(data), data.Length == 12 ? data + Ean13CheckDigit(data) : data),
                _ => null,
            }, null);
        }
        catch (Exception ex) when (ex is ArgumentException or WriterException)
        {
            // Validate should have caught it; this is the safety net, e.g. a QR code too large to exist.
            return (null, Strings.CodeTooMuchData);
        }
    }

    /// <summary>What is wrong with the input for this code type, or null if it can be encoded.</summary>
    public static string? Validate(CodeType type, string data)
    {
        switch (type)
        {
            case CodeType.Ean13:
                if (data.Length is not (12 or 13) || !data.All(char.IsAsciiDigit))
                    return Strings.CodeEanDigits;
                char check = Ean13CheckDigit(data[..12]);
                if (data.Length == 13 && data[12] != check)
                    return string.Format(Strings.CodeEanCheckDigit, check);
                return null;

            case CodeType.Code128:
                // Code 128 has printable ASCII only (and control codes nobody types); æøå cannot be encoded.
                return data.All(c => c is >= ' ' and <= '~') ? null : Strings.CodeAsciiOnly;

            case CodeType.QrCode:
                // The largest QR code (version 40, level M) holds 2331 bytes; far more than fits on a label.
                return Encoding.UTF8.GetByteCount(data) > 2331 ? Strings.CodeTooMuchData : null;

            default:
                return null;
        }
    }

    /// <summary>
    /// The EAN-13 check digit for the first 12 digits: weights 1,3,1,3,… from the left,
    /// then whatever brings the sum up to a multiple of ten.
    /// </summary>
    public static char Ean13CheckDigit(string first12)
    {
        int sum = 0;
        for (int i = 0; i < 12; i++)
            sum += (first12[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return (char)('0' + (10 - sum % 10) % 10);
    }

    private static BarcodeMatrix EncodeQr(string data)
    {
        var hints = new Dictionary<EncodeHintType, object>
        {
            // No margin from the library: the renderer adds the quiet zone itself, minus the label's margin.
            [EncodeHintType.MARGIN] = 0,
            // Level M survives about 15 % damage (a scratch or a smudge from the print head) at modest size.
            [EncodeHintType.ERROR_CORRECTION] = ErrorCorrectionLevel.M,
        };
        // Scanners assume ISO-8859-1 (which has æøå) unless told otherwise. Only text beyond it (e.g. emoji,
        // Greek) needs UTF-8, which adds a marker some older scanners ignore.
        if (!IsLatin1(data))
            hints[EncodeHintType.CHARACTER_SET] = "UTF-8";

        var bits = new QRCodeWriter().encode(data, BarcodeFormat.QR_CODE, 0, 0, hints);
        var modules = new bool[bits.Width, bits.Height];
        for (int y = 0; y < bits.Height; y++)
            for (int x = 0; x < bits.Width; x++)
                modules[x, y] = bits[x, y];
        return new BarcodeMatrix(modules, null);
    }

    /// <summary>
    /// A linear code from ZXing's bar pattern. ZXing pads it with a quiet zone of its own;
    /// that is trimmed here so all codes come out the same way (black at both ends).
    /// </summary>
    private static BarcodeMatrix Linear(bool[] bars, string humanReadable)
    {
        int first = Array.IndexOf(bars, true);
        int last = Array.LastIndexOf(bars, true);
        var modules = new bool[last - first + 1, 1];
        for (int i = first; i <= last; i++)
            modules[i - first, 0] = bars[i];
        return new BarcodeMatrix(modules, humanReadable);
    }

    /// <summary>True if every character is in ISO-8859-1 (code points up to 0xFF).</summary>
    private static bool IsLatin1(string s) => s.All(c => c <= 0xFF);
}
