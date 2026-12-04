namespace LabelPrinter;

/// <summary>
/// All the templates the picker offers: the built-in ones (see <c>TemplateLibrary.BuiltIn.cs</c>), then the
/// user's own, which are .label files in a folder of their own (by default <c>%APPDATA%\LabelPrinter\Templates</c>).
/// Saving, deleting and searching templates also goes through here, so the picker holds no file logic and
/// all of it can be tested without a window.
/// </summary>
public sealed partial class TemplateLibrary
{
    /// <summary>Where the user's templates are kept, unless another folder is given.</summary>
    public static string DefaultFolder => Path.Combine(AppSettings.Folder, "Templates");

    /// <summary>Characters Windows does not allow in a file name, which a template's name cannot have either.</summary>
    private static readonly char[] Invalid = Path.GetInvalidFileNameChars();

    /// <summary>The folder holding the user's templates (it need not exist until one is saved).</summary>
    public string Folder { get; }

    public TemplateLibrary(string? folder = null) => Folder = folder ?? DefaultFolder;

    /// <summary>
    /// Every template: the blank label first, then the built-in ones by group, then the user's by name.
    /// A user's file that cannot be read is left out rather than stopping the picker from opening.
    /// </summary>
    public IReadOnlyList<LabelTemplate> All() => [.. BuiltIn(), .. UserTemplates()];

    /// <summary>The user's templates, sorted by name.</summary>
    public IReadOnlyList<LabelTemplate> UserTemplates()
    {
        if (!Directory.Exists(Folder)) return [];
        var list = new List<LabelTemplate>();
        foreach (var file in Directory.EnumerateFiles(Folder, "*" + LabelDocument.FileExtension))
        {
            try
            {
                var doc = LabelDocument.Load(file);
                string name = Path.GetFileNameWithoutExtension(file);
                list.Add(new LabelTemplate("user:" + name, name, TemplateCategory.Mine,
                    $"{doc.WidthMm:0.#} × {doc.HeightMm:0.#} mm", doc, file));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        }
        return [.. list.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>The templates in a group (null: all of them) whose name or description has the search words.</summary>
    public static IReadOnlyList<LabelTemplate> Filter(IEnumerable<LabelTemplate> templates, TemplateCategory? category, string? search)
    {
        var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. templates.Where(t =>
            (category is null || t.Category == category || (t.IsBlank && words.Length == 0 && category != TemplateCategory.Mine))
            && words.All(w => t.Name.Contains(w, StringComparison.CurrentCultureIgnoreCase)
                || t.Description.Contains(w, StringComparison.CurrentCultureIgnoreCase)
                || LabelTemplate.CategoryName(t.Category).Contains(w, StringComparison.CurrentCultureIgnoreCase)))];
    }

    /// <summary>Why a name cannot be used for a template, or null if it can.</summary>
    public static string? ProblemWithName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Strings.TplNameEmpty;
        if (name.IndexOfAny(Invalid) >= 0) return string.Format(Strings.TplNameInvalid, string.Join(" ", Invalid.Where(c => c > ' ')));
        return null;
    }

    /// <summary>True if the user already has a template with this name (saving would replace it).</summary>
    public bool Exists(string name) => File.Exists(PathFor(name));

    /// <summary>
    /// Saves a label as a template under <paramref name="name"/>, replacing one of the same name. The counter
    /// starts over at 1 and the list file is left out: a template is a starting point, not a running job.
    /// </summary>
    /// <returns>The template as the picker will show it.</returns>
    public LabelTemplate Save(string name, LabelDocument document)
    {
        if (ProblemWithName(name) is string problem) throw new ArgumentException(problem, nameof(name));
        name = name.Trim();
        Directory.CreateDirectory(Folder);
        var doc = document with { CounterNext = 1, DataFile = null };
        doc.Save(PathFor(name));
        return new LabelTemplate("user:" + name, name, TemplateCategory.Mine,
            $"{doc.WidthMm:0.#} × {doc.HeightMm:0.#} mm", doc, PathFor(name));
    }

    /// <summary>Deletes a user's template. Built-in templates cannot be deleted.</summary>
    public static void Delete(LabelTemplate template)
    {
        if (template.FilePath is null) throw new InvalidOperationException("A built-in template cannot be deleted.");
        File.Delete(template.FilePath);
    }

    private string PathFor(string name) => Path.Combine(Folder, name.Trim() + LabelDocument.FileExtension);
}
