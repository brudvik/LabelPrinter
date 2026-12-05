namespace LabelPrinter;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Velopack first: the setup program, an update and the uninstaller start the app to tell it something,
        // and it must answer here and end, not hand that start on to a copy already open.
        AppUpdater.RunInstallEvents();
        ApplicationConfiguration.Initialize();

        // Changing the language or appearance closes the window and opens it again in the new language;
        // text and choices carry over through the saved settings.
        // A .label file given on the command line (e.g. double-clicked in Explorer) opens at start.
        string? open = args.FirstOrDefault(a => a.EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase));
        // "print …": a job for the job list, not a file to open.
        JobRequest? job = null;
        if (CommandLineJob.IsPrintCommand(args))
        {
            Localization.Apply(AppSettings.Load().Language);
            job = CommandLineJob.Parse(args, out string? problem);
            if (job is null)
            {
                CommandLineJob.Tell(problem + Environment.NewLine + Environment.NewLine + Strings.CmdUsage);
                Environment.ExitCode = 2;
                return;
            }
            open = null;
        }
        // One app at a time: with one already open, the file (or job) goes there and this start ends.
        if (!SingleInstance.Claim(open, job is null ? null : CommandLineJob.ToLine(job))) return;
        using var instance = SingleInstance.Current;
        // Printing for other programs runs for as long as the app does (not in tests or snapshot runs, which
        // have no instance of their own); started with --tray at sign-in, the window starts hidden.
        var startSettings = AppSettings.Load();
        Localization.Apply(startSettings.Language);
        ApplyTheme(startSettings.Theme);
        // Started at sign-in, or only to print, with the icon beside the clock to come back by: the window starts
        // hidden. Never without the icon (no way in on), or the app would run where no one could reach it.
        bool hidden = (args.Contains(StartWithWindows.TrayArgument) || job is not null)
            && startSettings.Automation is { TakesJobs: true, KeepRunningInTray: true };
        using var automation = instance is null ? null : AutomationHost.Start(startSettings.Automation, hidden);
        if (automation is not null)
        {
            instance!.SetJobReceiver(line => { if (CommandLineJob.FromLine(line) is { } request) automation.Queue.Submit(request); });
            if (job is not null) automation.Queue.Submit(job);
        }
        bool restartForUpdate = false;
        while (true)
        {
            var settings = AppSettings.Load();
            Localization.Apply(settings.Language);
            ApplyTheme(settings.Theme);
            using var form = new MainForm(open);
            open = null;
            Application.Run(form);
            restartForUpdate = form.RestartForUpdate;
            if (!form.ReopenWindow) break;
        }
        // A downloaded update is put in place once the app is gone (and the app started again if asked).
        AppUpdater.ApplyOnExit(restartForUpdate);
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
