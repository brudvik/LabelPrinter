namespace LabelPrinter;

/// <summary>
/// What the app needs to the window it prints through and shows: brought forward (from the tray), the job
/// list opened, the app ended. The main window is it; kept to these so the automation does not reach into it.
/// </summary>
public interface IJobWindow
{
    /// <summary>Shows the window (it may be hidden beside the clock) and brings it forward.</summary>
    void ShowFromTray();

    /// <summary>Shows the job list.</summary>
    void ShowJobs();

    /// <summary>Ends the app (asking about unsaved labels as closing the window does).</summary>
    void ExitApp();
}

/// <summary>
/// Printing for other programs, for as long as the app runs (across the window being reopened for a new
/// language): the job list, the watched folder, the web address, and the icon beside the clock. Started
/// once by Program and reached through <see cref="Current"/>; the window lends it a printer and itself.
/// Not started in tests and debug snapshot runs, so they never take jobs.
/// </summary>
public sealed class AutomationHost : IDisposable
{
    private readonly AutomationTray _tray;
    private IJobWindow? _window;
    private InboxWatcher? _inbox;
    private HttpApi? _http;
    private bool _applied;   // settings were put in force before (so a change of the start at sign-in is the user's)

    private AutomationHost(AutomationSettings settings, bool startHidden)
    {
        Settings = settings;
        StartHidden = startHidden;
        Queue = new JobQueue(() => Settings, new TemplateLibrary());
        _tray = new AutomationTray(this);
    }

    /// <summary>The app's own, once started; null in tests and snapshot runs.</summary>
    public static AutomationHost? Current { get; private set; }

    /// <summary>The job list every way in puts its jobs on.</summary>
    public JobQueue Queue { get; }

    /// <summary>The settings in force.</summary>
    public AutomationSettings Settings { get; private set; }

    /// <summary>Whether the app was started to run beside the clock (at sign-in): the window starts hidden.</summary>
    public bool StartHidden { get; set; }

    /// <summary>Why the watched folder or the web address is not working, or null when they are (or are off).</summary>
    public string? Problem { get; private set; }

    /// <summary>The settings changed, or a way in started or stopped working.</summary>
    public event Action? StateChanged;

    /// <summary>The window, while there is one (null while it is being reopened).</summary>
    public IJobWindow? Window => _window;

    /// <summary>Starts the app's automation with its saved settings. Call on the window's thread.</summary>
    public static AutomationHost Start(AutomationSettings settings, bool startHidden)
    {
        Current = new AutomationHost(settings, startHidden);
        Current.Apply(settings);
        return Current;
    }

    /// <summary>
    /// Puts new settings in force: starts or stops the watched folder and the web address, shows or hides the
    /// icon beside the clock, and adds or removes the start at sign-in. Call on the window's thread.
    /// </summary>
    public void Apply(AutomationSettings settings)
    {
        // The start at sign-in is the user's Windows, not the app's settings: changed only when they turn it on
        // or off (and set again when on, for where the app is now), never removed by a run that has it off.
        if (settings.StartWithWindows || (_applied && Settings.StartWithWindows)) StartWithWindows.Set(settings.StartWithWindows);
        _applied = true;
        Settings = settings;
        var problems = new List<string>();
        // Started again on every change: a new folder, or new templates to make folders for.
        _inbox?.Dispose();
        _inbox = null;
        if (settings.InboxEnabled)
        {
            try { _inbox = new InboxWatcher(settings.InboxFolder, Queue); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                problems.Add(string.Format(Strings.AutoInboxProblem, ex.Message));
            }
        }
        _http?.Dispose();
        _http = null;
        if (settings.HttpEnabled && settings.HttpKey.Length < HttpApi.MinKeyLength)
            problems.Add(Strings.AutoHttpNoKey); // on, but no one could get in: said rather than silently refused
        else if (settings.HttpEnabled)
        {
            try { _http = new HttpApi(settings.HttpPort, settings.HttpKey, Queue, new TemplateLibrary()); }
            catch (System.Net.HttpListenerException ex)
            {
                problems.Add(string.Format(Strings.AutoHttpProblem, settings.HttpPort, ex.Message));
            }
        }
        Problem = problems.Count > 0 ? string.Join("\n", problems) : null;
        _tray.Update();
        StateChanged?.Invoke();
    }

    /// <summary>
    /// A host for a picture of the job list (debug snapshots): not the app's, nothing started, no icon shown,
    /// Windows left alone; its jobs wait, as it has no printer.
    /// </summary>
    internal static AutomationHost Detached(AutomationSettings settings) => new(settings, startHidden: false);

    /// <summary>Says, once a run, that the window was closed but the app runs on beside the clock.</summary>
    public void TellStillRunning() => _tray.TellStillRunning();

    /// <summary>The window to print through and show, or null while there is none (jobs then wait).</summary>
    public void SetWindow(IJobWindow? window, Func<PrintRun, Task<string?>>? printer)
    {
        _window = window;
        Queue.SetPrinter(printer);
        _tray.Update();
    }

    public void Dispose()
    {
        _inbox?.Dispose();
        _http?.Dispose();
        _tray.Dispose();
        Queue.Dispose();
        if (Current == this) Current = null;
    }
}
