using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>
/// Office's key tips for the ribbon: press and let go of Alt (or hold Alt and press a letter) and a letter
/// shows on each tab and on File; press one to open that tab (or the File menu), and the commands on it get
/// letters of their own; press one to run it. Esc goes back a step, a click or another window ends it.
/// Everything on the ribbon can be reached from the keyboard without remembering shortcuts.
/// </summary>
public sealed class KeyTips : IMessageFilter
{
    private const int WmKeyDown = 0x100, WmSysKeyDown = 0x104, WmSysKeyUp = 0x105;
    private const int WmLButtonDown = 0x201, WmRButtonDown = 0x204, WmNcLButtonDown = 0xA1, WmMouseWheel = 0x20A;

    private readonly Form _owner;
    private readonly Ribbon _ribbon;
    private readonly TipOverlay _overlay = new();
    private Dictionary<char, ToolStripItem> _tips = [];
    private bool _altAlone;

    /// <summary>The level shown: 0 none, 1 the tabs, 2 the shown tab's commands.</summary>
    public int Level { get; private set; }

    public KeyTips(Form owner, Ribbon ribbon)
    {
        _owner = owner;
        _ribbon = ribbon;
        Application.AddMessageFilter(this);
        owner.Deactivate += (_, _) => End();
        owner.Move += (_, _) => End();
        owner.Resize += (_, _) => End();
        owner.FormClosed += (_, _) => { Application.RemoveMessageFilter(this); _overlay.Dispose(); };
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (Form.ActiveForm != _owner) return false;
        int msg = m.Msg;
        if (msg is WmLButtonDown or WmRButtonDown or WmNcLButtonDown or WmMouseWheel)
        {
            End();
            return false;
        }
        if (msg is not (WmKeyDown or WmSysKeyDown or WmSysKeyUp)) return false;
        var key = (Keys)(int)m.WParam & Keys.KeyCode;
        bool repeat = ((long)m.LParam & (1L << 30)) != 0;

        if (key == Keys.Menu)
        {
            // Alt pressed and let go with nothing between: show the tabs' tips, or hide them again.
            if (msg == WmSysKeyDown) { if (!repeat) _altAlone = true; return Level > 0; }
            if (msg == WmSysKeyUp && _altAlone)
            {
                _altAlone = false;
                if (Level > 0) End(); else Show(1);
                return true;
            }
            return false;
        }
        _altAlone = false;
        if (msg == WmSysKeyUp) return false;

        if (Level == 0)
        {
            // Alt held with a tab's letter (Alt+H) goes straight to that tab's commands.
            if (msg != WmSysKeyDown || Control.ModifierKeys != Keys.Alt || ToChar(key) is not char c) return false;
            Show(1);
            if (Press(c)) return true;
            End();
            return false;
        }
        if (key == Keys.Escape)
        {
            if (Level == 2) Show(1); else End();
            return true;
        }
        if (ToChar(key) is char typed) Press(typed);
        return true; // while tips show, keys are theirs
    }

    /// <summary>Runs what letter <paramref name="c"/> stands for; false when it stands for nothing.</summary>
    private bool Press(char c)
    {
        if (!_tips.TryGetValue(c, out var item)) return false;
        if (Level == 1)
        {
            if (item.DropDown() is { } menu) { End(); menu.ShowDropDown(); menu.DropDown.Items.OfType<ToolStripItem>().FirstOrDefault(i => i.Available && i.Enabled)?.Select(); return true; }
            item.PerformClick(); // opens the tab
            Show(2);
            return true;
        }
        End();
        switch (item)
        {
            case ToolStripControlHost host: host.Control.Focus(); break;
            case ToolStripDropDownItem drop: drop.ShowDropDown(); drop.DropDown.Items.OfType<ToolStripItem>().FirstOrDefault(i => i.Available && i.Enabled)?.Select(); break;
            default: item.PerformClick(); break;
        }
        return true;
    }

    /// <summary>Shows the tips of the tabs (1) or of the shown tab's commands (2).</summary>
    public void Show(int level)
    {
        Level = level;
        var items = level == 1
            ? _ribbon.Tabs.Items.Cast<ToolStripItem>().Where(i => i.Available)
            : _ribbon.ShownCommands.Where(i => i.Available && i.Enabled && i is not (ToolStripLabel or ToolStripSeparator));
        _tips = Assign(items.ToList());
        var area = _ribbon.RectangleToScreen(_ribbon.ClientRectangle);
        area.Inflate(0, _ribbon.LogicalToDeviceUnits(8));
        _overlay.ShowTips(_owner, area, _ribbon.Font, [.. _tips.Select(t => (t.Key, Anchor(t.Value)))]);
    }

    /// <summary>Hides the tips.</summary>
    public void End()
    {
        if (Level == 0) return;
        Level = 0;
        _tips = [];
        _overlay.Hide();
    }

    /// <summary>
    /// Where an item's tip goes on screen (its middle): just under a tab; on a command's bottom edge, as in
    /// Office, so the name above it stays readable.
    /// </summary>
    private static Point Anchor(ToolStripItem item)
    {
        var r = item.Owner!.RectangleToScreen(item.Bounds);
        return new Point(r.X + r.Width / 2, r.Bottom + item.Owner.LogicalToDeviceUnits(item.Owner is MenuStrip ? 6 : 2));
    }

    /// <summary>
    /// A letter for each item: the first letter of a word of its name if free, else another letter of it,
    /// else any free letter or digit. Only A–Z and 0–9, which every keyboard has.
    /// </summary>
    public static Dictionary<char, ToolStripItem> Assign(IReadOnlyList<ToolStripItem> items)
    {
        var tips = new Dictionary<char, ToolStripItem>();
        const string spare = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        foreach (var item in items)
        {
            string name = (string.IsNullOrWhiteSpace(item.Text) ? item.ToolTipText : item.Text)?.Replace("&", "").ToUpperInvariant() ?? "";
            var initials = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]);
            var c = initials.Concat(name).Concat(spare).FirstOrDefault(ch => spare.Contains(ch) && !tips.ContainsKey(ch));
            if (c != default) tips[c] = item;
        }
        return tips;
    }

    private static char? ToChar(Keys key) => key switch
    {
        >= Keys.A and <= Keys.Z => (char)('A' + (key - Keys.A)),
        >= Keys.D0 and <= Keys.D9 => (char)('0' + (key - Keys.D0)),
        >= Keys.NumPad0 and <= Keys.NumPad9 => (char)('0' + (key - Keys.NumPad0)),
        _ => null,
    };

    /// <summary>
    /// A borderless window over the ribbon that shows the tips and lets everything else through (its back
    /// colour is see-through), never taking the keys from the main window.
    /// </summary>
    private sealed class TipOverlay : Form
    {
        private static readonly Color SeeThrough = Color.FromArgb(255, 0, 255);
        private (char Tip, Point At)[] _tips = [];
        private Font? _font;

        public TipOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = TransparencyKey = SeeThrough;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80 | 0x20; // no activate, tool window, clicks go through
                return p;
            }
        }

        public void ShowTips(Form owner, Rectangle area, Font font, (char, Point)[] tips)
        {
            _tips = tips;
            _font = font;
            Bounds = area;
            if (!Visible) Show(owner);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(SeeThrough);
            if (_font is null) return;
            using var font = new Font(_font.FontFamily, _font.Size * 0.85f, FontStyle.Bold);
            using var back = new SolidBrush(Theme.Text);
            using var edge = new Pen(Theme.Surface);
            foreach (var (tip, at) in _tips)
            {
                var size = TextRenderer.MeasureText(tip.ToString(), font, Size.Empty, TextFormatFlags.NoPadding);
                int w = Math.Max(size.Width + LogicalToDeviceUnits(8), size.Height + LogicalToDeviceUnits(2)), h = size.Height + LogicalToDeviceUnits(2);
                var local = PointToClient(at);
                var box = new Rectangle(local.X - w / 2, local.Y - h / 2, w, h);
                g.FillRectangle(back, box);
                g.DrawRectangle(edge, box);
                TextRenderer.DrawText(g, tip.ToString(), font, box, Theme.Surface,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}

/// <summary>Small helpers for <see cref="KeyTips"/>.</summary>
internal static class KeyTipItems
{
    /// <summary>The item as a menu with items (File), or null.</summary>
    public static ToolStripDropDownItem? DropDown(this ToolStripItem item) =>
        item is ToolStripDropDownItem { HasDropDownItems: true } d && item.Tag is not RibbonTab ? d : null;
}
