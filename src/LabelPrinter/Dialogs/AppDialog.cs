namespace LabelPrinter;

/// <summary>
/// The frame every dialog in the app shares: content on top, a band with the buttons at the bottom
/// (primary button first, Cancel last). Follows the app's light or dark appearance, in the Windows 11 style:
/// the content on the card colour, the button band on the window surface, the first button in the accent
/// colour. Text grows with Windows' text size setting; the dialog sizes itself to it.
/// </summary>
public class AppDialog : Form
{
    private readonly TableLayoutPanel _frame;
    private readonly FlowLayoutPanel _footer;
    private readonly List<Button> _buttons = [];

    protected AppDialog(string caption)
    {
        Text = caption;
        Font = Theme.UiFont();
        BackColor = Theme.Card;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        KeyPreview = true;

        _frame = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2,
            Margin = Padding.Empty, Padding = Padding.Empty, MinimumSize = new Size(S(320), 0),
        };
        _frame.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // Right to left: the button added last ends up leftmost, so AddButton puts each one at the far end.
        _footer = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty,
            Padding = new Padding(S(16), S(16), S(16), S(16)), BackColor = Theme.Surface,
        };
        _frame.Controls.Add(_footer, 0, 1);
        Controls.Add(_frame);
    }

    /// <summary>Pixels for the screen this dialog is on, given pixels at 100 % scaling.</summary>
    protected int S(int pixels) => LogicalToDeviceUnits(pixels);

    /// <summary>Puts the dialog's content in the upper area.</summary>
    protected void SetContent(Control content)
    {
        var body = new Panel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty,
            Padding = new Padding(S(24), S(22), S(24), S(22)),
        };
        content.Location = new Point(body.Padding.Left, body.Padding.Top);
        body.Controls.Add(content);
        _frame.Controls.Add(body, 0, 0);
    }

    /// <summary>
    /// Makes the dialog a window of its own, laid out as the main window: <paramref name="content"/> fills it
    /// edge to edge (its own toolbar at the top, status bar at the bottom), with no button band. It can be
    /// resized and maximised, and starts at <paramref name="size"/> (pixels at 100 %).
    /// </summary>
    protected void SetWindowContent(Control content, Size size)
    {
        AutoSize = false;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        Controls.Remove(_frame); // no button band: the content has its own commands
        content.Dock = DockStyle.Fill;
        Controls.Add(content);
        ClientSize = new Size(S(size.Width), S(size.Height));
        MinimumSize = new Size(S(640), S(400));
    }

    /// <summary>
    /// Adds a button, left to right. The first is the default (Enter) and drawn in the accent colour; one
    /// returning Cancel answers Esc, otherwise a lone button or the last one does.
    /// </summary>
    protected Button AddButton(string text, DialogResult result)
    {
        var b = new ModernButton
        {
            Text = text, DialogResult = result, Accent = _buttons.Count == 0,
            // Even margins on both sides: a right-to-left row mirrors margins, so one-sided ones land wrong.
            MinimumSize = new Size(S(96), 0), Margin = new Padding(S(4), 0, S(4), 0),
        };
        _footer.Controls.Add(b);
        _footer.Controls.SetChildIndex(b, 0);
        _buttons.Add(b);

        AcceptButton = _buttons[0];
        CancelButton = _buttons.FirstOrDefault(x => x.DialogResult == DialogResult.Cancel) ?? _buttons[^1];
        return b;
    }

    /// <summary>The frame: a title bar in the content's colour, dark in dark mode.</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowStyling.StyleFrame(this, Theme.Card);
    }

    protected override void OnLoad(EventArgs e)
    {
        if (Owner is null) StartPosition = FormStartPosition.CenterScreen;
        else if (!Modal && StartPosition == FormStartPosition.CenterParent)
        {
            // Windows only centres on the parent for ShowDialog; a window left open beside it (Show) is
            // placed by hand, over the middle of its owner and inside the screen the owner is on.
            var owner = Owner.Bounds;
            var area = Screen.FromControl(Owner).WorkingArea;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(
                Math.Clamp(owner.Left + (owner.Width - Width) / 2, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(owner.Top + (owner.Height - Height) / 2, area.Top, Math.Max(area.Top, area.Bottom - Height)));
        }
        base.OnLoad(e);
    }
}
