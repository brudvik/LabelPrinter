using System.Text.Json;

namespace LabelPrinter.Tests;

/// <summary>
/// Format 2 of the .label file: elements in boxes. Labels saved in format 1 (and the settings' last
/// session) read into elements and draw as before; arranged by hand, elements keep their boxes and turns.
/// </summary>
public sealed class LabelFormatTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("labelprinter-format-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private const string Version1 = """
        {
          "FormatVersion": 1, "LabelSize": "40 × 30 mm", "WidthMm": 40, "HeightMm": 30,
          "Text": "Wi-Fi\nHjemme", "FontFamily": "Arial", "FontSizePt": 14, "AutoFit": true, "Bold": false,
          "HAlign": 0, "VAlign": 1, "PaddingMm": 1.5, "Border": true, "Rotate90": false, "Invert": false,
          "CodeType": "QrCode", "CodeData": "WIFI:T:WPA;S:Hjemme;P:x;;", "CounterNext": 7, "DataFile": null,
          "Picture": null, "PictureDither": true
        }
        """;

    private LabelDocument Read(string json)
    {
        string path = Path.Combine(_dir, "label.label");
        File.WriteAllText(path, json);
        return LabelDocument.Load(path);
    }

    [Fact]
    public void A_format_1_label_reads_into_elements_placed_by_the_app()
    {
        var doc = Read(Version1);
        Assert.True(doc.AutoArrange);
        Assert.Equal(LabelDocument.CurrentFormatVersion, doc.FormatVersion);
        Assert.Equal(2, doc.Elements.Count);
        Assert.Equal(new TextElement { Text = "Wi-Fi\nHjemme", Bold = false, HAlign = 0 }, doc.MainText! with { X = 0, Y = 0, Width = 0, Height = 0 });
        Assert.Equal("WIFI:T:WPA;S:Hjemme;P:x;;", doc.MainCode!.Data);
        Assert.True(doc.Border);
        Assert.Equal(7, doc.CounterNext);
    }

    [Fact]
    public void A_format_1_label_draws_exactly_as_before()
    {
        var doc = Read(Version1);
        var old = new LabelContent("Wi-Fi\nHjemme", "Arial", false, 14, true, StringAlignment.Near, StringAlignment.Center,
            1.5f, Border: true, Invert: false, Rotate90: false, CodeType.QrCode, "WIFI:T:WPA;S:Hjemme;P:x;;");
        using var before = LabelRenderer.Render(40, 30, old);
        using var now = LabelRenderer.Render(doc.ToScene(DateTime.Now), out _);
        for (int y = 0; y < before.Height; y++)
            for (int x = 0; x < before.Width; x++)
                Assert.Equal(before.GetPixel(x, y).ToArgb(), now.GetPixel(x, y).ToArgb());
    }

    [Fact]
    public void Saving_writes_format_2_without_the_old_fields()
    {
        var doc = Read(Version1);
        string path = Path.Combine(_dir, "saved.label");
        doc.Save(path);
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("FormatVersion").GetInt32());
        foreach (string old in new[] { "Text", "FontFamily", "CodeType", "CodeData", "Picture", "PictureDither", "Bold" })
            Assert.False(root.TryGetProperty(old, out _), $"{old} written");
        Assert.Equal(doc, LabelDocument.Load(path));
    }

    [Fact]
    public void The_last_session_in_old_settings_reads_too()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>($$"""{ "Session": {{Version1}} }""")!;
        Assert.Equal("Wi-Fi\nHjemme", settings.Session!.MainText!.Text);
        Assert.Equal(CodeType.QrCode, settings.Session.MainCode!.CodeType);
    }

    [Fact]
    public void Elements_arranged_by_hand_keep_their_boxes_and_turns()
    {
        var doc = new LabelDocument
        {
            AutoArrange = false,
            Elements = new LabelElement[]
            {
                new TextElement { Text = "Skrått", X = 2, Y = 3.5m, Width = 20, Height = 8, Rotation = 30 },
                new CodeElement { CodeType = CodeType.QrCode, Data = "A", X = 25, Y = 5, Width = 12, Height = 12, Rotation = 90 },
                new PictureElement { Picture = Motifs.PictureData("star")!, Dither = false, X = 1, Y = 15, Width = 10, Height = 10 },
            },
        };
        string path = Path.Combine(_dir, "free.label");
        doc.Save(path);
        var read = LabelDocument.Load(path);
        Assert.Equal(doc, read);
        Assert.Equal(doc.Arranged(), doc); // the app leaves a label arranged by hand alone

        var scene = read.ToScene(DateTime.Now);
        Assert.Equal(new RectangleF(2, 3.5f, 20, 8), scene.Items[0].BoundsMm);
        Assert.Equal(30, scene.Items[0].Rotation);
        Assert.IsType<SceneCode>(scene.Items[1]);
        Assert.IsType<ScenePicture>(scene.Items[2]);
    }

    [Fact]
    public void The_app_places_the_elements_where_its_layout_puts_them()
    {
        var doc = new LabelDocument().WithMain(new TextElement { Text = "Hei" }, new CodeElement { CodeType = CodeType.QrCode, Data = "A" }, null);
        var scene = AutoLayout.Arrange(new LabelContent("Hei", "Arial", true, 14, true, StringAlignment.Center, StringAlignment.Center,
            1.5f, false, false, false, CodeType.QrCode, "A"), 40, 30, out _);
        Assert.Equal(scene.Items.OfType<SceneCode>().Single().BoundsMm, doc.MainCode!.Bounds, new BoundsComparer());
        Assert.Equal(scene.Items.OfType<SceneText>().Single().BoundsMm, doc.MainText!.Bounds, new BoundsComparer());
    }

    [Fact]
    public void A_new_element_on_a_label_arranged_by_hand_gets_the_apps_place_and_the_others_stay()
    {
        var text = new TextElement { Text = "Hei", X = 20, Y = 2, Width = 18, Height = 6 };
        var doc = new LabelDocument { AutoArrange = false, Elements = new LabelElement[] { text } };
        var withCode = doc.WithMain(text, new CodeElement { CodeType = CodeType.QrCode, Data = "A" }, null);
        Assert.Equal(text, withCode.MainText);
        Assert.True(withCode.MainCode!.Width > 0);
    }

    [Fact]
    public void Typing_is_told_apart_from_other_changes()
    {
        var a = new LabelDocument().WithMain(new TextElement { Text = "Hei" }, new CodeElement { Data = "1" }, null);
        var typed = a.WithMain(a.MainText! with { Text = "Hei du" }, a.MainCode! with { Data = "12" }, null);
        var bolder = a.WithMain(a.MainText! with { Bold = false }, a.MainCode, null);
        Assert.True(LabelDocument.DiffersOnlyInTyping(a, typed));
        Assert.False(LabelDocument.DiffersOnlyInTyping(a, bolder));
    }

    /// <summary>Boxes equal to a ten-thousandth of a millimetre (they are stored rounded to that).</summary>
    private sealed class BoundsComparer : IEqualityComparer<RectangleF>
    {
        public bool Equals(RectangleF a, RectangleF b) =>
            Math.Abs(a.X - b.X) < 1e-3 && Math.Abs(a.Y - b.Y) < 1e-3 && Math.Abs(a.Width - b.Width) < 1e-3 && Math.Abs(a.Height - b.Height) < 1e-3;

        public int GetHashCode(RectangleF r) => 0;
    }
}
