namespace LabelPrinter;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // Changing the language closes the window and opens it again in the new language;
        // text and choices carry over through the saved settings.
        // A .label file given on the command line (e.g. double-clicked in Explorer) opens at start.
        string? open = args.FirstOrDefault(a => a.EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase));
        while (true)
        {
            Localization.Apply(AppSettings.Load().Language);
            using var form = new MainForm(open);
            open = null;
            Application.Run(form);
            if (!form.ReopenForLanguageChange) break;
        }
    }
}
