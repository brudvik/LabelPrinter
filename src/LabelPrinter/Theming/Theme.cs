using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Microsoft.Win32;

namespace LabelPrinter;

/// <summary>
/// The app's look in one place: colours for light and dark mode, Windows' accent colour, the UI font and how
/// large text should be. Everything is read when the window opens (a theme change reopens the window).
/// <para>
/// The colours follow Windows 11: a calm grey surface for the window and its bars, white (or dark grey) cards for
/// content, subtle hover and pressed shades, and the user's accent colour for the main action and selections.
/// </para>
/// </summary>
public static class Theme
{
    /// <summary>Whether the app runs in dark mode (as chosen in the app, or as Windows is set).</summary>
    public static bool IsDark => SystemColors.Window.GetBrightness() < 0.5f;

    // ---------- colours ----------

    /// <summary>The window behind everything: menu, toolbars, status bar, and around the cards.</summary>
    public static Color Surface => IsDark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);

    /// <summary>Content areas (the text column's cards, dialogs' upper part).</summary>
    public static Color Card => IsDark ? Color.FromArgb(43, 43, 43) : Color.White;

    /// <summary>Text boxes and other inputs inside cards: a shade set apart from the card.</summary>
    public static Color Input => IsDark ? Color.FromArgb(31, 31, 31) : Color.FromArgb(251, 251, 251);

    /// <summary>The thin line around cards and inputs.</summary>
    public static Color Border => IsDark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(224, 224, 224);

    /// <summary>Separators between groups.</summary>
    public static Color Divider => IsDark ? Color.FromArgb(64, 64, 64) : Color.FromArgb(214, 214, 214);

    /// <summary>Behind the label preview: darker than the surface, so the white label stands out.</summary>
    public static Color Canvas => IsDark ? Color.FromArgb(24, 24, 24) : Color.FromArgb(226, 226, 228);

    /// <summary>Menus and drop-down panels.</summary>
    public static Color Flyout => IsDark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(249, 249, 249);

    public static Color Text => IsDark ? Color.FromArgb(255, 255, 255) : Color.FromArgb(26, 26, 26);
    public static Color TextSecondary => IsDark ? Color.FromArgb(200, 200, 200) : Color.FromArgb(96, 96, 96);
    public static Color TextDisabled => IsDark ? Color.FromArgb(120, 120, 120) : Color.FromArgb(160, 160, 160);

    /// <summary>A control under the mouse.</summary>
    public static Color Hover => IsDark ? Color.White.WithAlpha(16) : Color.Black.WithAlpha(10);

    /// <summary>A control being pressed: as Windows 11, a little fainter than hover, so the press reads as "sinking".</summary>
    public static Color Pressed => IsDark ? Color.White.WithAlpha(10) : Color.Black.WithAlpha(6);

    /// <summary>A toggle that is on (bold, border …): a tint of the accent colour.</summary>
    public static Color Checked => Accent.WithAlpha(IsDark ? 70 : 40);

    /// <summary>Status colours that read on both backgrounds.</summary>
    public static Color Success => IsDark ? Color.FromArgb(108, 203, 95) : Color.FromArgb(15, 123, 15);
    public static Color Caution => IsDark ? Color.FromArgb(252, 225, 0) : Color.FromArgb(157, 93, 0);
    public static Color Critical => IsDark ? Color.FromArgb(255, 153, 164) : Color.FromArgb(196, 43, 28);

    // ---------- accent ----------

    private static readonly Lazy<(Color Accent, Color Light, Color Dark)> Accents = new(ReadAccent);

    /// <summary>
    /// The user's Windows accent colour, adjusted for the mode: a deeper shade on light backgrounds and a lighter
    /// one on dark backgrounds, as Windows 11 itself does, so it always has enough contrast.
    /// A grey accent (Windows offers several) would make the Print button look like plain black or grey and
    /// toggles that are on hard to tell from off; then Windows' default blue is used instead.
    /// </summary>
    public static Color Accent => IsDark ? Accents.Value.Light : Accents.Value.Dark;

    /// <summary>Text on an accent-coloured fill.</summary>
    public static Color OnAccent => IsDark ? Color.Black : Color.White;

    private static (Color, Color, Color) ReadAccent()
    {
        try
        {
            var ui = new Windows.UI.ViewManagement.UISettings();
            static Color C(Windows.UI.Color c) => Color.FromArgb(c.A, c.R, c.G, c.B);
            if (IsGrey(C(ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent)))) return DefaultAccent;
            return (C(ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent)),
                C(ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentLight2)),
                C(ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentDark1)));
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or TypeInitializationException or PlatformNotSupportedException)
        {
            return DefaultAccent;
        }
    }

    /// <summary>Windows' default blue: the accent itself, its light shade (for dark mode) and its dark shade.</summary>
    private static readonly (Color, Color, Color) DefaultAccent =
        (Color.FromArgb(0, 120, 212), Color.FromArgb(153, 235, 255), Color.FromArgb(0, 90, 158));

    /// <summary>Whether a colour is so little saturated it reads as grey.</summary>
    internal static bool IsGrey(Color c) => c.GetSaturation() < 0.2f || Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) < 24;

    // ---------- text size and font ----------

    /// <summary>
    /// How much larger the user wants text: Windows' "Text size" setting (Accessibility), 1.0 to 2.25.
    /// <c>LABELPRINTER_TEXT_SCALE</c> overrides it, to check the layout with large text without changing Windows.
    /// </summary>
    public static float TextScale { get; } = ReadTextScale();

    private static float ReadTextScale()
    {
        if (float.TryParse(Environment.GetEnvironmentVariable("LABELPRINTER_TEXT_SCALE"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float forced))
            return Math.Clamp(forced, 1f, 2.25f);
        try
        {
            return Math.Clamp((float)new Windows.UI.ViewManagement.UISettings().TextScaleFactor, 1f, 2.25f);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or TypeInitializationException or PlatformNotSupportedException)
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) is int percent
                ? Math.Clamp(percent / 100f, 1f, 2.25f)
                : 1f;
        }
    }

    /// <summary>Windows 11's UI typeface where it exists, otherwise Segoe UI (Windows 10).</summary>
    public static string FontFamily { get; } = PickFamily();

    private static string PickFamily()
    {
        using var fonts = new InstalledFontCollection();
        return fonts.Families.Any(f => f.Name == "Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
    }

    /// <summary>The UI font at a size in points (9 = normal UI text), grown by the user's text size setting.</summary>
    public static Font UiFont(float points = 9f, FontStyle style = FontStyle.Regular) =>
        new(FontFamily, points * TextScale, style);

    /// <summary>The semibold face for headings, or null where none is installed (then bold is used).</summary>
    private static readonly string? SemiboldFamily = PickSemibold();

    private static string? PickSemibold()
    {
        string semibold = FontFamily == "Segoe UI Variable Text" ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
        using var fonts = new InstalledFontCollection();
        return fonts.Families.Any(f => f.Name == semibold) ? semibold : null;
    }

    /// <summary>The semibold face for headings, where installed (falls back to bold).</summary>
    public static Font HeadingFont(float points = 10f) => SemiboldFamily is string family
        ? new Font(family, points * TextScale)
        : new Font(FontFamily, points * TextScale, FontStyle.Bold);

    // ---------- drawing helpers ----------

    /// <summary>The colour with another opacity (0–255).</summary>
    public static Color WithAlpha(this Color c, int alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>
    /// A see-through colour laid over a solid one, as one solid colour: for controls that cannot draw see-through
    /// colours (a table's cells).
    /// </summary>
    public static Color Blend(this Color top, Color under)
    {
        float a = top.A / 255f;
        int Mix(int t, int u) => (int)Math.Round(t * a + u * (1 - a));
        return Color.FromArgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    /// <summary>A rectangle with rounded corners, for cards, buttons and highlights.</summary>
    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Fills a rounded rectangle, smoothly.</summary>
    public static void FillRounded(Graphics g, Color color, RectangleF r, float radius)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        g.SmoothingMode = smoothing;
    }

    /// <summary>Draws a rounded rectangle's outline, smoothly, inside <paramref name="r"/>.</summary>
    public static void DrawRounded(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var inset = RectangleF.Inflate(r, -width / 2f, -width / 2f);
        using var path = RoundedRect(inset, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
        g.SmoothingMode = smoothing;
    }
}
