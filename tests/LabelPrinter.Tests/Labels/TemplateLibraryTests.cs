using System.Globalization;

namespace LabelPrinter.Tests;

/// <summary>
/// The template library: the built-in templates (in every language, and that each one draws without a
/// problem), saving, reading and deleting the user's own, and the picker's search.
/// </summary>
public sealed class TemplateLibraryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "LabelPrinterTemplates-" + Guid.NewGuid().ToString("N"));
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _uiCulture;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    public static TheoryData<string> LanguageCodes => new(Localization.Languages.Select(l => l.Code));

    [Fact]
    public void The_blank_label_comes_first_and_ids_are_unique()
    {
        var all = TemplateLibrary.BuiltIn();
        Assert.True(all[0].IsBlank);
        Assert.Equal(all.Count, all.Select(t => t.Id).Distinct().Count());
        Assert.All(all.Skip(1), t => Assert.NotEqual(TemplateCategory.None, t.Category));
    }

    [Theory]
    [MemberData(nameof(LanguageCodes))]
    public void Every_built_in_template_draws_without_a_problem(string code)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(code);
        foreach (var t in TemplateLibrary.BuiltIn().Where(t => !t.IsBlank))
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Name), t.Id);
            Assert.False(string.IsNullOrWhiteSpace(t.Description), t.Id);
            using var label = LabelRenderer.Render(t.DocumentFor("", 40, 30)!.ToScene(DateTime.Now, 1, null, out var layoutProblem), out var problem);
            problem ??= layoutProblem;
            Assert.True(problem is null, $"{code} {t.Id}: {problem}");
        }
    }

    [Fact]
    public void Built_in_templates_follow_the_language()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var english = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:freezer");
        CultureInfo.CurrentUICulture = new CultureInfo("nb");
        var norwegian = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:freezer");

        Assert.Equal("Freezer label", english.Name);
        Assert.Equal("Frysemerke", norwegian.Name);
        Assert.StartsWith("Kjøttdeig\n", norwegian.Document!.MainText!.Text);
    }

    [Fact]
    public void Variables_are_filled_in_for_the_thumbnail()
    {
        var freezer = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:freezer");
        string text = freezer.Document!.ToScene(new DateTime(2026, 12, 4)).Items.OfType<SceneText>().Single().Text;
        Assert.DoesNotContain("{date", text);
        Assert.Contains(new DateTime(2027, 3, 4).ToString("d"), text); // 90 days on
    }

    [Fact]
    public void A_built_in_template_takes_the_window_size_and_a_users_keeps_its_own()
    {
        var builtIn = TemplateLibrary.BuiltIn().Single(t => t.Id == "builtin:shelf");
        var applied = builtIn.DocumentFor("50 × 30 mm", 50, 30)!;
        Assert.Equal(50, applied.WidthMm);

        var lib = new TemplateLibrary(_folder);
        var mine = lib.Save("Wide", new LabelDocument { WidthMm = 48, HeightMm = 20, LabelSize = LabelDocument.CustomSize });
        Assert.Equal(48, mine.DocumentFor("40 × 30 mm", 40, 30)!.WidthMm);
        Assert.Null(TemplateLibrary.BuiltIn()[0].DocumentFor("40 × 30 mm", 40, 30));
    }

    [Fact]
    public void Saved_templates_start_over_and_can_be_read_and_deleted()
    {
        var lib = new TemplateLibrary(_folder);
        Assert.Empty(lib.UserTemplates()); // no folder yet

        lib.Save(" Jam ", new LabelDocument { CounterNext = 57, DataFile = @"C:\list.csv" }.WithMain(new TextElement { Text = "Jam" }, null, null));
        Assert.True(lib.Exists("Jam"));

        var saved = Assert.Single(lib.UserTemplates());
        Assert.Equal("Jam", saved.Name);
        Assert.Equal(TemplateCategory.Mine, saved.Category);
        Assert.True(saved.IsUser);
        Assert.Equal(1, saved.Document!.CounterNext);   // numbering starts over
        Assert.Null(saved.Document.DataFile);           // not tied to a list file

        TemplateLibrary.Delete(saved);
        Assert.Empty(lib.UserTemplates());
    }

    [Fact]
    public void A_broken_template_file_is_left_out()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "broken.label"), "not json");
        new TemplateLibrary(_folder).Save("Fine", new LabelDocument());

        Assert.Equal(["Fine"], new TemplateLibrary(_folder).UserTemplates().Select(t => t.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a/b")]
    [InlineData("what?")]
    public void Names_a_file_cannot_have_are_refused(string name)
    {
        Assert.NotNull(TemplateLibrary.ProblemWithName(name));
        Assert.Throws<ArgumentException>(() => new TemplateLibrary(_folder).Save(name, new LabelDocument()));
    }

    [Fact]
    public void Built_in_templates_cannot_be_deleted()
    {
        Assert.Throws<InvalidOperationException>(() => TemplateLibrary.Delete(TemplateLibrary.BuiltIn()[1]));
    }

    [Fact]
    public void The_search_looks_in_names_descriptions_and_groups()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("nb");
        var all = TemplateLibrary.BuiltIn();

        Assert.Contains(TemplateLibrary.Filter(all, null, "frys"), t => t.Id == "builtin:freezer");
        Assert.Contains(TemplateLibrary.Filter(all, null, "kjøkken"), t => t.Id == "builtin:jar");    // group name
        Assert.Empty(TemplateLibrary.Filter(all, null, "ingenting slikt"));

        var kitchen = TemplateLibrary.Filter(all, TemplateCategory.Kitchen, null);
        Assert.True(kitchen[0].IsBlank);                               // blank is offered in every group
        Assert.All(kitchen.Skip(1), t => Assert.Equal(TemplateCategory.Kitchen, t.Category));
        Assert.Empty(TemplateLibrary.Filter(all, TemplateCategory.Mine, null)); // not among the user's own
    }
}
