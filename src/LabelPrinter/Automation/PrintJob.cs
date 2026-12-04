namespace LabelPrinter;

/// <summary>Where a job came from: the watched folder, the command line, or the web address.</summary>
public enum JobSource { Folder, CommandLine, Http }

/// <summary>
/// Where a job is: checked and in line, waiting for the user's click, being printed, printed, turned away or
/// failed, or cancelled by the user.
/// </summary>
public enum JobStatus { Queued, NeedsApproval, Printing, Done, Failed, Cancelled }

/// <summary>
/// What another program asks to print: a template (by name, or a .label file's path), the rows to fill it
/// with (column → value), and how many of each. Without rows, the template prints as it is, or from its own
/// list if it has one.
/// </summary>
/// <param name="Template">A template's name (as in the template picker's "Mine"), or the path of a .label file.</param>
/// <param name="Rows">The labels' values, one row per label; null to use the template as it is.</param>
/// <param name="Copies">How many of each label (each row).</param>
/// <param name="Source">Where it came from.</param>
/// <param name="From">What it came from, shown in the job list: a file's name, a caller's address.</param>
public sealed record JobRequest(string Template, IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows, int Copies,
    JobSource Source, string From);

/// <summary>
/// One job in the job list: the request, when it came, how many labels it makes, and where it is. Changed
/// only by <see cref="JobQueue"/>, which tells when (from any thread).
/// </summary>
public sealed class PrintJob
{
    private static int _lastId;

    internal PrintJob(JobRequest request, DateTime received)
    {
        Id = Interlocked.Increment(ref _lastId);
        Request = request;
        Received = received;
    }

    /// <summary>The job's number, from 1, for this run of the app.</summary>
    public int Id { get; }

    public JobRequest Request { get; }

    public DateTime Received { get; }

    public JobStatus Status { get; internal set; }

    /// <summary>How many labels it prints (0 until it is checked, or when it was turned away).</summary>
    public int Labels { get; internal set; }

    /// <summary>Why it failed or was turned away, or what happened; null when there is nothing to say.</summary>
    public string? Message { get; internal set; }

    /// <summary>The template's file, to move its counter on after printing (null for none).</summary>
    internal string? TemplateFile { get; set; }

    /// <summary>Whether it is still to do (in line, waiting, or printing).</summary>
    public bool Open => Status is JobStatus.Queued or JobStatus.NeedsApproval or JobStatus.Printing;
}
