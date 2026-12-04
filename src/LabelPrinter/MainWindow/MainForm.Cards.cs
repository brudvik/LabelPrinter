namespace LabelPrinter;

/// <summary>
/// The text column: the cards for text, code, picture and list, laid out in a column that scrolls when the
/// window is too low, and which cards are open. The code card's own controls are here too (the picture and
/// list cards have files of their own).
/// </summary>
public sealed partial class MainForm
{
    /// <summary>An entry in the code type list. <paramref name="Wifi"/>: a QR code filled in as a Wi-Fi form.</summary>
    private sealed record CodeChoice(CodeType Type, string Name, bool Wifi = false)
    {
        public override string ToString() => Name;
    }

    // The code section under the text: kind of code, what it holds, and what is wrong with it if anything.
    private readonly SearchDropDown _codeType = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };
    private readonly TextBox _codeData = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 0, 2) };
    private readonly Label _codeProblem = new() { AutoSize = true, Visible = false, Margin = new Padding(0, 4, 0, 0) };
    private string? _codeProblemText;             // why the code is not on the label, if it is not
    private TextBox _insertTarget;                // where the Variables menu inserts: the text, or the code field
    private FieldFrame? _codeFrame;               // the code field's frame: hidden while the Wi-Fi form shows

    // The text column's cards. Code, picture and list fold away when not in use (see UpdateCards).
    private Card? _textCard, _codeCard, _pictureCard, _dataCard;

    /// <summary>
    /// The code section at the bottom of the text column:
    /// a "Code" header, the kind of code, a field for what it holds, and a message when it cannot be drawn.
    /// </summary>
    private Control BuildCodeSection()
    {
        _codeCard = new Card(Strings.CodeHeader, Icons.QrCode, _icons, collapsible: true);
        var section = _codeCard.Body;
        _codeType.Items.AddRange([
            new CodeChoice(CodeType.None, Strings.CodeNone),
            new CodeChoice(CodeType.QrCode, Strings.CodeQr),
            new CodeChoice(CodeType.QrCode, Strings.CodeWifi, Wifi: true),
            new CodeChoice(CodeType.Code128, Strings.CodeCode128),
            new CodeChoice(CodeType.Ean13, Strings.CodeEan13),
        ]);
        _codeType.SelectedIndex = 0;
        _codeType.Font = Font;
        _codeType.Height = _codeType.FittingHeight;
        _codeType.Margin = new Padding(0, Px(2), 0, Px(8));
        new ToolTip().SetToolTip(_codeType, Strings.CodeTypeTip);
        section.Controls.Add(_codeType);
        _codeFrame = new FieldFrame(_codeData) { Dock = DockStyle.Fill };
        section.Controls.Add(_codeFrame);
        section.Controls.Add(BuildWifiPanel());
        // Orange-red that reads on both light and dark backgrounds.
        _codeProblem.ForeColor = Theme.IsDark ? Color.FromArgb(255, 160, 100) : Color.FromArgb(190, 60, 0);
        _codeProblem.Margin = new Padding(0, Px(6), 0, 0);
        section.Controls.Add(_codeProblem);
        section.Resize += (_, _) => _codeProblem.MaximumSize = new Size(Math.Max(50, section.ClientSize.Width), 0);
        return _codeCard;
    }

    /// <summary>
    /// Says in each card's header what it holds (shown while the card is closed). With <paramref name="reset"/>
    /// (a label was opened or started) the cards in use open and the others close, so the text gets the room.
    /// </summary>
    private void UpdateCards(bool reset = false)
    {
        if (_textCard is null || _codeCard is null || _pictureCard is null || _dataCard is null) return; // still being built
        bool code = SelectedCodeType != CodeType.None, picture = _picture is not null, list = _dataFile is not null;
        string? codeName = (_codeType.SelectedItem as CodeChoice)?.Name;
        string codeText = IsWifiChoice ? WifiCode.Parse(_codeData.Text)?.Name ?? "" : _codeData.Text;
        // With more than one of a kind on the label, the card says which one it edits ("2 of 3").
        string? Which<T>(int n) where T : LabelElement =>
            _arrangement.Elements.OfType<T>().Count() is var count and > 1 ? string.Format(Strings.CardNth, n + 1, count) : null;
        _textCard.Badge = Which<TextElement>(_editing.Text);
        _codeCard.Badge = Which<CodeElement>(_editing.Code);
        _pictureCard.Badge = Which<PictureElement>(_editing.Picture);
        _codeCard.Summary = !code ? Strings.CardNone
            : string.IsNullOrWhiteSpace(codeText) ? codeName
            : $"{codeName} · {codeText}";
        _pictureCard.Summary = _picture is null ? Strings.CardNone : string.Format(Strings.PictureInfo, _picture.Width, _picture.Height);
        _dataCard.Summary = (_dataFile, _data) switch
        {
            (null, _) => Strings.CardNone,
            (_, null) => Path.GetFileName(_dataFile),
            (_, LabelData d) => string.Format(Strings.DataSummary, Path.GetFileName(_dataFile), d.Rows.Count),
        };
        if (reset)
        {
            _codeCard.Expanded = code;
            _pictureCard.Expanded = picture;
            _dataCard.Expanded = list;
        }
    }

    private CodeType SelectedCodeType => (_codeType.SelectedItem as CodeChoice)?.Type ?? CodeType.None;

    /// <summary>The data field is only usable with a code type, and hints at what that type takes.</summary>
    private void UpdateCodeField()
    {
        _codeData.Enabled = SelectedCodeType != CodeType.None;
        _codeData.PlaceholderText = SelectedCodeType switch
        {
            CodeType.QrCode => Strings.CodeDataQr,
            CodeType.Code128 => Strings.CodeDataCode128,
            CodeType.Ean13 => Strings.CodeDataEan13,
            _ => "",
        };
        UpdateWifiForm();
    }

    /// <summary>
    /// The text column: the text card fills it, the code, picture and list cards stack below, with even gaps
    /// on the window's surface colour.
    /// </summary>
    private void BuildBody()
    {
        var textCard = _textCard = new Card(Strings.TextHeader, Icons.TextSection, _icons, collapsible: false, fill: true)
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty,
        };
        _text.BackColor = Theme.Card; // dark mode gives text boxes their own shade; keep the card one colour
        _text.ForeColor = Theme.Text;
        _text.PlaceholderText = Strings.TextPlaceholder;
        _text.Margin = new Padding(0, Px(2), 0, 0);
        textCard.Body.Controls.Add(_text);

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
            BackColor = Theme.Surface, Margin = Padding.Empty, Padding = Padding.Empty,
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var card in new[] { BuildCodeSection(), BuildPictureSection(), BuildShapeSection(), BuildDataSection() })
        {
            card.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            card.Margin = new Padding(0, Px(8), 0, 0);
            stack.Controls.Add(card);
        }

        _split.BackColor = Theme.Surface; // the splitter between the column and the preview
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel1MinSize = Px(220);

        // The cards sit in an inner column. It is as tall as the panel, but never shorter than the open cards
        // plus room for three lines of text: when the panel is shorter than that (a small window, large text)
        // the panel scrolls rather than squeezing the text away. The column is sized here, not docked:
        // a docked child makes a scrolling panel's area grow with it.
        // Its top is level with the tops of the label tabs, its left edge with the ribbon's (Ribbon.Gap).
        var column = new Panel { BackColor = Theme.Surface, Padding = new Padding(Px(Ribbon.SideGap), Px(DocumentTabs.TopGap), Px(4), Px(12)) };
        // Docking order: the filling text card first, then the stack at the bottom.
        column.Controls.Add(textCard);
        column.Controls.Add(stack);
        // The cards scroll in the upper part of the column; the layers panel below is always in view,
        // with a bar between them to give either more room (see MainForm.Layers.cs).
        // It scrolls with the app's own bar (rounded, as the rest), so the column is moved here, not by AutoScroll.
        var cardsPane = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        var cardsBar = new ModernScrollBar { Dock = DockStyle.Right, Visible = false };
        cardsPane.Controls.Add(column);
        cardsPane.Controls.Add(cardsBar);
        cardsBar.ValueChanged += (_, _) => column.Top = -cardsBar.Value;
        // The wheel over the cards scrolls them, whichever control has focus.
        WheelScroll.Register(cardsPane, cardsBar.Wheel);
        _showInCards = c =>
        {
            var at = cardsPane.PointToClient(c.Parent!.PointToScreen(c.Location));
            if (at.Y < 0) cardsBar.Value += at.Y - Px(8);
            else if (at.Y + c.Height > cardsPane.ClientSize.Height)
                cardsBar.Value += Math.Min(at.Y, at.Y + c.Height - cardsPane.ClientSize.Height + Px(8));
        };
        // A field reached with Tab below or above the part in view is scrolled to, as AutoScroll did.
        void FollowFocus(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c.CanSelect || c is TextBoxBase) c.Enter += (_, _) => _showInCards(c);
                FollowFocus(c);
            }
        }
        FollowFocus(column);
        _split.Panel1.Controls.Add(cardsPane);
        _split.Panel1.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = Px(6), BackColor = Theme.Surface, MinSize = Px(80) });
        _split.Panel1.Controls.Add(BuildLayersPanel());
        bool sizing = false;
        void SizeColumn()
        {
            if (sizing) return;
            sizing = true;
            int textMin = Px(48) + 3 * _text.Font.Height + Px(24);
            int needed = column.Padding.Vertical + textMin + stack.Height;
            var panel = cardsPane;
            int view = panel.ClientSize.Height;
            int height = Math.Max(view, needed);
            // The panel's width less the bar when the column is taller than the panel.
            bool scroll = height > view && view > 0;
            cardsBar.Visible = scroll;
            cardsBar.Maximum = height - 1;
            cardsBar.LargeChange = Math.Max(1, view);
            cardsBar.SmallChange = Px(16);
            int width = panel.ClientSize.Width - (scroll ? cardsBar.Width : 0);
            column.Bounds = new Rectangle(0, -cardsBar.Value, Math.Max(0, width), height);
            sizing = false;
        }
        cardsPane.Resize += (_, _) => SizeColumn();
        stack.SizeChanged += (_, _) => SizeColumn();
        SizeColumn();
        BuildPreview();
        BuildDocumentTabs();
    }

    /// <summary>Scrolls the card column so a control in it is in view (set when the column is built).</summary>
    private Action<Control> _showInCards = _ => { };
}
