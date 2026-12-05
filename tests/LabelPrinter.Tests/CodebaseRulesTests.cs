namespace LabelPrinter.Tests;

/// <summary>
/// The house rules for the code itself, checked on every test run so they hold as the app grows
/// (see CLAUDE.md and README, "Code layout"):
/// <list type="bullet">
/// <item>No source file over <see cref="MaxLines"/> lines. A file that grows past it is split by area
/// (a partial class over several files, or a class of its own), not given an exception.</item>
/// <item>Every C# file says what it is for: an XML <c>&lt;summary&gt;</c> on its type.</item>
/// <item>The app's code lives in area folders; only the start-up code stays at the top of the project.</item>
/// </list>
/// </summary>
public class CodebaseRulesTests
{
    /// <summary>The most lines a source file may have.</summary>
    public const int MaxLines = 300;

    /// <summary>The only files allowed at the top of src/LabelPrinter: start-up, settings and language.</summary>
    private static readonly string[] TopLevelFiles = ["Program.cs", "AppSettings.cs", "Localization.cs"];

    /// <summary>The repository's folder: the one holding LabelPrinter.slnx, above the test's output folder.</summary>
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LabelPrinter.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir.FullName;
    }

    /// <summary>The hand-written source files (C# and Python) in src, tests and tools; build output skipped.</summary>
    private static IEnumerable<string> SourceFiles(params string[] patterns)
    {
        string root = RepoRoot();
        foreach (var folder in new[] { "src", "tests", "tools" })
        {
            string path = Path.Combine(root, folder);
            if (!Directory.Exists(path)) continue;
            foreach (var pattern in patterns)
            foreach (var file in Directory.EnumerateFiles(path, pattern, SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(root, file);
                var parts = relative.Split(Path.DirectorySeparatorChar);
                if (parts.Contains("bin") || parts.Contains("obj")) continue;
                yield return relative;
            }
        }
    }

    [Fact]
    public void No_source_file_is_over_the_line_limit()
    {
        string root = RepoRoot();
        var tooLong = SourceFiles("*.cs", "*.py")
            .Select(f => (File: f, Lines: File.ReadLines(Path.Combine(root, f)).Count()))
            .Where(f => f.Lines > MaxLines)
            .Select(f => $"{f.File}: {f.Lines} lines")
            .ToList();
        Assert.True(tooLong.Count == 0,
            $"Split these by area (at most {MaxLines} lines a file):\n" + string.Join("\n", tooLong));
    }

    [Fact]
    public void Every_csharp_file_documents_what_it_is_for()
    {
        string root = RepoRoot();
        var undocumented = SourceFiles("*.cs")
            .Where(f => !File.ReadAllText(Path.Combine(root, f)).Contains("/// <summary>"))
            .ToList();
        Assert.True(undocumented.Count == 0,
            "Give these an XML <summary> saying what they are for:\n" + string.Join("\n", undocumented));
    }

    [Fact]
    public void App_code_lives_in_area_folders()
    {
        string project = Path.Combine(RepoRoot(), "src", "LabelPrinter");
        var stray = Directory.EnumerateFiles(project, "*.cs")
            .Select(Path.GetFileName)
            .Where(f => !TopLevelFiles.Contains(f))
            .ToList();
        Assert.True(stray.Count == 0,
            "Move these into a folder by area (Automation, Canvas, Controls, Dialogs, Labels, MainWindow, Printing, Theming, Updating):\n"
            + string.Join("\n", stray));
    }
}
