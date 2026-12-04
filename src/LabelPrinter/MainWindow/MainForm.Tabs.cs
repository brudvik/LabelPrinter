namespace LabelPrinter;

/// <summary>
/// Several labels open at once, in tabs over the canvas. The window shows one label at a time; the others
/// wait in their tab with everything that belongs to them (file, undo history, what was chosen), so
/// switching back finds a label as it was left. Elements copy and paste between tabs through the clipboard.
/// The open tabs are kept when the app closes and opened again at the next start.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>A label in a tab, with what belongs to it while another tab is shown.</summary>
    private sealed class DocumentSlot
    {
        public LabelDocument Document { get; set; } = new();
        public string? File { get; set; }
        public LabelDocument? Saved { get; set; }
        public LabelDocument? TemplateStart { get; set; }
        public UndoHistory<LabelDocument>? History { get; set; }
        public List<(Type Kind, int Nth)> Selected { get; set; } = [];
        public EditTargets Editing { get; set; }

        /// <summary>"Don't save" was chosen for it when the app closed: keep the file's version.</summary>
        public bool Discard { get; set; }
    }

    private readonly List<DocumentSlot> _slots = [new()];
    private int _activeSlot;
    private readonly DocumentTabs _documentTabs = new();

    private void BuildDocumentTabs()
    {
        _documentTabs.Font = Font;
        _documentTabs.BackColor = Theme.Surface;
        _split.Panel2.Controls.Add(_documentTabs);
        _documentTabs.TabClicked += SwitchToSlot;
        _documentTabs.CloseClicked += i => CloseSlot(i);
        _documentTabs.AddClicked += NewLabel;
    }

    /// <summary>Keeps what the window shows in the shown tab's slot (before showing another, or saving).</summary>
    private void StashActive()
    {
        var s = _slots[_activeSlot];
        s.Document = CurrentDocument();
        s.File = _currentFile;
        s.Saved = _savedDocument;
        s.TemplateStart = _templateStart;
        s.History = _history;
        s.Selected = [.. _selected];
        s.Editing = _editing;
    }

    /// <summary>Shows the label of tab <paramref name="index"/> in the window, as it was left.</summary>
    private void ShowSlot(int index)
    {
        EndTextInPlace();
        _activeSlot = index;
        var s = _slots[index];
        _currentFile = s.File;
        _savedDocument = s.Saved;
        _templateStart = s.TemplateStart;
        _editing = s.Editing;
        _selected = [];
        _history = s.History; // before the label is shown, so showing it records nothing in another tab's history
        ApplyDocument(s.Document, s.File);
        if (_history is null) ResetUndo();
        else UpdateUndoCommands();
        UpdateCards(reset: true); // the cards this label uses open, the rest close, as when it was opened
        _selected = [.. s.Selected.Where(k => IndexOf(_arrangement, k) >= 0)];
        UpdateElementCommands();
        UpdatePreview();
        UpdateTitle();
    }

    private void SwitchToSlot(int index)
    {
        if (index == _activeSlot || index < 0 || index >= _slots.Count) return;
        StashActive();
        ShowSlot(index);
    }

    /// <summary>
    /// Makes room for another label: the shown tab if nothing in it would be lost (a sample or an untouched
    /// template), otherwise a new tab (with the same label size, which the new label then replaces).
    /// </summary>
    private void MakeRoomForLabel()
    {
        if (_currentFile is null && !HasUnsavedWork) return;
        StashActive();
        // An empty label of the same size, with the empty text the cards type into.
        _slots.Add(new DocumentSlot { Document = (CurrentDocument() with { Elements = new ElementList([]) }).WithMain(new TextElement { Text = "" }, null, null) });
        ShowSlot(_slots.Count - 1);
    }

    /// <summary>The tab that has <paramref name="path"/> open, or -1.</summary>
    private int SlotWithFile(string path)
    {
        StashActive();
        return _slots.FindIndex(s => s.File is not null && string.Equals(Path.GetFullPath(s.File), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Closes tab <paramref name="index"/>, first offering to save it. False if the user cancelled.</summary>
    private bool CloseSlot(int index)
    {
        if (index < 0 || index >= _slots.Count) return false;
        SwitchToSlot(index);
        if (!ConfirmDiscard()) return false;
        _slots.RemoveAt(index);
        if (_slots.Count == 0)
            _slots.Add(new DocumentSlot { Document = (CurrentDocument() with { Elements = new ElementList([]) }).WithMain(new TextElement { Text = Strings.SampleText }, null, null) });
        ShowSlot(Math.Min(index, _slots.Count - 1));
        return true;
    }

    private void CloseActiveSlot() => CloseSlot(_activeSlot);

    /// <summary>Ctrl+Tab and Ctrl+Shift+Tab: the next or the previous tab, round.</summary>
    private void StepSlot(int by) => SwitchToSlot(((_activeSlot + by) % _slots.Count + _slots.Count) % _slots.Count);

    /// <summary>
    /// Before the app closes: asks about each open file with unsaved changes (a label that is not a file is
    /// kept with the tabs). False if the user cancelled.
    /// </summary>
    private bool ConfirmCloseAll()
    {
        StashActive();
        for (int i = 0; i < _slots.Count; i++)
        {
            var s = _slots[i];
            if (s.File is null || s.Saved == s.Document) continue;
            SwitchToSlot(i);
            if (!IsModified) continue;
            var answer = MessageDialog.AskSave(this, DocumentName);
            if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !Save())) return false;
            _slots[i].Discard = answer == DialogResult.No;
        }
        StashActive();
        return true;
    }

    /// <summary>The name on a tab: the file's name, or the label's first line of text, or "Untitled".</summary>
    private static string SlotTitle(DocumentSlot s)
    {
        if (s.File is not null) return Path.GetFileNameWithoutExtension(s.File);
        string first = s.Document.Elements.OfType<TextElement>().Select(t => t.Text.Split('\n')[0].Trim()).FirstOrDefault(t => t.Length > 0) ?? "";
        return first.Length == 0 ? Strings.Untitled : first.Length > 28 ? first[..28] + "…" : first;
    }

    /// <summary>The name on the shown tab.</summary>
    private string ShownTitle => SlotTitle(new DocumentSlot { Document = CurrentDocument(), File = _currentFile });

    /// <summary>The tab row as the tabs are now; the shown tab from the window itself.</summary>
    private void UpdateDocumentTabs()
    {
        var tabs = _slots.Select((s, i) =>
        {
            if (i != _activeSlot) return new DocumentTabs.Tab(SlotTitle(s), s.File is not null && s.Saved != s.Document, s.File);
            var live = new DocumentSlot { Document = _loading ? _arrangement : CurrentDocument(), File = _currentFile };
            return new DocumentTabs.Tab(SlotTitle(live), IsModified, _currentFile);
        }).ToList();
        _documentTabs.SetTabs(tabs, _activeSlot);
    }

    /// <summary>The open tabs, for the settings file (the shown one also as the session, for older versions).</summary>
    private void SaveTabs(AppSettings s)
    {
        StashActive();
        s.Tabs = [.. _slots.Select(t => new SavedTab { Document = t.Discard && t.Saved is not null ? t.Saved : t.Document, File = t.File })];
        s.ActiveTab = _activeSlot;
    }

    /// <summary>
    /// The tabs from last time, around the shown label <see cref="LoadSettings"/> has already put in the
    /// window; each other tab gets its file's saved version to tell whether it has unsaved changes.
    /// </summary>
    private void LoadTabs(AppSettings s)
    {
        if (s.Tabs is not { Count: > 1 } saved) return;
        int active = Math.Clamp(s.ActiveTab, 0, saved.Count - 1);
        _slots.Clear();
        foreach (var t in saved)
        {
            var slot = new DocumentSlot { Document = t.Document ?? new LabelDocument(), File = t.File is string f && File.Exists(f) ? f : null };
            if (slot.File is not null)
                try { slot.Saved = LabelDocument.Load(slot.File); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            _slots.Add(slot);
        }
        _activeSlot = active;
    }
}
