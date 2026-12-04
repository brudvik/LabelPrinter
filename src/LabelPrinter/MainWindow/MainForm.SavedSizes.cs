using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// The part of the main window that keeps label sizes of the user's own: a custom width and height saved
/// under a name ("Glass 35 × 25") shows in the size list after the sizes sold for the printer, on every
/// printer wide enough for it, until it is removed again.
/// </summary>
public sealed partial class MainForm
{
    private ToolStripButton? _saveSizeButton, _removeSizeButton;

    /// <summary>"Save size…" beside the custom width and height, and "Remove" beside a saved size.</summary>
    private ToolStripItem[] BuildSavedSizeButtons()
    {
        _saveSizeButton = new ToolStripButton(Strings.SizeSave, _icons.Glyph(Icons.Save), (_, _) => SaveSize())
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, ToolTipText = Strings.SizeSaveTip,
        };
        _removeSizeButton = new ToolStripButton(Strings.SizeRemove, _icons.Glyph(Icons.Delete), (_, _) => RemoveSize())
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = Strings.SizeRemoveTip, Visible = false,
        };
        return [_saveSizeButton, _removeSizeButton];
    }

    /// <summary>The saved sizes that fit <paramref name="model"/>'s head, for the size list.</summary>
    private IEnumerable<SizeChoice> SavedSizeChoices(PrinterModel model) =>
        _settings.LabelSizes.Where(s => s.WidthMm <= model.HeadWidthMm + 0.05f)
            .Select(s => new SizeChoice(s.Name, s.WidthMm, s.HeightMm, Saved: true));

    /// <summary>Asks for a name and saves the custom width and height under it, then chooses it.</summary>
    private void SaveSize()
    {
        float w = (float)_widthMm.Value, h = (float)_heightMm.Value;
        string suggestion = string.Format(CultureInfo.CurrentCulture, "{0:0.#} × {1:0.#} mm", w, h);
        string? Problem(string name) =>
            name.Length == 0 ? Strings.SizeNameEmpty
            : _size.Items.Cast<SizeChoice>().Any(c => !c.IsCustom && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase))
                || _settings.LabelSizes.Any(s => string.Equals(s.Name, name, StringComparison.CurrentCultureIgnoreCase))
                ? Strings.SizeNameTaken : null;
        string name;
        using (var prompt = new TextPromptDialog(Strings.SizeSaveTitle, Strings.SizeSavePrompt, Strings.SizeSaveHint,
                   Strings.SizeSave.TrimEnd('…', '.'), suggestion, Problem))
        {
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            name = prompt.Value;
        }
        _settings.LabelSizes.Add(new SavedLabelSize(name, w, h));
        _settings.Save();
        ReloadSizes(name);
        _messageLabel.Text = string.Format(Strings.SizeSaved, name);
    }

    /// <summary>Takes the chosen saved size out of the list; the label keeps its measurements as a custom size.</summary>
    private void RemoveSize()
    {
        if (_size.SelectedItem is not SizeChoice { Saved: true } chosen) return;
        _settings.LabelSizes.RemoveAll(s => s.Name == chosen.Name);
        _settings.Save();
        ReloadSizes(null);
        _messageLabel.Text = string.Format(Strings.SizeRemoved, chosen.Name);
    }

    /// <summary>Builds the size list again and chooses <paramref name="name"/>, or "Custom" when null.</summary>
    private void ReloadSizes(string? name)
    {
        bool wasLoading = _loading;
        _loading = true;
        try
        {
            LoadSizes(CurrentModel);
            _size.SelectedItem = _size.Items.Cast<SizeChoice>().FirstOrDefault(c => c.Name == name && !c.IsCustom) ?? CustomSizeChoice;
        }
        finally { _loading = wasLoading; }
        ApplySizeChoice();
        UpdateTitle();
    }
}
