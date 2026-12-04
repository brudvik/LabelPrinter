using System.Reflection;

namespace LabelPrinter;

/// <summary>A motif that can go on a label: its key (as stored in the code) and its name in the app's language.</summary>
public sealed record Motif(string Key, string Name);

/// <summary>
/// The motifs that come with the app: small one-colour drawings (a gift, a Christmas tree, a pumpkin …) for
/// gift tags and holiday labels. They are Microsoft's Fluent Emoji in the High Contrast style (MIT licence),
/// rendered to 256 × 256 PNG by <c>tools/build-motifs.py</c> and embedded in the app.
/// <para>
/// A motif goes on a label as its picture, in crisp black and white (no dot patterns): the label file then
/// holds the picture itself, so it opens the same anywhere, also without the motif in a later version.
/// </para>
/// </summary>
public static class Motifs
{
    /// <summary>The motifs' keys, in the picker's order: grouped by occasion.</summary>
    public static readonly string[] Keys =
    [
        "tree", "gift", "star", "snowflake", "bell", "candle", "cookie", "snowman",
        "fireworks", "sparkles",
        "rabbit", "egg", "chick", "tulip",
        "flag", "ribbon", "graduation",
        "pumpkin", "ghost", "bat", "candy", "web",
        "cake", "balloon", "party", "teddy",
        "heart", "ring", "bouquet", "dove", "church",
        "turkey",
    ];

    /// <summary>Every motif with its name in the app's language.</summary>
    public static IReadOnlyList<Motif> All() => [.. Keys.Select(k => new Motif(k, NameOf(k)))];

    /// <summary>The motif's name in the app's language ("Gave", "Juletre"), or the key if it has none.</summary>
    public static string NameOf(string key) =>
        Strings.ResourceManager.GetString("Motif" + char.ToUpperInvariant(key[0]) + key[1..], Strings.Culture) ?? key;

    /// <summary>The motif's PNG, as embedded; null for an unknown key.</summary>
    public static byte[]? Png(string key)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"LabelPrinter.Motifs.{key}.png");
        if (stream is null) return null;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>The motif as a label stores a picture (base64 PNG), or null for an unknown key.</summary>
    public static string? PictureData(string key) => Png(key) is byte[] png ? Convert.ToBase64String(png) : null;

    /// <summary>The motif as an image, for showing it in the picker; null for an unknown key.</summary>
    public static Bitmap? Image(string key) => LabelDocument.DecodePicture(PictureData(key));
}
