namespace LabelPrinter;

/// <summary>
/// The surface the label preview is drawn on, which can also be worked on: it takes the keyboard when
/// clicked (a plain PictureBox never does), so the arrow keys move what is chosen on the label, and it
/// keeps the arrow keys for itself instead of letting them move focus to the next control.
/// </summary>
public sealed class LabelCanvas : PictureBox
{
    public LabelCanvas()
    {
        SetStyle(ControlStyles.Selectable | ControlStyles.UserMouse, true);
        TabStop = true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Escape or Keys.Enter || base.IsInputKey(keyData);
}
