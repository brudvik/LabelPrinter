namespace LabelPrinter.Tests;

/// <summary>
/// Printing from the command line: the words it takes (in English and Norwegian), the list read where the
/// command was given, fields alone or over a list, what is wrong said plainly, and the job surviving the trip
/// down the pipe as one line.
/// </summary>
public sealed class CommandLineJobTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("cmdline").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Csv(string text)
    {
        string path = Path.Combine(_folder, "list.csv");
        File.WriteAllText(path, text);
        return path;
    }

    [Theory]
    [InlineData("print", true)]
    [InlineData("SKRIV-UT", true)]
    [InlineData("C:\\labels\\a.label", false)]
    [InlineData("--tray", false)]
    public void Knows_a_print_command_by_its_first_word(string first, bool print) =>
        Assert.Equal(print, CommandLineJob.IsPrintCommand([first]));

    [Fact]
    public void Reads_template_list_and_copies_in_either_language()
    {
        string csv = Csv("Product;Price\nBlueberry;45\nRaspberry;50\n");
        var english = CommandLineJob.Parse(["print", "--template", "Jam", "--data", csv, "--copies", "2"], out var problem);
        Assert.Null(problem);
        Assert.NotNull(english);
        Assert.Equal("Jam", english.Template);
        Assert.Equal(2, english.Copies);
        Assert.Equal(JobSource.CommandLine, english.Source);
        Assert.Equal("list.csv", english.From);
        Assert.Equal(["Blueberry", "Raspberry"], english.Rows!.Select(r => r["Product"]));

        var norwegian = CommandLineJob.Parse(["skriv-ut", "--mal", "Jam", "--liste", csv, "--antall", "2"], out _);
        Assert.Equal(english.Rows!.Count, norwegian!.Rows!.Count);
        Assert.Equal(2, norwegian.Copies);
    }

    [Fact]
    public void Fields_alone_make_one_label_and_over_a_list_go_on_every_row()
    {
        var single = CommandLineJob.Parse(["print", "--template", "Jam", "--field", "Product=Blueberry", "--felt", "Price=45"], out _);
        var row = Assert.Single(single!.Rows!);
        Assert.Equal("Blueberry", row["product"]);
        Assert.Equal("45", row["Price"]);

        string csv = Csv("Product;Price\nBlueberry;45\nRaspberry;50\n");
        var list = CommandLineJob.Parse(["print", "--template", "Jam", "--data", csv, "--field", "price=99"], out _);
        Assert.All(list!.Rows!, r => Assert.Equal("99", r["Price"]));
        Assert.Equal("Raspberry", list.Rows![1]["Product"]);
    }

    [Fact]
    public void Without_a_list_or_fields_the_template_prints_as_it_is()
    {
        var job = CommandLineJob.Parse(["print", "--template", "Jam"], out _);
        Assert.Null(job!.Rows);
        Assert.Equal(1, job.Copies);
    }

    [Theory]
    [InlineData("--copies", "0")]
    [InlineData("--copies", "many")]
    [InlineData("--field", "NoEquals")]
    [InlineData("--colour", "red")]
    public void Says_what_is_wrong(string option, string value)
    {
        Assert.Null(CommandLineJob.Parse(["print", "--template", "Jam", option, value], out var problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public void Needs_a_template_a_value_after_each_option_and_a_readable_list()
    {
        Assert.Null(CommandLineJob.Parse(["print", "--copies", "2"], out var noTemplate));
        Assert.NotNull(noTemplate);
        Assert.Null(CommandLineJob.Parse(["print", "--template"], out var noValue));
        Assert.Contains("--template", noValue);
        Assert.Null(CommandLineJob.Parse(["print", "--template", "Jam", "--data", Path.Combine(_folder, "none.csv")], out var noFile));
        Assert.NotNull(noFile);
    }

    [Fact]
    public void A_job_goes_down_the_pipe_as_one_line_and_comes_back_the_same()
    {
        var job = CommandLineJob.Parse(["print", "--template", "Syltetøy", "--field", "Produkt=Blåbær; «søt»", "--copies", "3"], out _)!;
        string line = CommandLineJob.ToLine(job);
        Assert.StartsWith(CommandLineJob.LinePrefix, line);
        Assert.DoesNotContain('\n', line);
        var back = CommandLineJob.FromLine(line)!;
        Assert.Equal(job.Template, back.Template);
        Assert.Equal(3, back.Copies);
        Assert.Equal("Blåbær; «søt»", back.Rows![0]["Produkt"]);
        Assert.Equal(JobSource.CommandLine, back.Source);
        Assert.Null(CommandLineJob.FromLine("C:\\labels\\a.label"));
        Assert.Null(CommandLineJob.FromLine(CommandLineJob.LinePrefix + "{not json"));
    }
}
