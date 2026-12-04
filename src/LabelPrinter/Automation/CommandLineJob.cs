using System.Runtime.InteropServices;
using System.Text.Json;

namespace LabelPrinter;

/// <summary>
/// Printing from the command line: <c>LabelPrinter.exe print --template Jam --data today.csv --copies 2</c>
/// (or in Norwegian, <c>skriv-ut --mal … --antall …</c>), with <c>--field Name=Value</c> for a single label's
/// values. The list is read here, in the start that was given it, so a wrong file is said at once; the job
/// then goes to the running app as one line down its pipe (see <see cref="SingleInstance"/>), or into this
/// app's own job list if it is the first. Exit code 0: taken; 2: the command was wrong (said on the console).
/// </summary>
public static class CommandLineJob
{
    /// <summary>What a job line down the pipe starts with (a file's path never does: it starts with a drive).</summary>
    public const string LinePrefix = "job:";

    /// <summary>Whether the app was started to print (the first word is print or skriv-ut).</summary>
    public static bool IsPrintCommand(string[] args) =>
        args.Length > 0 && (args[0].Equals("print", StringComparison.OrdinalIgnoreCase) || args[0].Equals("skriv-ut", StringComparison.OrdinalIgnoreCase));

    /// <summary>The job the command asks for, or null with <paramref name="problem"/> saying what is wrong.</summary>
    public static JobRequest? Parse(string[] args, out string? problem)
    {
        string? template = null, data = null;
        int copies = 1;
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < args.Length; i++)
        {
            string name = args[i].ToLowerInvariant();
            if (i + 1 >= args.Length) return Fail(string.Format(Strings.CmdNoValue, args[i]), out problem);
            string value = args[++i];
            switch (name)
            {
                case "--template" or "--mal": template = value; break;
                case "--data" or "--liste": data = value; break;
                case "--copies" or "--antall":
                    if (!int.TryParse(value, out copies) || copies < 1) return Fail(string.Format(Strings.CmdBadCopies, value), out problem);
                    break;
                case "--field" or "--felt":
                    int eq = value.IndexOf('=');
                    if (eq < 1) return Fail(string.Format(Strings.CmdBadField, value), out problem);
                    fields[value[..eq].Trim()] = value[(eq + 1)..];
                    break;
                default: return Fail(string.Format(Strings.CmdUnknown, args[i - 1]), out problem);
            }
        }
        if (string.IsNullOrWhiteSpace(template)) return Fail(Strings.CmdNoTemplate, out problem);

        List<IReadOnlyDictionary<string, string>>? rows = null;
        if (data is not null)
        {
            try { rows = [.. LabelData.Load(data).Rows]; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                return Fail(ex.Message, out problem);
            }
        }
        if (fields.Count > 0)
        {
            // Fields alone: one label with them. With a list: the same values on every row.
            rows = rows is null ? [fields] : [.. rows.Select(r =>
            {
                var row = new Dictionary<string, string>(r, StringComparer.OrdinalIgnoreCase);
                foreach (var (key, value) in fields) row[key] = value;
                return (IReadOnlyDictionary<string, string>)row;
            })];
        }
        // A template given as a path to a .label file is found from where the command was given.
        if (template.EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(template))
            template = Path.GetFullPath(template);
        problem = null;
        return new JobRequest(template, rows, copies, JobSource.CommandLine, data is null ? "print" : Path.GetFileName(data));
    }

    private static JobRequest? Fail(string message, out string? problem)
    {
        problem = message;
        return null;
    }

    private sealed record Line(string Template, List<Dictionary<string, string>>? Rows, int Copies, string From);

    /// <summary>The job as one line for the pipe.</summary>
    public static string ToLine(JobRequest request) => LinePrefix + JsonSerializer.Serialize(new Line(request.Template,
        request.Rows?.Select(r => new Dictionary<string, string>(r)).ToList(), request.Copies, request.From));

    /// <summary>The job a line from the pipe carries, or null if it is not one.</summary>
    public static JobRequest? FromLine(string line)
    {
        if (!line.StartsWith(LinePrefix, StringComparison.Ordinal)) return null;
        try
        {
            var l = JsonSerializer.Deserialize<Line>(line[LinePrefix.Length..]);
            if (l is null) return null;
            return new JobRequest(l.Template, l.Rows?.Select(r => (IReadOnlyDictionary<string, string>)r).ToList(),
                l.Copies, JobSource.CommandLine, l.From);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Says <paramref name="text"/> on the console the command was given in (the app has none of its own).</summary>
    public static void Tell(string text)
    {
        if (AttachConsole(-1)) // the parent's console, when started from one
        {
            using var error = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            error.WriteLine();
            error.WriteLine(text);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
