using System.Text.Json;

namespace LabelPrinter;

/// <summary>Settings that survive a restart, stored in %APPDATA%\LabelPrinter\settings.json.</summary>
public sealed class AppSettings
{
    /// <summary>
    /// Horizontal fine adjustment in mm on top of the default placement (label against the head's right edge).
    /// Named differently from the old centred-placement value, so that one is not applied twice.
    /// </summary>
    public decimal LabelOffsetMm { get; set; }

    /// <summary>UI language code ("nb", "en"); null = follow Windows.</summary>
    public string? Language { get; set; }

    // Window position, so it stays put when the language changes and between runs.
    /// <summary>x, y, width, height of the window in its normal (not maximised) state.</summary>
    public int[]? WindowBounds { get; set; }
    public bool WindowMaximized { get; set; }

    // The last choices in the window.
    public string? Printer { get; set; }
    public string? LabelSize { get; set; }
    public decimal CustomWidthMm { get; set; } = 40;
    public decimal CustomHeightMm { get; set; } = 30;
    public string FontFamily { get; set; } = "Arial";
    public decimal FontSizePt { get; set; } = 14;
    public bool AutoFit { get; set; } = true;
    public bool Bold { get; set; } = true;
    public int HAlign { get; set; } = 1;
    public int VAlign { get; set; } = 1;
    public decimal PaddingMm { get; set; } = 1.5m;
    public bool Border { get; set; }
    public bool Rotate90 { get; set; }
    public bool Invert { get; set; }
    public bool ShowDots { get; set; }
    /// <summary>The label text; null = the sample text in the current language.</summary>
    public string? Text { get; set; }
    public int SplitterDistance { get; set; } = 300;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LabelPrinter", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged or unreadable file: start from defaults.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to save settings must never stop the user from printing.
        }
    }
}
