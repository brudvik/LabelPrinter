using System.Text.Json;

namespace LabelPrinter.Tests;

/// <summary>
/// A label with more than one of a kind: the window edits the chosen one and leaves the others be, typing
/// in any text still merges into one undo step, things added besides the app's layout are drawn on top of
/// it, and shapes are saved and read back.
/// </summary>
public class ElementEditingTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0);

    private static LabelDocument TwoTexts() => new LabelDocument { AutoArrange = false } with
    {
        Elements = new ElementList([
            new TextElement { Text = "First" }.Placed(new RectangleF(2, 2, 20, 8), 0),
            new TextElement { Text = "Second" }.Placed(new RectangleF(2, 15, 20, 8), 0),
        ]),
    };

    [Fact]
    public void The_chosen_text_is_edited_and_the_other_kept()
    {
        var doc = TwoTexts();
        var second = doc.Nth<TextElement>(1)! with { Text = "Changed", Bold = false };
        var edited = doc.WithEdited(second, null, null, new EditTargets(1, 0, 0));
        Assert.Equal("First", edited.Nth<TextElement>(0)!.Text);
        Assert.Equal("Changed", edited.Nth<TextElement>(1)!.Text);
        Assert.Equal(doc.Nth<TextElement>(1)!.Bounds, edited.Nth<TextElement>(1)!.Bounds);
        Assert.Equal(2, edited.Elements.Count);
    }

    [Fact]
    public void Typing_in_any_text_is_typing()
    {
        var a = TwoTexts();
        var b = a.WithEdited(a.Nth<TextElement>(1)! with { Text = "Secon" }, null, null, new EditTargets(1, 0, 0));
        Assert.True(LabelDocument.DiffersOnlyInTyping(a, b));
        var bolder = a.WithEdited(a.Nth<TextElement>(1)! with { Bold = false }, null, null, new EditTargets(1, 0, 0));
        Assert.False(LabelDocument.DiffersOnlyInTyping(a, bolder));
    }

    [Fact]
    public void Things_added_to_a_label_the_app_arranges_are_drawn_on_top_in_their_own_boxes()
    {
        var line = new ShapeElement { Shape = ShapeKind.Line }.Placed(new RectangleF(5, 25, 30, 2), 0);
        var doc = new LabelDocument().WithMain(new TextElement { Text = "Hi" }, null, null);
        doc = doc with { Elements = new ElementList([.. doc.Elements, line]) };
        var scene = doc.ToScene(Now);
        Assert.IsType<SceneShape>(scene.Items[^1]);
        Assert.Equal(line.Bounds, scene.Items[^1].BoundsMm);
        Assert.Contains(scene.Items, i => i is SceneText);
    }

    [Fact]
    public void A_shape_is_saved_by_name_and_read_back()
    {
        var shape = new ShapeElement { Shape = ShapeKind.Ellipse, StrokeMm = 0.8m, Filled = true }.Placed(new RectangleF(1, 2, 3, 4), 30);
        var doc = new LabelDocument { AutoArrange = false } with { Elements = new ElementList([shape]) };
        string json = JsonSerializer.Serialize(doc);
        Assert.Contains("\"Kind\":\"Shape\"", json);
        Assert.Contains("\"Shape\":\"Ellipse\"", json);
        var back = JsonSerializer.Deserialize<LabelDocument>(json)!;
        Assert.Equal(doc.Elements, back.Elements);
    }

    [Fact]
    public void A_hidden_layer_is_kept_but_neither_drawn_nor_written_when_shown()
    {
        var line = new ShapeElement().Placed(new RectangleF(5, 25, 30, 2), 0);
        var doc = new LabelDocument { AutoArrange = false } with { Elements = new ElementList([line, line with { Hidden = true }]) };
        Assert.Single(doc.ToScene(Now).Items);
        string json = JsonSerializer.Serialize(doc);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"Hidden\""));
        Assert.Equal(doc.Elements, JsonSerializer.Deserialize<LabelDocument>(json)!.Elements);
    }

    [Fact]
    public void A_hidden_main_text_is_left_out_of_the_apps_layout()
    {
        var doc = new LabelDocument().WithMain(new TextElement { Text = "Hi", Hidden = true }, null, null);
        Assert.DoesNotContain(doc.ToScene(Now).Items, i => i is SceneText { Text: "Hi" });
    }
}
