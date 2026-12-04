using System.ComponentModel;

namespace LabelPrinter;

/// <summary>
/// Buttons in an even grid: every button as wide and as tall as the others, filling the width they are
/// given, so a card's buttons line up instead of each being as wide as its own text. As many columns as fit
/// the widest button (at most <see cref="MaxColumns"/>), so larger text or a narrower column falls back to
/// fewer; the grid's height follows its rows. Anchor it left and right in its parent.
/// </summary>
public sealed class ButtonGrid : Panel
{
    /// <summary>The most buttons side by side.</summary>
    [DefaultValue(2)]
    public int MaxColumns { get; set; } = 2;

    /// <summary>The space between buttons, at 100 %.</summary>
    [DefaultValue(8)]
    public int Gap { get; set; } = 8;

    /// <summary>Adds buttons in order: left to right, then the next row.</summary>
    public void AddRange(params Control[] buttons)
    {
        foreach (var b in buttons)
        {
            b.AutoSize = false; // the grid gives each its size
            b.Margin = Padding.Empty;
        }
        Controls.AddRange(buttons);
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var buttons = Controls.Cast<Control>().ToList();
        if (buttons.Count == 0 || Width <= 0) return;
        int gap = LogicalToDeviceUnits(Gap);
        var wanted = buttons.Select(b => b.GetPreferredSize(Size.Empty)).ToList();
        // Each button's narrowest whole width decides the columns; the cells are then as wide as there is room.
        int widest = buttons.Select((b, i) => b is ModernButton m ? m.SnugWidth : wanted[i].Width).Max();
        int tallest = wanted.Max(s => s.Height);
        int columns = Math.Max(1, MaxColumns);
        while (columns > 1 && columns * widest + (columns - 1) * gap > Width) columns--;
        int cell = (Width - (columns - 1) * gap) / columns;
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].SetBounds(i % columns * (cell + gap), i / columns * (tallest + gap), cell, tallest);
        int rows = (buttons.Count + columns - 1) / columns;
        int height = rows * tallest + (rows - 1) * gap;
        if (Height != height) Height = height; // the parent lays out again for the new height
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        PerformLayout(); // a new width may mean another number of columns
    }
}
