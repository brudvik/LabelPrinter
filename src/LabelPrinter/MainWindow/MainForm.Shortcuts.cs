namespace LabelPrinter;

/// <summary>
/// Keyboard shortcuts for the ribbon's commands. A ribbon page that is not shown cannot take keys itself,
/// so the window keeps one table of keys and the command each runs, and handles them before the focused
/// field sees the key (so Ctrl+Z undoes the whole label, not only the text box's last edit). Menu items
/// keep showing their keys; the table runs them.
/// </summary>
public sealed partial class MainForm
{
    private readonly Dictionary<Keys, ToolStripItem> _shortcuts = [];

    /// <summary>Runs <paramref name="item"/> (as a click) when <paramref name="keys"/> are pressed.</summary>
    private void Shortcut(Keys keys, ToolStripItem item) => _shortcuts[keys] = item;

    /// <summary>
    /// Takes the shortcut keys of every menu item in <paramref name="strips"/> (and the menus they open)
    /// into the table. The item still shows its keys, but no longer handles them itself, so none runs twice.
    /// </summary>
    private void TakeShortcuts(IEnumerable<ToolStrip> strips)
    {
        void Walk(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (item is ToolStripMenuItem { ShortcutKeys: not Keys.None } m)
                {
                    m.ShortcutKeyDisplayString ??= new KeysConverter().ConvertToString(m.ShortcutKeys);
                    Shortcut(m.ShortcutKeys, m);
                    m.ShortcutKeys = Keys.None;
                }
                if (item is ToolStripDropDownItem d) Walk(d.DropDownItems);
            }
        }
        foreach (var strip in strips) Walk(strip.Items);
    }

    /// <summary>Every toolbar inside <paramref name="parent"/>, however deep.</summary>
    private static IEnumerable<ToolStrip> StripsIn(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is ToolStrip strip) yield return strip;
            foreach (var inner in StripsIn(c)) yield return inner;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is (Keys.Control | Keys.Tab) or (Keys.Control | Keys.Shift | Keys.Tab))
        {
            StepSlot(keyData.HasFlag(Keys.Shift) ? -1 : 1); // the next or previous label tab
            return true;
        }
        if (_shortcuts.TryGetValue(keyData, out var item) && item.Enabled)
        {
            item.PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
