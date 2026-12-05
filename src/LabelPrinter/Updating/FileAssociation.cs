using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LabelPrinter;

/// <summary>
/// Makes .label files open in the app when double-clicked, for the signed-in user only (HKCU, no admin
/// rights). The setup program registers it after installing and the uninstaller removes it again
/// (see <see cref="AppUpdater.RunInstallEvents"/>).
/// </summary>
internal static class FileAssociation
{
    /// <summary>The file type's own name in the registry, which the .label extension points to.</summary>
    public const string ProgId = "LabelPrinter.Label";

    private const string Classes = @"Software\Classes";

    /// <summary>The command Explorer runs to open a file: the app, with the file in quotes.</summary>
    public static string OpenCommand(string exe) => $"\"{exe}\" \"%1\"";

    /// <summary>Registers .label for the app at <paramref name="exe"/> (by default this running app).</summary>
    public static void Register(string? exe = null)
    {
        exe ??= Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            using (var type = Registry.CurrentUser.CreateSubKey($@"{Classes}\{ProgId}"))
            {
                type.SetValue("", Strings.FileTypeName);
                using (var icon = type.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{exe}\",0");
                using (var open = type.CreateSubKey(@"shell\open\command")) open.SetValue("", OpenCommand(exe));
            }
            using (var ext = Registry.CurrentUser.CreateSubKey($@"{Classes}\{LabelDocument.FileExtension}"))
            {
                ext.SetValue("", ProgId);
                using var openWith = ext.CreateSubKey("OpenWithProgids");
                openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
            }
            TellExplorer();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    /// <summary>Removes the registration again; .label files are left to whatever else is set up for them.</summary>
    public static void Remove()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree($@"{Classes}\{ProgId}", throwOnMissingSubKey: false);
            using (var ext = Registry.CurrentUser.OpenSubKey($@"{Classes}\{LabelDocument.FileExtension}", writable: true))
            {
                if (ext is not null)
                {
                    // Only our own entries: another program may have taken .label over since.
                    if (ext.GetValue("") as string == ProgId) ext.DeleteValue("", throwOnMissingValue: false);
                    using var openWith = ext.OpenSubKey("OpenWithProgids", writable: true);
                    openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
                }
            }
            TellExplorer();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    // Explorer caches file types and icons; this tells it to read them again.
    private static void TellExplorer() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
