using System.Text.Json;

namespace LabelPrinter;

/// <summary>Settings that survive a restart, stored in %APPDATA%\LabelPrinter\settings.json.</summary>
public sealed class AppSettings
{
    public const int MaxRecentFiles = 8;

    /// <summary>
    /// Horizontal fine adjustment in mm on top of the default placement (label against the head's right edge).
    /// Named differently from the old centred-placement value, so that one is not applied twice.
    /// </summary>
    public decimal LabelOffsetMm { get; set; }

    /// <summary>
    /// How dark direct USB printing is, 1–15 (6 = normal, as the driver prints). A setting of this PC and
    /// printer, like the offset, not of a label: it depends on the label roll and the printer's wear.
    /// </summary>
    public int Density { get; set; } = DirectPrinter.DefaultDensity;

    /// <summary>UI language code ("nb", "en"); null = follow Windows.</summary>
    public string? Language { get; set; }

    /// <summary>"light", "dark", or null = follow Windows.</summary>
    public string? Theme { get; set; }

    /// <summary>The label on screen when the app was closed.</summary>
    public LabelDocument? Session { get; set; }

    /// <summary>The .label file the session belongs to, if any.</summary>
    public string? CurrentFile { get; set; }

    /// <summary>The labels open in tabs when the app was closed (null or one: only the session).</summary>
    public List<SavedTab>? Tabs { get; set; }

    /// <summary>Which of <see cref="Tabs"/> was shown, from 0.</summary>
    public int ActiveTab { get; set; }

    /// <summary>Set while the app runs, cleared when it closes: still set at a start, the last run stopped without closing.</summary>
    public bool Running { get; set; }

    /// <summary>Most recently used label files, newest first.</summary>
    public List<string> RecentFiles { get; set; } = [];

    // Window and view.
    /// <summary>
    /// The chosen printer: "usb" for direct USB, "bt:" and a Bluetooth address for a Bluetooth printer,
    /// otherwise a Windows printer's name.
    /// </summary>
    public string? Printer { get; set; }

    /// <summary>Bluetooth printers connected from this PC, offered in the printer list.</summary>
    public List<SavedBluetoothPrinter> BluetoothPrinters { get; set; } = [];

    /// <summary>
    /// The model chosen for a printer (by the key in <see cref="Printer"/>), e.g. "m220"; "driver" = measured from
    /// its Windows driver. A printer not listed gets one guessed from its name (see <see cref="PrinterModel"/>).
    /// </summary>
    public Dictionary<string, string> PrinterModels { get; set; } = [];

    /// <summary>Label sizes of the user's own, saved under a name, shown after the sizes sold for the printer.</summary>
    public List<SavedLabelSize> LabelSizes { get; set; } = [];
    /// <summary>Printing for other programs: the watched folder, the web address, the job list's rules.</summary>
    public AutomationSettings Automation { get; set; } = new();

    public bool ShowDots { get; set; }

    /// <summary>Look for a newer version at every start (View › Updates); on unless turned off.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Rulers in millimetres along the label's edges (View › Rulers); on unless turned off.</summary>
    public bool ShowRulers { get; set; } = true;

    /// <summary>Elements dragged on the label come to rest on a millimetre grid (View › Snap to grid).</summary>
    public bool SnapToGrid { get; set; }

    /// <summary>The layers panel's height in logical pixels (0: the default).</summary>
    public int LayersPanelHeight { get; set; }
    /// <summary>x, y, width, height of the window in its normal (not maximised) state.</summary>
    public int[]? WindowBounds { get; set; }
    public bool WindowMaximized { get; set; }
    public int SplitterDistance { get; set; } = 300;

    public void AddRecentFile(string path)
    {
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > MaxRecentFiles)
            RecentFiles.RemoveRange(MaxRecentFiles, RecentFiles.Count - MaxRecentFiles);
    }

    /// <summary>
    /// The app's own folder under the user's AppData: settings, and the user's templates. LABELPRINTER_SETTINGS_DIR
    /// puts it elsewhere, so a test run can start, change and close the app without touching the user's own.
    /// </summary>
    public static string Folder => Environment.GetEnvironmentVariable("LABELPRINTER_SETTINGS_DIR") is { Length: > 0 } dir ? dir
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LabelPrinter");

    private static string FilePath => Path.Combine(Folder, "settings.json");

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

/// <summary>A Bluetooth printer remembered in the settings.</summary>
/// <param name="Address">As 95:4A:DE:51:3B:1F.</param>
/// <param name="Name">The name it gave itself, e.g. Q199E63C4380820.</param>
public sealed record SavedBluetoothPrinter(string Address, string Name);

/// <summary>A label size the user saved.</summary>
/// <param name="Name">What they called it, e.g. "Glass 35 × 25"; also the key a label file stores.</param>
/// <param name="WidthMm">How wide it prints, in millimetres.</param>
/// <param name="HeightMm">How tall it is.</param>
public sealed record SavedLabelSize(string Name, float WidthMm, float HeightMm);

/// <summary>A label open in a tab when the app closed: as it was, and the .label file it belongs to, if any.</summary>
public sealed class SavedTab
{
    public LabelDocument? Document { get; set; }
    public string? File { get; set; }
}
