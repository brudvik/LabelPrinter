using System.Reflection;

namespace LabelPrinter;

/// <summary>
/// Who made the app, as the About box shows it. Read from the assembly (the project file's
/// <c>Authors</c> and its <c>Contact</c> metadata), so the name and address are written in one place.
/// </summary>
internal static class AppAuthor
{
    private static readonly Assembly App = typeof(AppAuthor).Assembly;

    /// <summary>The author's name (the assembly's company, which the project file's Authors also sets).</summary>
    public static string Name => App.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? "";

    /// <summary>The address to reach the author at.</summary>
    public static string Contact => App.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "Contact")?.Value ?? "";
}
