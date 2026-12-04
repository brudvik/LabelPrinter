namespace LabelPrinter;

/// <summary>
/// Copy, cut and paste on the label (Ctrl+C, Ctrl+X, Ctrl+V while the label has the keys, and Home ›
/// Clipboard and the right-click menu): what is chosen goes on the clipboard as the app's own elements
/// (and a text also as plain text), so it can be pasted into another label or another window of the app.
/// Pasting also takes a picture (a logo or a screenshot) or plain text from another program.
/// </summary>
public sealed partial class MainForm
{
    private readonly List<ToolStripItem> _pasteCommands = [];

    /// <summary>Puts what is chosen on the clipboard; false when nothing is chosen.</summary>
    private bool CopySelected()
    {
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc).Select(i => doc.Elements[i]).ToList();
        if (chosen.Count == 0) return false;
        var data = new DataObject();
        data.SetData(ElementClipboard.Format, ElementClipboard.Write(chosen));
        var texts = chosen.OfType<TextElement>().Select(t => t.Text).Where(t => t.Length > 0).ToList();
        if (texts.Count > 0) data.SetText(string.Join(Environment.NewLine, texts).Replace("\n", Environment.NewLine));
        try { Clipboard.SetDataObject(data, copy: true); }
        catch (System.Runtime.InteropServices.ExternalException) { return false; } // another program holds the clipboard
        UpdateElementCommands();
        return true;
    }

    private void CutSelected()
    {
        if (CopySelected()) DeleteSelected();
    }

    /// <summary>Whether the clipboard holds something the label can take.</summary>
    private static bool CanPaste()
    {
        try { return Clipboard.ContainsData(ElementClipboard.Format) || Clipboard.ContainsImage() || Clipboard.ContainsText(); }
        catch (System.Runtime.InteropServices.ExternalException) { return false; }
    }

    /// <summary>Pastes the app's elements, or a picture, or a text, onto the label (on top, chosen).</summary>
    private void Paste()
    {
        try
        {
            if (Clipboard.TryGetData(ElementClipboard.Format, out string? json) && ElementClipboard.Read(json) is { } elements)
            {
                var doc = CurrentDocument() with { AutoArrange = false };
                AddMany(doc, ElementClipboard.Placed(doc.Elements, elements, LabelSizeMm));
            }
            else if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } image)
            {
                using (image)
                    InsertPicture(Convert.ToBase64String(ImageDithering.ForLabel(image)), dither: ImageDithering.LooksLikePhoto(image));
            }
            else if (Clipboard.ContainsText() && Clipboard.GetText().Trim() is { Length: > 0 } text)
            {
                InsertElement(new TextElement { Text = LabelDocument.NormalizeText(text) },
                    new SizeF(LabelSizeMm.Width * 0.6f, LabelSizeMm.Height * 0.3f));
            }
            _preview.Focus();
        }
        catch (System.Runtime.InteropServices.ExternalException) { } // another program holds the clipboard
    }

    /// <summary>
    /// Adds <paramref name="added"/> on top of the label and chooses them; the cards then edit the last of
    /// them of its kind (or the one at <paramref name="primary"/> among them). One undo step.
    /// </summary>
    private void AddMany(LabelDocument doc, IReadOnlyList<LabelElement> added, int primary = -1)
    {
        if (added.Count == 0) return;
        var after = doc with { AutoArrange = false, Elements = new ElementList([.. doc.Elements, .. added]) };
        int first = doc.Elements.Count;
        int main = first + (primary >= 0 && primary < added.Count ? primary : added.Count - 1);
        _selected = [];
        _arrangement = after;
        var key = KeyOf(after, main);
        _editing = EditingFor(key.Kind, key.Nth);
        RefillCards(after);
        SelectMany(after, Enumerable.Range(first, added.Count), main);
        UpdateArrangeCommands();
        UpdatePreview();
        UpdateTitle();
    }

    /// <summary>Cut, Copy and Paste for a menu or the ribbon (each call makes new items).</summary>
    private (ToolStripItem Cut, ToolStripItem Copy, ToolStripItem Paste) ClipboardItems(bool menu)
    {
        ToolStripItem Make(string text, IconGlyph icon, string keys, Action click)
        {
            ToolStripItem item = menu
                ? new ToolStripMenuItem(text, _icons.Glyph(icon)) { ShortcutKeyDisplayString = keys }
                // Icons only on the ribbon, as the Element group's: room for "From list" beside Print.
                : SmallButton($"{text} ({keys})", icon, click);
            if (menu) item.Click += (_, _) => click();
            return item;
        }
        var cut = Make(Strings.Cut, Icons.Cut, "Ctrl+X", CutSelected);
        var copy = Make(Strings.CopyCommand, Icons.Copy, "Ctrl+C", () => CopySelected());
        var paste = menu ? Make(Strings.Paste, Icons.Paste, "Ctrl+V", Paste) : BigButton(Strings.Paste, Icons.Paste, Paste, $"{Strings.Paste} (Ctrl+V)");
        if (!menu) cut.Text = Strings.Cut;
        if (!menu) copy.Text = Strings.CopyCommand;
        _elementCommands.AddRange([cut, copy]);
        _pasteCommands.Add(paste);
        return (cut, copy, paste);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    private const int WmClipboardUpdate = 0x031D;

    /// <summary>Windows tells the window whenever the clipboard changes, so Paste is enabled just when it can work.</summary>
    private void WireClipboard()
    {
        if (IsHandleCreated) AddClipboardFormatListener(Handle);
        HandleCreated += (_, _) => AddClipboardFormatListener(Handle);
        UpdatePasteCommands();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmClipboardUpdate) UpdatePasteCommands();
        base.WndProc(ref m);
    }

    /// <summary>Paste is offered only when the clipboard holds something the label can take.</summary>
    private void UpdatePasteCommands()
    {
        bool can = CanPaste();
        foreach (var c in _pasteCommands) c.Enabled = can;
    }
}
