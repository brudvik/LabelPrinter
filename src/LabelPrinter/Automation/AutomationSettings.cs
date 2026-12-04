using System.Security.Cryptography;

namespace LabelPrinter;

/// <summary>
/// How other programs may have labels printed (kept in the app's settings): a watched folder, a local web
/// address (HTTP), whether each job waits for a click, a ceiling on labels per job, and keeping the app
/// running beside the clock. Off until the user turns them on, so a fresh install never prints by itself.
/// </summary>
public sealed class AutomationSettings
{
    /// <summary>Whether CSV and Excel files put in <see cref="InboxFolder"/> are printed.</summary>
    public bool InboxEnabled { get; set; }

    /// <summary>The watched folder: one folder in it per template, named as the template.</summary>
    public string InboxFolder { get; set; } = DefaultInboxFolder;

    /// <summary>Whether the app answers print requests at http://localhost:<see cref="HttpPort"/>/.</summary>
    public bool HttpEnabled { get; set; }

    /// <summary>The port the web address listens on.</summary>
    public int HttpPort { get; set; } = 5310;

    /// <summary>The key every request must carry (X-Api-Key header or ?key=), so other users' programs cannot print.</summary>
    public string HttpKey { get; set; } = NewKey();

    /// <summary>Whether each job waits in the job list until the user lets it print.</summary>
    public bool ConfirmEachJob { get; set; }

    /// <summary>A job of more labels than this is turned away (a mistake in another program could empty a roll).</summary>
    public int MaxLabelsPerJob { get; set; } = 200;

    /// <summary>
    /// Whether closing the window keeps the app running beside the clock while it takes jobs. Does nothing
    /// while no way in is on (the settings grey it then): with nothing to take, closing ends the app.
    /// </summary>
    public bool KeepRunningInTray { get; set; } = true;

    /// <summary>Whether the app starts (beside the clock) when the user signs in to Windows.</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>Whether any way in is on, so the app should keep running to take jobs.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool TakesJobs => InboxEnabled || HttpEnabled;


    /// <summary>Documents\Etikettskriver\Innboks (in the user's language).</summary>
    public static string DefaultInboxFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Strings.AppTitle, Strings.AutoInboxName);

    /// <summary>A new random key: 24 letters and digits, easy to copy.</summary>
    public static string NewKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
}
