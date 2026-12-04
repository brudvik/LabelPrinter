using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>
/// Window frame details that only Windows' desktop window manager (DWM) can set: a dark title bar in dark
/// mode, a title bar in the window's own surface colour (so title, menu and toolbars read as one area, as in
/// Windows 11 apps), and rounded corners on menus and drop-down lists.
/// <para>
/// Every call is best effort: Windows 10 knows only the dark title bar, and older builds none of it; then
/// DwmSetWindowAttribute returns an error and the window keeps Windows' default frame.
/// </para>
/// </summary>
public static class WindowStyling
{
    private const int DwmwaUseImmersiveDarkMode = 20;   // Windows 10 20H1 and later
    private const int DwmwaWindowCornerPreference = 33; // Windows 11
    private const int DwmwaBorderColor = 34;            // Windows 11
    private const int DwmwaCaptionColor = 35;           // Windows 11
    private const int DwmwaTextColor = 36;              // Windows 11
    private const int DwmwcpRoundSmall = 3;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    /// <summary>
    /// Dark scroll bars on a Windows control that draws its own (a table, a list) in dark mode, through the
    /// theme Explorer uses in dark mode; the control's child scroll bars too. Nothing in light mode.
    /// </summary>
    public static void DarkScrollBars(Control control)
    {
        if (!Theme.IsDark) return;
        SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        foreach (Control child in control.Controls)
            if (child is ScrollBar) SetWindowTheme(child.Handle, "DarkMode_Explorer", null);
    }

    /// <summary>A COLORREF: 0x00BBGGRR.</summary>
    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    private static bool Set(IntPtr hwnd, int attribute, int value) =>
        DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int)) == 0;

    /// <summary>
    /// The frame of a main window or dialog: dark in dark mode; on Windows 11 the title bar takes the
    /// window's surface colour (and its text the theme's text colour) and the border a quiet line.
    /// </summary>
    public static void StyleFrame(Form form, Color caption)
    {
        if (!form.IsHandleCreated) return;
        var hwnd = form.Handle;
        Set(hwnd, DwmwaUseImmersiveDarkMode, Theme.IsDark ? 1 : 0);
        Set(hwnd, DwmwaCaptionColor, ColorRef(caption));
        Set(hwnd, DwmwaTextColor, ColorRef(Theme.Text));
        Set(hwnd, DwmwaBorderColor, ColorRef(Theme.Border));
    }

    /// <summary>Rounded corners (the small radius Windows 11 uses for menus) on a pop-up window.</summary>
    public static void RoundPopup(IntPtr hwnd) => Set(hwnd, DwmwaWindowCornerPreference, DwmwcpRoundSmall);

    /// <summary>
    /// For checking: whether Windows accepts the title bar colour (it can be set but not read back).
    /// Sets it again and returns Windows' answer (0 = accepted).
    /// </summary>
    internal static int SetCaptionResult(Form form, Color caption)
    {
        int value = ColorRef(caption);
        return DwmSetWindowAttribute(form.Handle, DwmwaCaptionColor, ref value, sizeof(int));
    }

    /// <summary>For checking: whether a window has the dark title bar.</summary>
    internal static bool? DarkTitleBar(Form form) =>
        DwmGetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, out int value, sizeof(int)) == 0 ? value != 0 : null;
}
