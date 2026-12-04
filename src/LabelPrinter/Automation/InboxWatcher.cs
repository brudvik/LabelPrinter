namespace LabelPrinter;

/// <summary>
/// The watched folder: a CSV or Excel file put in Inbox\&lt;template&gt;\ becomes a job for that template, one
/// label per row. The file stays where it is until its job is done, then moves to the template folder's
/// Done folder, or, if it failed or was cancelled, to Failed with a note beside it saying why. Files left
/// there while the app was not running are taken when it starts. Each of the user's templates gets its
/// folder, so it is plain where to put a file.
/// </summary>
public sealed class InboxWatcher : IDisposable
{
    private static readonly string[] Extensions = [".csv", ".txt", ".xlsx", ".xlsm"];
    private readonly string _folder;
    private readonly JobQueue _queue;
    private readonly FileSystemWatcher _watcher;
    private readonly Lock _lock = new();
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);   // files being read or printed
    private readonly Dictionary<int, string> _jobs = [];                                // job → its file
    private bool _disposed;

    /// <param name="folder">The inbox (made if it is not there).</param>
    /// <param name="queue">Where the files' jobs go.</param>
    /// <param name="templates">The templates to make a folder for, by name; null for the user's.</param>
    public InboxWatcher(string folder, JobQueue queue, IEnumerable<string>? templates = null)
    {
        _folder = Path.GetFullPath(folder);
        _queue = queue;
        Directory.CreateDirectory(_folder);
        foreach (string name in templates ?? new TemplateLibrary().UserTemplates().Select(t => t.Name))
            Directory.CreateDirectory(Path.Combine(_folder, name));
        _queue.Changed += JobsChanged;
        _watcher = new FileSystemWatcher(_folder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
        };
        _watcher.Created += (_, e) => Take(e.FullPath);
        _watcher.Renamed += (_, e) => Take(e.FullPath);   // saved under a temporary name, then renamed (Excel does)
        _watcher.Changed += (_, e) => Take(e.FullPath);
        _watcher.EnableRaisingEvents = true;
        // What came while the app was not running.
        foreach (string file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)) Take(file);
    }

    /// <summary>The name of the folder printed files move to (inside the template's folder).</summary>
    public static string DoneFolder => Strings.AutoDoneFolder;

    /// <summary>The name of the folder failed files move to (inside the template's folder).</summary>
    public static string FailedFolder => Strings.AutoFailedFolder;

    /// <summary>A file that may be a job: in a template's folder (not in its Done or Failed), of a list's kind.</summary>
    private void Take(string path)
    {
        if (!Extensions.Contains(Path.GetExtension(path).ToLowerInvariant())) return;
        string relative = Path.GetRelativePath(_folder, path);
        string[] parts = relative.Split(Path.DirectorySeparatorChar);
        if (parts.Length > 2 || Path.GetFileName(path).StartsWith('~')) return; // in Done/Failed, or Office's lock file
        // The inbox's own Done/Failed (for files put straight in the inbox) are not templates.
        if (parts.Length == 2 && (parts[0].Equals(DoneFolder, StringComparison.OrdinalIgnoreCase)
            || parts[0].Equals(FailedFolder, StringComparison.OrdinalIgnoreCase))) return;
        lock (_lock) { if (_disposed || !_taken.Add(path)) return; }
        _ = Task.Run(() => Read(path, parts.Length == 2 ? parts[0] : null));
    }

    /// <summary>Waits for the file to be written, reads it and puts its job in line (or files it as failed).</summary>
    private async Task Read(string path, string? template)
    {
        if (template is null)
        {
            Finish(path, Strings.AutoInboxNoTemplate);
            return;
        }
        LabelData? data = null;
        string? problem = null;
        // The program putting it there may still be writing: wait until it can be read on its own, up to 30 s.
        for (int tries = 0; tries < 60; tries++)
        {
            await Task.Delay(tries == 0 ? 300 : 500);
            if (!File.Exists(path)) { Forget(path); return; }
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
                data = LabelData.Load(path);
                break;
            }
            catch (IOException ex) { problem = ex.Message; }                   // still being written
            catch (InvalidDataException ex) { problem = ex.Message; break; }  // written, but not a list
            catch (UnauthorizedAccessException ex) { problem = ex.Message; break; }
        }
        if (data is null)
        {
            Finish(path, problem ?? Strings.JobNoRows);
            return;
        }
        var job = _queue.Submit(new JobRequest(template, data.Rows, 1, JobSource.Folder, Path.GetFileName(path)));
        lock (_lock) _jobs[job.Id] = path;
        JobsChanged();
    }

    /// <summary>Files the files of jobs that are done (Done) or failed or were cancelled (Failed).</summary>
    private void JobsChanged()
    {
        List<(PrintJob Job, string Path)> finished;
        lock (_lock)
        {
            finished = [.. _jobs.Select(j => (Job: _queue.Find(j.Key), Path: j.Value))
                .Where(j => j.Job is { Open: false }).Select(j => (j.Job!, j.Path))];
            foreach (var (job, _) in finished) _jobs.Remove(job.Id);
        }
        foreach (var (job, path) in finished)
            Finish(path, job.Status == JobStatus.Done ? null : job.Message ?? Strings.JobStatusCancelled);
    }

    /// <summary>Moves a file to Done (no <paramref name="problem"/>) or Failed with a note, beside where it was.</summary>
    private void Finish(string path, string? problem)
    {
        try
        {
            string folder = Path.Combine(Path.GetDirectoryName(path)!, problem is null ? DoneFolder : FailedFolder);
            Directory.CreateDirectory(folder);
            // The time first: a file of the same name comes every day, and they sort in order.
            string target = Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd HHmmss} {Path.GetFileName(path)}");
            File.Move(path, target, overwrite: true);
            if (problem is not null) File.WriteAllText(target + ".txt", problem + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // left where it is: taken again next start
        Forget(path);
    }

    private void Forget(string path)
    {
        lock (_lock) _taken.Remove(path);
    }

    public void Dispose()
    {
        lock (_lock) _disposed = true;
        _queue.Changed -= JobsChanged;
        _watcher.Dispose();
    }
}
