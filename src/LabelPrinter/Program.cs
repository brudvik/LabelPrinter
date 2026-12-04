namespace LabelPrinter;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // Changing the language or appearance closes the window and opens it again in the new language;
        // text and choices carry over through the saved settings.
        // A .label file given on the command line (e.g. double-clicked in Explorer) opens at start.
        string? open = args.FirstOrDefault(a => a.EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase));
        // One app at a time: with one already open, the file goes there (in a tab) and this start ends.
        if (!SingleInstance.Claim(open)) return;
        using var instance = SingleInstance.Current;
        // Printing for other programs runs for as long as the app does (not in tests or snapshot runs, which
        // have no instance of their own); started with --tray at sign-in, the window starts hidden.
        var startSettings = AppSettings.Load();
        Localization.Apply(startSettings.Language);
        ApplyTheme(startSettings.Theme);
        using var automation = instance is null ? null
            : AutomationHost.Start(startSettings.Automation, args.Contains(StartWithWindows.TrayArgument));
        while (true)
        {
            var settings = AppSettings.Load();
            Localization.Apply(settings.Language);
            ApplyTheme(settings.Theme);
            using var form = new MainForm(open);
            open = null;
            Application.Run(form);
            if (!form.ReopenWindow) break;
        }
    }

    /// <summary>Light, dark, or as Windows is set. Takes effect for windows opened afterwards.</summary>
    private static void ApplyTheme(string? theme)
    {
#pragma warning disable WFO5001 // dark mode is marked experimental in WinForms
        Application.SetColorMode(theme switch
        {
            "light" => SystemColorMode.Classic,
            "dark" => SystemColorMode.Dark,
            _ => SystemColorMode.System,
        });
#pragma warning restore WFO5001
    }
}
