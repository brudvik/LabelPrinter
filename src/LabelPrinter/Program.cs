namespace LabelPrinter;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Changing the language closes the window and opens it again in the new language;
        // text and choices carry over through the saved settings.
        while (true)
        {
            Localization.Apply(AppSettings.Load().Language);
            using var form = new MainForm();
            Application.Run(form);
            if (!form.ReopenForLanguageChange) break;
        }
    }
}
