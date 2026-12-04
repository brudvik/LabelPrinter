namespace LabelPrinter.Tests;

/// <summary>Undo and redo over label states.</summary>
public class UndoHistoryTests
{
    private static readonly DateTime T0 = new(2026, 12, 4, 12, 0, 0);

    /// <summary>Text-only changes count as typing, as in the window.</summary>
    private static UndoHistory<LabelDocument> History(LabelDocument start) =>
        new(start, LabelDocument.DiffersOnlyInTyping);

    private static LabelDocument Doc(string text, bool bold = true) =>
        new LabelDocument().WithMain(new TextElement { Text = text, Bold = bold }, null, null);

    [Fact]
    public void Undo_and_redo_walk_back_and_forth()
    {
        var h = History(Doc("A"));
        h.Record(Doc("A", bold: false), T0);
        h.Record(Doc("B", bold: false), T0.AddSeconds(5));

        Assert.Equal(Doc("A", bold: false), h.Undo());
        Assert.Equal(Doc("A"), h.Undo());
        Assert.Null(h.Undo());
        Assert.Equal(Doc("A", bold: false), h.Redo());
        Assert.Equal(Doc("B", bold: false), h.Redo());
        Assert.False(h.CanRedo);
    }

    [Fact]
    public void Typing_in_quick_succession_is_one_step()
    {
        var h = History(Doc(""));
        h.Record(Doc("H"), T0);
        h.Record(Doc("He"), T0.AddMilliseconds(300));
        h.Record(Doc("Hei"), T0.AddMilliseconds(600));

        Assert.Equal(Doc(""), h.Undo());   // the whole word at once
        Assert.False(h.CanUndo);
    }

    [Fact]
    public void A_pause_in_typing_starts_a_new_step()
    {
        var h = History(Doc(""));
        h.Record(Doc("Hei"), T0);
        h.Record(Doc("Hei du"), T0.AddSeconds(5));

        Assert.Equal(Doc("Hei"), h.Undo());
        Assert.Equal(Doc(""), h.Undo());
    }

    [Fact]
    public void Another_kind_of_change_is_never_merged_with_typing()
    {
        var h = History(Doc(""));
        h.Record(Doc("Hei"), T0);
        h.Record(Doc("Hei", bold: false), T0.AddMilliseconds(200));

        Assert.Equal(Doc("Hei"), h.Undo());
    }

    [Fact]
    public void A_new_change_after_undo_drops_the_redo()
    {
        var h = History(Doc("A"));
        h.Record(Doc("B"), T0);
        h.Undo();
        h.Record(Doc("C"), T0.AddSeconds(5));

        Assert.False(h.CanRedo);
        Assert.Equal(Doc("A"), h.Undo());
    }

    [Fact]
    public void An_unchanged_state_is_not_a_step()
    {
        var h = History(Doc("A"));
        Assert.False(h.Record(Doc("A"), T0));
        Assert.False(h.CanUndo);
    }

    [Fact]
    public void Rebase_and_reset_leave_nothing_to_undo()
    {
        var h = History(Doc("A"));
        h.Rebase(Doc("A2"));                 // e.g. the counter moved on after printing
        Assert.False(h.CanUndo);
        Assert.Equal(Doc("A2"), h.Current);

        h.Record(Doc("B"), T0);
        h.Reset(Doc("Opened"));
        Assert.False(h.CanUndo);
        Assert.False(h.CanRedo);
    }

    [Fact]
    public void Only_the_newest_steps_are_kept()
    {
        var h = History(Doc("0"));
        for (int i = 1; i <= UndoHistory<LabelDocument>.MaxSteps + 20; i++)
            h.Record(Doc(i.ToString(), bold: i % 2 == 0), T0.AddSeconds(10 * i));

        int steps = 0;
        while (h.Undo() is not null) steps++;
        Assert.Equal(UndoHistory<LabelDocument>.MaxSteps, steps);
    }
}
