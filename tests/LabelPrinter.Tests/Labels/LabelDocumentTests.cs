namespace LabelPrinter.Tests;

/// <summary>.label files: saving, reading back, spotting changes, and coping with bad files.</summary>
public sealed class LabelDocumentTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("labelprinter-tests-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string PathFor(string name) => Path.Combine(_dir, name);

    private static readonly TextElement SampleText = new()
    {
        Text = "Blåbærsyltetøy\n2026",
        FontFamily = "Segoe UI",
        FontSizePt = 22,
        AutoFit = false,
        Bold = false,
        HAlign = 0,
        VAlign = 2,
    };

    private static readonly CodeElement SampleCode = new() { CodeType = CodeType.QrCode, Data = "https://example.com/syltetøy" };

    private static LabelDocument Sample() => new LabelDocument
    {
        LabelSize = LabelDocument.CustomSize,
        WidthMm = 35.5m,
        HeightMm = 25,
        PaddingMm = 2.5m,
        Border = true,
        Rotate90 = true,
        Invert = true,
        CounterNext = 42,
        DataFile = @"C:\lister\syltetøy.csv",
    }.WithMain(SampleText, SampleCode, null);

    [Fact]
    public void Saved_label_reads_back_identical()
    {
        string path = PathFor("jam.label");
        Sample().Save(path);

        Assert.Equal(Sample(), LabelDocument.Load(path));
    }

    [Fact]
    public void File_is_readable_json_with_norwegian_letters_intact()
    {
        string path = PathFor("jam.label");
        Sample().Save(path);

        string json = File.ReadAllText(path);
        Assert.Contains("Blåbærsyltetøy", json);           // not escaped as \u00e5
        Assert.Contains("\"FormatVersion\": 2", json);
        Assert.Contains("\"CodeType\": \"QrCode\"", json);  // by name, not a number
        Assert.Contains("\"Kind\": \"Text\"", json);
    }

    [Fact]
    public void Saving_leaves_no_temporary_file()
    {
        string path = PathFor("jam.label");
        Sample().Save(path);
        Sample().Save(path);   // overwrite

        Assert.Equal(["jam.label"], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public void Any_change_makes_documents_differ()
    {
        Assert.Equal(Sample(), Sample());
        Assert.NotEqual(Sample(), Sample().WithMain(SampleText with { Text = "Jordbær" }, SampleCode, null));
        Assert.NotEqual(Sample(), Sample().WithMain(SampleText with { Bold = true }, SampleCode, null));
        Assert.NotEqual(Sample(), Sample() with { PaddingMm = 3 });
    }

    [Fact]
    public void Same_number_written_differently_is_no_change()
    {
        // NumericUpDown may hand back 1.50 where the file said 1.5.
        Assert.Equal(Sample() with { PaddingMm = 1.5m }, Sample() with { PaddingMm = 1.50m });
    }

    [Fact]
    public void Missing_fields_get_defaults()
    {
        string path = PathFor("old.label");
        File.WriteAllText(path, """{ "Text": "Bare tekst" }""");

        var doc = LabelDocument.Load(path);
        Assert.Equal("Bare tekst", doc.MainText!.Text);
        Assert.Equal(new LabelDocument().LabelSize, doc.LabelSize);
        Assert.True(doc.MainText.AutoFit);
        Assert.Null(doc.MainCode);                          // files from before codes existed
    }

    [Theory]
    [InlineData("this is not json")]
    [InlineData("")]
    [InlineData("null")]
    public void A_damaged_file_gives_a_clear_error(string content)
    {
        string path = PathFor("broken.label");
        File.WriteAllText(path, content);

        Assert.Throws<InvalidDataException>(() => LabelDocument.Load(path));
    }

    [Fact]
    public void Windows_line_breaks_are_stored_as_plain_newlines()
    {
        string path = PathFor("crlf.label");
        File.WriteAllText(path, """{ "Text": "a\r\nb" }""");

        Assert.Equal("a\nb", LabelDocument.Load(path).MainText!.Text);
        Assert.Equal("a\r\nb", LabelDocument.ForTextBox("a\nb"));
    }

    [Fact]
    public void A_list_moved_along_with_its_label_is_found_beside_it()
    {
        string label = PathFor("jam.label");
        string list = PathFor("syltetøy.csv");
        File.WriteAllText(list, "Navn\nBlåbær\n");

        // Stored where it was on another PC; now it sits next to the label.
        Assert.Equal(list, LabelDocument.ResolveDataFile(@"D:\gammel\mappe\syltetøy.csv", label));
    }

    [Fact]
    public void A_missing_list_keeps_its_stored_path_so_it_can_be_named()
    {
        string stored = @"D:\gammel\mappe\borte.csv";
        Assert.Equal(stored, LabelDocument.ResolveDataFile(stored, PathFor("jam.label")));
        Assert.Null(LabelDocument.ResolveDataFile(null, PathFor("jam.label")));
    }

    [Fact]
    public void Recent_files_newest_first_without_duplicates_and_capped()
    {
        var s = new AppSettings();
        for (int i = 1; i <= 10; i++) s.AddRecentFile($@"C:\labels\{i}.label");
        s.AddRecentFile(@"C:\LABELS\5.label");   // same file, other case

        Assert.Equal(AppSettings.MaxRecentFiles, s.RecentFiles.Count);
        Assert.Equal(@"C:\LABELS\5.label", s.RecentFiles[0]);
        Assert.Single(s.RecentFiles, f => f.EndsWith("5.label", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(@"C:\labels\1.label", s.RecentFiles);   // oldest dropped
    }
}
