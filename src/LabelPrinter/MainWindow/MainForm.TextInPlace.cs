namespace LabelPrinter;

/// <summary>
/// Typing a text right on the label: a double click on a text (or Enter or F2 with one text chosen) opens a
/// text box over it, in its font, size and alignment, as it will be printed. What is typed goes through the
/// text card's own box, so the label, the card and undo follow as they do there. Esc, a click elsewhere or
/// Ctrl+Enter ends it; Enter makes a new line.
/// </summary>
public sealed partial class MainForm
{
    private TextBox? _inPlace;
    private Font? _inPlaceFont; // the box's own font, made anew as the size changes
    private int _inPlaceIndex = -1;

    /// <summary>Whether a text is being typed on the label.</summary>
    private bool EditingInPlace => _inPlace is not null;

    /// <summary>
    /// Opens the text box over the text at <paramref name="index"/>, choosing it alone first. A turned text
    /// is typed in the card instead (a text box cannot be turned).
    /// </summary>
    private void BeginTextInPlace(int index)
    {
        EndTextInPlace();
        var doc = CurrentDocument();
        if (index < 0 || index >= doc.Elements.Count || doc.Elements[index] is not TextElement t) return;
        SelectElement(KeyOf(doc, index));
        if (t.Rotation % 360 != 0)
        {
            OpenCardFor(typeof(TextElement));
            _text.Focus();
            return;
        }
        TakeOverLayout(); // the box is placed on the element's own box, so the layout must not move under it
        _inPlaceIndex = IndexOf(CurrentDocument(), _selection);
        bool invert = _invert.Checked;
        _inPlace = new TextBox
        {
            Multiline = true, AcceptsReturn = true, BorderStyle = BorderStyle.None, WordWrap = false,
            Text = _text.Text, BackColor = invert ? Color.Black : Color.White, ForeColor = invert ? Color.White : Color.Black,
            TextAlign = t.HAlign switch { 0 => HorizontalAlignment.Left, 2 => HorizontalAlignment.Right, _ => HorizontalAlignment.Center },
        };
        _inPlace.TextChanged += (_, _) =>
        {
            if (_inPlace is null) return;
            _text.Text = _inPlace.Text; // the card's box carries it to the label, as if typed there
            PlaceTextInPlace();
        };
        _inPlace.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape || (e.KeyCode == Keys.Enter && e.Control))
            {
                e.SuppressKeyPress = true;
                EndTextInPlace();
                _preview.Focus();
            }
        };
        _inPlace.LostFocus += (_, _) => BeginInvoke(EndTextInPlace);
        _preview.Controls.Add(_inPlace);
        PlaceTextInPlace();
        _inPlace.Focus();
        _inPlace.SelectAll();
    }

    /// <summary>
    /// Puts the text box over its text, with the font at the size the text is drawn at on screen, as high as
    /// its lines and placed in the element's box as the text is (top, middle or bottom).
    /// </summary>
    private void PlaceTextInPlace()
    {
        if (_inPlace is null) return;
        var doc = CurrentDocument();
        if (_inPlaceIndex < 0 || _inPlaceIndex >= doc.Elements.Count || doc.Elements[_inPlaceIndex] is not TextElement t) return;
        var scene = new SceneText(t.Bounds, 0, t.Text, t.FontFamily, t.Bold, (float)t.FontSizePt, t.AutoFit,
            (StringAlignment)Math.Clamp(t.HAlign, 0, 2), (StringAlignment)Math.Clamp(t.VAlign, 0, 2));
        float sizePt = LabelRenderer.TextSizePt(scene);
        float k = PixelsPerMm;
        float px = Math.Max(4, sizePt / 72f * 25.4f * k);
        if (_inPlaceFont is null || Math.Abs(_inPlaceFont.Size - px) > 0.5f)
        {
            var old = _inPlaceFont;
            try { _inPlaceFont = new Font(t.FontFamily, px, t.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (ArgumentException) { _inPlaceFont = new Font(FontFamily.GenericSansSerif, px, GraphicsUnit.Pixel); }
            _inPlace.Font = _inPlaceFont;
            old?.Dispose();
        }

        var label = LabelOnScreen();
        var box = new Rectangle((int)(label.X + t.Bounds.X * k), (int)(label.Y + t.Bounds.Y * k),
            Math.Max(Px(24), (int)(t.Bounds.Width * k)), Math.Max(Px(16), (int)(t.Bounds.Height * k)));
        int lines = Math.Max(1, _inPlace.Lines.Length);
        int height = Math.Min(Math.Max(box.Height, _inPlace.Font.Height), lines * _inPlace.Font.Height + Px(4));
        int top = t.VAlign switch { 0 => box.Y, 2 => box.Bottom - height, _ => box.Y + (box.Height - height) / 2 };
        _inPlace.Bounds = new Rectangle(box.X, top, box.Width, height);
    }

    /// <summary>Closes the text box; what was typed stays (it went to the label as it was typed).</summary>
    private void EndTextInPlace()
    {
        if (_inPlace is not { } box) return;
        _inPlace = null;
        _inPlaceIndex = -1;
        _preview.Controls.Remove(box);
        box.Dispose();
        _inPlaceFont?.Dispose();
        _inPlaceFont = null;
        _preview.Invalidate();
    }
}
