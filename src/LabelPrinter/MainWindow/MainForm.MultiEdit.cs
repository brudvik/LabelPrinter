namespace LabelPrinter;

/// <summary>
/// The part of the main window that changes several chosen elements at once. The cards and the font
/// toolbar edit one text and one shape (the one chosen last), but when several texts or shapes are chosen,
/// a change made there (bold, a font, a size, line spacing, a line's thickness …) is made on all of them.
/// Only what was changed is copied: making three texts bold leaves their fonts as they were.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// Copies each text setting to the other chosen texts as it is changed. Wired before the handlers that
    /// redraw, so the other texts have changed by the time the label is drawn and recorded for undo.
    /// </summary>
    private void WireMultiEdit()
    {
        void OnText(Func<TextElement, TextElement> change) => SpreadToChosen(change);
        _font.SelectedIndexChanged += (_, _) => OnText(t => t with { FontFamily = _font.SelectedItem as string ?? t.FontFamily });
        _fontSize.ValueChanged += (_, _) => OnText(t => t with { FontSizePt = _fontSize.Value });
        _autoFit.Changed += () => OnText(t => t with { AutoFit = _autoFit.Checked });
        _bold.Changed += () => OnText(t => t with { Bold = _bold.Checked });
        _italic.Changed += () => OnText(t => t with { Italic = _italic.Checked });
        _underline.Changed += () => OnText(t => t with { Underline = _underline.Checked });
        _textOnBlack.Changed += () => OnText(t => t with { Inverted = _textOnBlack.Checked });
        _lineSpacing.ValueChanged += (_, _) => OnText(t => t with { LineSpacing = _lineSpacing.Value });
        _letterSpacing.ValueChanged += (_, _) => OnText(t => t with { LetterSpacing = _letterSpacing.Value });
        _hAlign.Changed += () => OnText(t => t with { HAlign = _hAlign.Selected });
        _vAlign.Changed += () => OnText(t => t with { VAlign = _vAlign.Selected });
    }

    /// <summary>
    /// Makes <paramref name="change"/> on the chosen elements of kind <typeparamref name="T"/> other than the
    /// one the cards edit (which takes the change from the cards themselves). Nothing while the cards are being
    /// filled in: that is showing values, not changing them.
    /// </summary>
    private void SpreadToChosen<T>(Func<T, T> change) where T : LabelElement
    {
        if (_loading || _fillingFormat) return;
        var doc = _arrangement;
        var edited = typeof(T) == typeof(ShapeElement) ? doc.Nth<ShapeElement>(_editing.Shape) as LabelElement
            : typeof(T) == typeof(TextElement) ? doc.Nth<TextElement>(_editing.Text) : null;
        var chosen = SelectedIndices(doc);
        if (chosen.Count < 2) return;
        var list = doc.Elements.ToList();
        bool any = false;
        foreach (int i in chosen)
        {
            if (list[i] is not T element || ReferenceEquals(list[i], edited)) continue;
            list[i] = change(element);
            any = true;
        }
        if (any) _arrangement = doc with { Elements = list };
    }
}
