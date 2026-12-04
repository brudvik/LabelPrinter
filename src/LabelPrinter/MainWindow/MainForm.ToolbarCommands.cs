namespace LabelPrinter;

/// <summary>
/// Commands that live both on a toolbar and in a menu and must stay in step: a switch that is on or off
/// (<see cref="Toggle"/>) and a set where exactly one is chosen (<see cref="Choice"/>).
/// </summary>
public sealed partial class MainForm
{
    /// <summary>
    /// Shows <paramref name="image"/> on <paramref name="button"/> with its toolbar's layout held meanwhile:
    /// WinForms lays the toolbar out while the image is half set, measuring the button too small, and a ribbon
    /// group sized to that moved the button down and wrapped its last command out of sight.
    /// </summary>
    private static void SwapImage(ToolStripButton button, Image image)
    {
        if (button.Image == image) return;
        var owner = button.Owner;
        owner?.SuspendLayout();
        button.Image = image;
        owner?.ResumeLayout(true);
    }

    /// <summary>
    /// A toolbar button and a menu item that switch the same thing on and off. The button shows the icon's
    /// outline when off and the filled icon in the accent colour when on, so the state reads at a glance.
    /// </summary>
    private sealed class Toggle
    {
        private bool _syncing;
        private readonly Image _off, _on;
        public ToolStripButton Button { get; }
        public ToolStripMenuItem MenuItem { get; }
        public event Action? Changed;

        public Toggle(string text, Icons icons, IconGlyph glyph, Keys shortcut = Keys.None)
        {
            _off = icons.Glyph(glyph);
            _on = icons.Glyph(glyph, Theme.Accent, filled: true);
            string tip = shortcut == Keys.None ? text : $"{text} ({new KeysConverter().ConvertToString(shortcut)})";
            Button = new ToolStripButton(text, _off) { DisplayStyle = ToolStripItemDisplayStyle.Image, CheckOnClick = true, ToolTipText = tip };
            MenuItem = new ToolStripMenuItem(text, _off) { CheckOnClick = true, ShortcutKeys = shortcut };
            Button.CheckedChanged += (_, _) => Set(Button.Checked);
            MenuItem.CheckedChanged += (_, _) => Set(MenuItem.Checked);
        }

        public bool Checked { get => Button.Checked; set => Set(value); }

        private void Set(bool value)
        {
            if (_syncing) return;
            _syncing = true;
            Button.Checked = value;
            SwapImage(Button, value ? _on : _off);
            MenuItem.Checked = value;
            _syncing = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Buttons and menu items where exactly one is chosen (e.g. left / centre / right). The chosen button shows
    /// its filled icon in the accent colour, like a toggle that is on.
    /// </summary>
    private sealed class Choice
    {
        private readonly ToolStripButton[] _buttons;
        private readonly ToolStripMenuItem[] _items;
        private readonly Image[] _off, _on;
        public int Selected { get; private set; }
        public event Action? Changed;

        public Choice(string[] names, Icons icons, IconGlyph[] glyphs)
        {
            _off = glyphs.Select(g => (Image)icons.Glyph(g)).ToArray();
            _on = glyphs.Select(g => (Image)icons.Glyph(g, Theme.Accent, filled: true)).ToArray();
            _buttons = names.Select((n, i) => new ToolStripButton(n, _off[i]) { DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = n }).ToArray();
            _items = names.Select((n, i) => new ToolStripMenuItem(n, _off[i])).ToArray();
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                _buttons[i].Click += (_, _) => Select(index);
                _items[i].Click += (_, _) => Select(index);
            }
        }

        public IEnumerable<ToolStripItem> Buttons => _buttons;
        public ToolStripItem[] MenuItems => _items;

        public void Select(int index, bool notify = true)
        {
            Selected = Math.Clamp(index, 0, _buttons.Length - 1);
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i].Checked = _items[i].Checked = i == Selected;
                SwapImage(_buttons[i], i == Selected ? _on[i] : _off[i]);
            }
            if (notify) Changed?.Invoke();
        }
    }
}
