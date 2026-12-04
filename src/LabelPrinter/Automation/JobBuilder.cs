namespace LabelPrinter;

/// <summary>
/// Turns a <see cref="JobRequest"/> into the labels to print: finds the template, fills it with the request's
/// rows (or its own list), and checks that every field the label uses has a value, so a job never prints
/// labels with "{Price}" on them. No window and no printer: tested on its own.
/// </summary>
public static class JobBuilder
{
    /// <summary>The checked labels to print, and the template's file; or why the job cannot print.</summary>
    public sealed record Result(PrintRun? Run, string? TemplateFile, string? Problem);

    /// <summary>Finds a template by name among the user's templates, or as a path to a .label file.</summary>
    public static string? FindTemplate(string name, TemplateLibrary library)
    {
        if (name.EndsWith(LabelDocument.FileExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(name))
            return Path.GetFullPath(name);
        return library.UserTemplates()
            .FirstOrDefault(t => string.Equals(t.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.FilePath;
    }

    /// <summary>The names of the user's templates and the list columns each one uses.</summary>
    public static IEnumerable<(string Name, IReadOnlyList<string> Fields)> Templates(TemplateLibrary library) =>
        library.UserTemplates().Where(t => t.Document is not null).Select(t => (t.Name, t.Document!.MissingFields([])));

    /// <summary>Builds the job's labels from its template, checking it can print them.</summary>
    public static Result Build(JobRequest request, TemplateLibrary library, DateTime now)
    {
        if (FindTemplate(request.Template, library) is not string file)
            return new(null, null, string.Format(Strings.JobNoTemplate, request.Template));
        LabelDocument document;
        try { document = LabelDocument.Load(file); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return new(null, file, ex.Message);
        }
        if (request.Copies < 1) return new(null, file, Strings.JobNoCopies);

        // The rows: the request's own, or the template's list, or none (the template as it is).
        LabelData? list;
        IReadOnlyList<int>? rows = null;
        string? copiesColumn = null;
        int copies = request.Copies;
        if (request.Rows is { Count: 0 }) return new(null, file, Strings.JobNoRows);
        if (request.Rows is { } blank && blank.All(r => r.Count == 0))
        {
            // Rows with no values (a label without fields): the label as it is, once per row.
            list = null;
            copies *= blank.Count;
        }
        else if (request.Rows is { } given)
        {
            var columns = given.SelectMany(r => r.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            // Each row's names matched without regard to case, as the label's fields are.
            var cased = given.Select(r => new Dictionary<string, string>(r, StringComparer.OrdinalIgnoreCase)).ToList();
            list = LabelData.FromRecords([columns, .. cased.Select(r => columns.Select(c => r.TryGetValue(c, out var v) ? v : "").ToList())]);
        }
        else if (document.DataFile is { } dataFile)
        {
            try { list = LabelData.Load(LabelDocument.ResolveDataFile(dataFile, file)!).WithEdits(document.DataEdits); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return new(null, file, ex.Message);
            }
            rows = ListPicks.ParseRows(document.DataRows, list.Rows.Count);
            if (rows is null) return new(null, file, Strings.JobNoRows);
            copiesColumn = list.Columns.FirstOrDefault(c => c.Equals(document.CopiesColumn, StringComparison.OrdinalIgnoreCase));
        }
        else list = null;

        if (document.MissingFields(list?.Columns ?? []) is { Count: > 0 } missing)
            return new(null, file, string.Format(Strings.JobMissingFields, string.Join(", ", missing)));

        int first = document.CounterNext;
        bool counter = document.UsesCounter;
        if (list is null)
        {
            IReadOnlyList<LabelScene> same = counter
                ? [.. Enumerable.Range(0, copies).Select(i => document.ToScene(now, first + i, null, out _))]
                : [document.ToScene(now, first, null, out _)];
            return new(new PrintRun((float)document.WidthMm, (float)document.HeightMm, same, copies, null, first, counter), file, null);
        }
        var plan = ListPicks.Plan(list.Rows, rows ?? [.. Enumerable.Range(0, list.Rows.Count)], copiesColumn, request.Copies);
        if (plan.Count == 0) return new(null, file, Strings.JobNoRows);
        var scenes = plan.Select((row, i) => document.ToScene(now, first + i, list.Rows[row], out _)).ToList();
        return new(new PrintRun((float)document.WidthMm, (float)document.HeightMm, scenes, plan.Count, plan, first, counter), file, null);
    }

    /// <summary>
    /// After printing: moves the template's counter on by the labels printed, so the next job carries on from
    /// there (as the main window does). Left alone if the file cannot be written.
    /// </summary>
    public static void MoveCounterOn(string templateFile, int printed)
    {
        try
        {
            var document = LabelDocument.Load(templateFile);
            if (document.UsesCounter) (document with { CounterNext = document.CounterNext + printed }).Save(templateFile);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
    }
}
