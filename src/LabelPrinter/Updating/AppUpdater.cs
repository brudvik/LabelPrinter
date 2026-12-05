using Velopack;
using Velopack.Sources;

namespace LabelPrinter;

/// <summary>
/// Installing and updating the app with Velopack. Releases on GitHub carry the setup program and the update
/// packages; an installed app looks there for a newer version, downloads it in the background and has it put
/// in place when the app closes (or at once, when the user asks to restart). A copy that is not installed
/// (a debug build, the tests) never looks: <see cref="IsInstalled"/> is false there.
/// </summary>
internal static class AppUpdater
{
    /// <summary>Where the releases are: the GitHub repository whose releases carry the update packages.</summary>
    public const string RepositoryUrl = "https://github.com/brudvik/LabelPrinter";

    private static UpdateManager? _manager;

    // Made when first needed: in a copy that is not installed it only answers "not installed".
    private static UpdateManager Manager => _manager ??= new UpdateManager(new GithubSource(RepositoryUrl, null, false));

    /// <summary>
    /// Runs Velopack's part of the start, first thing in <c>Main</c>: when the setup program, an update or
    /// the uninstaller starts the app to tell it something, the app does its part here and ends without
    /// opening a window. Must come before the one-app-at-a-time check, which would otherwise hand these starts
    /// to the app already open.
    /// </summary>
    public static void RunInstallEvents()
    {
        VelopackApp.Build()
            .OnAfterInstallFastCallback(_ => FileAssociation.Register())
            // The app's folder stays the same after an update, but registering again repairs what is missing.
            .OnAfterUpdateFastCallback(_ => FileAssociation.Register())
            .OnBeforeUninstallFastCallback(_ =>
            {
                FileAssociation.Remove();
                StartWithWindows.Set(false); // would start a program that is gone
            })
            .Run();
    }

    /// <summary>True when this copy was installed with the setup program, so it can update itself.</summary>
    public static bool IsInstalled
    {
        get
        {
            try { return Manager.IsInstalled; }
            catch (Exception) { return false; } // no Velopack files beside the app: not installed
        }
    }

    /// <summary>The version downloaded and waiting to be put in place, or null.</summary>
    public static string? ReadyVersion => IsInstalled ? Manager.UpdatePendingRestart?.Version.ToString() : null;

    /// <summary>
    /// Looks on GitHub for a newer version and downloads it. Never throws: a failure (no network, GitHub
    /// unreachable) comes back as <see cref="UpdateState.Failed"/> with the reason.
    /// </summary>
    public static async Task<UpdateCheck> CheckAndDownloadAsync()
    {
        if (!IsInstalled) return new UpdateCheck(UpdateState.NotInstalled);
        try
        {
            if (ReadyVersion is string ready) return new UpdateCheck(UpdateState.Ready, ready); // from earlier
            var update = await Manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update is null) return new UpdateCheck(UpdateState.UpToDate, Manager.CurrentVersion?.ToString());
            await Manager.DownloadUpdatesAsync(update).ConfigureAwait(false);
            return new UpdateCheck(UpdateState.Ready, update.TargetFullRelease.Version.ToString());
        }
        catch (Exception ex)
        {
            return new UpdateCheck(UpdateState.Failed, Error: ex.Message);
        }
    }

    /// <summary>
    /// Called as the app ends: with a version downloaded, Velopack's updater waits for the app to be gone,
    /// puts the new version in place without showing anything, and starts it again if <paramref name="restart"/>.
    /// Nothing happens without a downloaded version.
    /// </summary>
    public static void ApplyOnExit(bool restart)
    {
        try
        {
            if (!IsInstalled || Manager.UpdatePendingRestart is not { } ready) return;
            Manager.WaitExitThenApplyUpdates(ready, silent: true, restart: restart, restartArgs: []);
        }
        catch (Exception) { } // the update waits; Velopack puts it in place at the next start instead
    }
}

/// <summary>What looking for an update came to.</summary>
internal enum UpdateState
{
    /// <summary>This copy was not installed with the setup program, so it cannot update itself.</summary>
    NotInstalled,
    /// <summary>This is the newest version.</summary>
    UpToDate,
    /// <summary>A newer version is downloaded and is put in place when the app closes.</summary>
    Ready,
    /// <summary>Looking or downloading failed; <see cref="UpdateCheck.Error"/> says why.</summary>
    Failed,
}

/// <summary>The answer from <see cref="AppUpdater.CheckAndDownloadAsync"/>: what happened, the version it is about, and any error.</summary>
internal sealed record UpdateCheck(UpdateState State, string? Version = null, string? Error = null);
