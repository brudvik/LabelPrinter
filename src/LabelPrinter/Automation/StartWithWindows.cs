using Microsoft.Win32;

namespace LabelPrinter;

/// <summary>
/// Starting the app when the user signs in to Windows, beside the clock (with --tray), so other programs can
/// have labels printed without anyone opening it: an entry under the user's own Run key, no admin rights.
/// </summary>
public static class StartWithWindows
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LabelPrinter";

    /// <summary>The argument the sign-in start is given, so the window starts hidden.</summary>
    public const string TrayArgument = "--tray";

    /// <summary>Adds or removes the start at sign-in (for this app's own file, wherever it is now).</summary>
    public static void Set(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) key.SetValue(ValueName, $"\"{Application.ExecutablePath}\" {TrayArgument}");
            else if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }
}
