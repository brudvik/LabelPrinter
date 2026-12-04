namespace LabelPrinter.Tests;

/// <summary>
/// A job's labels from a template: filled with the request's rows, its own list or as it is; turned away
/// with a reason when the template is missing or a field the label uses has no value; the counter moves on.
/// </summary>
public sealed class JobBuilderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("jobs").FullName;
    private readonly TemplateLibrary _library;

    public JobBuilderTests() => _library = new TemplateLibrary(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// A template file as a label saved there would be (Save as template would start its counter at 1 and leave
    /// its list out; a label file named as a template can still have them).
    /// </summary>
    private void Template(string name, string text, int counter = 1, string? dataFile = null) =>
        (new LabelDocument { CounterNext = counter, DataFile = dataFile }.WithMain(new TextElement { Text = text }, null, null))
            .Save(Path.Combine(_folder, name + LabelDocument.FileExtension));

    private static IReadOnlyDictionary<string, string> Row(params (string Key, string Value)[] cells) =>
        cells.ToDictionary(c => c.Key, c => c.Value);

    private static string Text(PrintRun run, int i) => run.SceneAt(i).Items.OfType<SceneText>().Single().Text;

    [Fact]
    public void Rows_fill_the_template_each_as_many_times_as_asked()
    {
        Template("Syltetøy", "{Produkt} {Pris}");
        var result = JobBuilder.Build(new JobRequest("syltetøy", [Row(("Produkt", "Blåbær"), ("Pris", "59,90")), Row(("produkt", "Multe"), ("Pris", "89"))],
            2, JobSource.Http, "test"), _library, DateTime.Now);
        Assert.Null(result.Problem);
        Assert.Equal(4, result.Run!.Total);
        Assert.Equal(["Blåbær 59,90", "Blåbær 59,90", "Multe 89", "Multe 89"], Enumerable.Range(0, 4).Select(i => Text(result.Run, i)));
    }

    [Fact]
    public void A_field_the_data_lacks_turns_the_job_away_naming_it()
    {
        Template("Syltetøy", "{Produkt} {Pris} {date}");
        var result = JobBuilder.Build(new JobRequest("Syltetøy", [Row(("Produkt", "Blåbær"))], 1, JobSource.Http, "test"), _library, DateTime.Now);
        Assert.Null(result.Run);
        Assert.Contains("Pris", result.Problem);
        Assert.DoesNotContain("date", result.Problem);
    }

    [Fact]
    public void An_unknown_template_or_no_copies_is_turned_away()
    {
        Assert.NotNull(JobBuilder.Build(new JobRequest("Finnes ikke", null, 1, JobSource.CommandLine, "test"), _library, DateTime.Now).Problem);
        Template("Enkel", "Hei");
        Assert.NotNull(JobBuilder.Build(new JobRequest("Enkel", null, 0, JobSource.CommandLine, "test"), _library, DateTime.Now).Problem);
    }

    [Fact]
    public void Without_rows_the_template_prints_from_its_own_list()
    {
        string list = Path.Combine(_folder, "liste.csv");
        File.WriteAllText(list, "Produkt\nBlåbær\nMulte\n");
        Template("Fra liste", "{Produkt}", dataFile: list);
        var result = JobBuilder.Build(new JobRequest("Fra liste", null, 1, JobSource.Folder, "test"), _library, DateTime.Now);
        Assert.Equal(["Blåbær", "Multe"], Enumerable.Range(0, result.Run!.Total).Select(i => Text(result.Run, i)));
    }

    [Fact]
    public void The_counter_numbers_each_label_and_moves_on_after_printing()
    {
        Template("Nummer", "Nr {counter}", counter: 41);
        var result = JobBuilder.Build(new JobRequest("Nummer", null, 3, JobSource.CommandLine, "test"), _library, DateTime.Now);
        Assert.Equal(["Nr 41", "Nr 42", "Nr 43"], Enumerable.Range(0, 3).Select(i => Text(result.Run!, i)));
        JobBuilder.MoveCounterOn(result.TemplateFile!, 3);
        Assert.Equal(44, LabelDocument.Load(result.TemplateFile!).CounterNext);
    }
}
