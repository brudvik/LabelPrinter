using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace LabelPrinter;

/// <summary>
/// One app at a time. A second start (a .label file double-clicked in Explorer while the app is open) hands
/// its file to the window already open, where it opens in a tab, and ends; without a file it just brings
/// that window forward. Two windows would share the settings file and overwrite each other's open tabs and
/// autosaved work.
/// <para>
/// "One" is per user and settings folder: a test run with its own LABELPRINTER_SETTINGS_DIR is an app of its
/// own, and debug snapshot runs (which never touch the user's settings) are left out altogether. The first
/// app holds a named mutex and listens on a named pipe; a later start finds the mutex taken and sends the
/// file's path down the pipe.
/// </para>
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly string _pipe;
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _lock = new();
    private readonly Queue<string?> _waiting = []; // arrived while no window listened (it was being reopened)
    private Action<string?>? _receiver;

    private SingleInstance(Mutex mutex, string pipe)
    {
        _mutex = mutex;
        _pipe = pipe;
        _ = Task.Run(Listen);
    }

    /// <summary>The running app's own instance, while it is the one; null in a snapshot run or a second start.</summary>
    public static SingleInstance? Current { get; private set; }

    /// <summary>The name both the mutex and the pipe are known by: the user and the settings folder, hashed.</summary>
    private static string Key()
    {
        string who = $"{Environment.UserDomainName}\\{Environment.UserName}|{Path.GetFullPath(AppSettings.Folder).ToLowerInvariant()}";
        return "LabelPrinter." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(who)))[..24];
    }

    /// <summary>
    /// Becomes the one app, or, if another is already running, hands it <paramref name="file"/> and returns
    /// false (this start should end). True also when there is no one to hand it to after all.
    /// </summary>
    public static bool Claim(string? file)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LABELPRINTER_SNAPSHOT_DIR"))) return true;
        string key = Key();
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + key, out bool first);
        if (!first)
        {
            // Taken over from an app that ended without letting go (a crash): ours now.
            try { first = mutex.WaitOne(0); }
            catch (AbandonedMutexException) { first = true; }
        }
        if (first)
        {
            Current = new SingleInstance(mutex, key);
            return true;
        }
        mutex.Dispose();
        return !Send(key, file);
    }

    /// <summary>Sends a path (or an empty line: just come forward) to the running app; false if it did not answer.</summary>
    private static bool Send(string pipe, string? file)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            using var writer = new StreamWriter(client, Encoding.UTF8);
            writer.WriteLine(file is null ? "" : Path.GetFullPath(file));
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false; // the other app is closing or hung: this one runs after all
        }
    }

    /// <summary>
    /// Who gets what later starts send: the window, on its own thread (it is called from the pipe's thread,
    /// so it must hand over itself). Null while the window is being reopened; what comes meanwhile waits.
    /// </summary>
    public void SetReceiver(Action<string?>? receiver)
    {
        List<string?> waiting;
        lock (_lock)
        {
            _receiver = receiver;
            if (receiver is null || _waiting.Count == 0) return;
            waiting = [.. _waiting];
            _waiting.Clear();
        }
        foreach (var file in waiting) receiver(file);
    }

    private async Task Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(_pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(_stop.Token);
                using var reader = new StreamReader(server, Encoding.UTF8);
                string? line = await reader.ReadLineAsync(_stop.Token);
                string? file = string.IsNullOrWhiteSpace(line) ? null : line;
                Action<string?>? receiver;
                lock (_lock)
                {
                    receiver = _receiver;
                    if (receiver is null) _waiting.Enqueue(file);
                }
                receiver?.Invoke(file);
            }
            catch (OperationCanceledException) { return; }
            catch (IOException) { } // a start that gave up half way: wait for the next
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _mutex.ReleaseMutex(); } catch (ApplicationException) { } // not held by this thread: let it go with the handle
        _mutex.Dispose();
        Current = null;
    }
}
