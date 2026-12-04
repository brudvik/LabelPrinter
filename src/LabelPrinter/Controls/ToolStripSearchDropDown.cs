using System.ComponentModel;

namespace LabelPrinter;

/// <summary>A <see cref="SearchDropDown"/> on a toolbar.</summary>
public sealed class ToolStripSearchDropDown : ToolStripControlHost
{
    private static readonly ToolTip Tips = new();

    private readonly int _logicalWidth;

    /// <param name="width">Width at 100 % scaling; <see cref="Fit"/> scales it for the window.</param>
    public ToolStripSearchDropDown(int width, string toolTip) : base(new SearchDropDown())
    {
        _logicalWidth = width;
        AutoSize = false;
        Size = new Size(width, 28);
        Tips.SetToolTip(Control, toolTip);
    }

    /// <summary>
    /// Sizes the field for the window's font and scaling: the width grows with display scaling and
    /// <paramref name="textScale"/> (Windows' text size), the height fits the font.
    /// </summary>
    public void Fit(Font font, float dpiScale, float textScale)
    {
        Control.Font = font;
        Size = new Size((int)Math.Round(_logicalWidth * dpiScale * textScale), DropDown.FittingHeight);
    }

    public SearchDropDown DropDown => (SearchDropDown)Control;
    public List<object> Items => DropDown.Items;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => DropDown.SelectedIndex;
        set => DropDown.SelectedIndex = value;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get => DropDown.SelectedItem;
        set => DropDown.SelectedItem = value;
    }

    public event EventHandler? SelectedIndexChanged
    {
        add => DropDown.SelectedIndexChanged += value;
        remove => DropDown.SelectedIndexChanged -= value;
    }
}
