namespace LabelPrinter;

/// <summary>
/// The frame every dialog in the app shares: content on top, a band with the buttons at the bottom
/// (primary button first, Cancel last). Follows the app's light or dark appearance.
/// </summary>
public class AppDialog : Form
{
    private readonly TableLayoutPanel _frame;
    private readonly FlowLayoutPanel _footer;
    private readonly List<Button> _buttons = [];

    protected AppDialog(string caption)
    {
        Text = caption;
        Font = new Font("Segoe UI", 9f);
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
            Padding = new Padding(S(12), S(10), S(12), S(10)), BackColor = SystemColors.Control,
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
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = SystemColors.Window,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty,
            Padding = new Padding(S(20), S(18), S(20), S(18)),
        };
        content.Location = new Point(body.Padding.Left, body.Padding.Top);
        body.Controls.Add(content);
        _frame.Controls.Add(body, 0, 0);
    }

    /// <summary>
    /// Adds a button, left to right. The first is the default (Enter); one returning Cancel answers Esc,
    /// otherwise a lone button or the last one does.
    /// </summary>
    protected Button AddButton(string text, DialogResult result)
    {
        var b = new Button
        {
            Text = text, DialogResult = result, AutoSize = true, UseVisualStyleBackColor = true,
            MinimumSize = new Size(S(88), S(26)), Margin = new Padding(S(8), 0, 0, 0), Padding = new Padding(S(6), 0, S(6), 0),
        };
        _footer.Controls.Add(b);
        _footer.Controls.SetChildIndex(b, 0);
        _buttons.Add(b);

        AcceptButton = _buttons[0];
        CancelButton = _buttons.FirstOrDefault(x => x.DialogResult == DialogResult.Cancel) ?? _buttons[^1];
        return b;
    }

    protected override void OnLoad(EventArgs e)
    {
        if (Owner is null) StartPosition = FormStartPosition.CenterScreen;
        base.OnLoad(e);
    }
}
