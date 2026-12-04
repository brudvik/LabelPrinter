namespace LabelPrinter;

/// <summary>
/// The template picker, shown for every new label (Ctrl+N): a search box, the groups on the left, the
/// templates as label cards on the right, and under them the chosen one's description. The blank label is
/// chosen to begin with, so Ctrl+N and Enter still give an empty label straight away.
/// The user's own templates can be deleted from here. The grid itself is in <c>TemplateDialog.Grid.cs</c>.
/// </summary>
public sealed partial class TemplateDialog : AppDialog
{
    private readonly TemplateLibrary _library;
    private readonly TextBox _search = new() { PlaceholderText = Strings.TplSearch };
    private readonly ListBox _groups = new()
    {
        DrawMode = DrawMode.OwnerDrawFixed, BorderStyle = BorderStyle.None, IntegralHeight = false,
        Dock = DockStyle.Fill, BackColor = Theme.Card, ForeColor = Theme.Text,
    };
    private readonly TemplateGrid _grid;
    private readonly Label _description = new() { AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ModernButton _delete = new() { Text = Strings.TplDelete, Visible = false, Anchor = AnchorStyles.Right };
    private IReadOnlyList<LabelTemplate> _all;
    private readonly DateTime _now = DateTime.Now;   // one moment for every thumbnail's {date}

    /// <summary>The template to start the new label from, once the dialog closed with OK.</summary>
    public LabelTemplate? Chosen => _grid.Selected;

    /// <param name="labelMm">The window's label size: built-in templates are shown (and used) at it.</param>
    public TemplateDialog(TemplateLibrary library, SizeF labelMm, Icons icons) : base(Strings.TplTitle)
    {
        _library = library;
        _all = library.All();
        float scale = DeviceDpi / 96f;
        _grid = new TemplateGrid(t => Render(t, labelMm), labelMm, scale * Theme.TextScale)
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, EmptyText = Strings.TplNoMatches,
        };
        _delete.Image = icons.Glyph(Icons.Delete);

        // Three rows: search across the top; groups and grid; the description and Delete under the grid.
        var layout = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 3, Margin = Padding.Empty, BackColor = Theme.Card,
            Size = ContentSize(),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Math.Max(S(180), TextWidth())));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var searchFrame = new FieldFrame(_search) { Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, S(12)) };
        layout.Controls.Add(searchFrame, 0, 0);
        layout.SetColumnSpan(searchFrame, 2);

        _groups.Margin = new Padding(0, 0, S(12), 0);
        _groups.ItemHeight = Font.Height + S(14);
        // "All" is the None group (only the blank label has it, and it is offered in every group anyway).
        _groups.Items.AddRange([TemplateCategory.None, TemplateCategory.Holidays, TemplateCategory.Home, TemplateCategory.Kitchen, TemplateCategory.Office,
            TemplateCategory.Storage, TemplateCategory.Shop, TemplateCategory.Mine]);
        _groups.DrawItem += DrawGroup;
        layout.Controls.Add(_groups, 0, 1);
        layout.Controls.Add(_grid, 1, 1);

        var footer = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0, S(12), 0, 0),
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _description.Height = _delete.GetPreferredSize(Size.Empty).Height;
        footer.Controls.Add(_description, 0, 0);
        footer.Controls.Add(_delete, 1, 0);
        layout.Controls.Add(footer, 1, 2);
        SetContent(layout);

        AddButton(Strings.TplUse, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);

        _search.TextChanged += (_, _) => Refill();
        _search.KeyDown += SearchKeyDown;
        _groups.SelectedIndexChanged += (_, _) => Refill();
        _grid.SelectionChanged += ShowChosen;
        _grid.Activated += () => { DialogResult = DialogResult.OK; Close(); };
        _grid.Typed += c => { _search.Focus(); _search.AppendText(c.ToString()); };
        _delete.Click += (_, _) => DeleteChosen();

        _groups.SelectedIndex = 0; // all templates, the blank label first
    }

#if DEBUG
    /// <summary>Debug snapshots: shows a group and a search, as a user would choose them.</summary>
    internal void Preset(int group, string search)
    {
        _groups.SelectedIndex = group;
        _search.Text = search;
    }
#endif

    /// <summary>The widest group name, so the column never cuts one off at larger text sizes.</summary>
    private int TextWidth() =>
        Enum.GetValues<TemplateCategory>().Select(c => TextRenderer.MeasureText(GroupName(c), Font).Width).Max() + S(40);

    private static string GroupName(TemplateCategory c) => c == TemplateCategory.None ? Strings.TplAll : LabelTemplate.CategoryName(c);

    /// <summary>Room for the content: grown with Windows' text size, but never past 90 % of the screen.</summary>
    private Size ContentSize()
    {
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        return new Size(Math.Min((int)(S(860) * Theme.TextScale), screen.Width * 9 / 10 - S(48)),
            Math.Min((int)(S(540) * Theme.TextScale), screen.Height * 9 / 10 - S(160)));
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = _grid; // arrows choose, Enter uses, typing searches
    }

    /// <summary>The chosen group, or null for all of them.</summary>
    private TemplateCategory? Group => _groups.SelectedItem is TemplateCategory c && c != TemplateCategory.None ? c : null;

    /// <summary>Shows the templates of the chosen group that match the search.</summary>
    private void Refill()
    {
        // The coming holiday's templates first (gift tags in December, Easter eggs in March …).
        var shown = TemplateLibrary.SortForSeason(TemplateLibrary.Filter(_all, Group, _search.Text), _now,
            byDate: Group == TemplateCategory.Holidays);
        _grid.EmptyText = Group == TemplateCategory.Mine && string.IsNullOrWhiteSpace(_search.Text)
            ? Strings.TplNoneMine : Strings.TplNoMatches;
        _grid.SetItems(shown);
        AcceptButtonEnabled(shown.Count > 0);
    }

    private void AcceptButtonEnabled(bool enabled)
    {
        if (AcceptButton is Control use) use.Enabled = enabled;
    }

    private void ShowChosen()
    {
        var t = _grid.Selected;
        _description.Text = t is null ? "" : $"{t.Name} – {t.Description}";
        _delete.Visible = t?.IsUser == true;
    }

    /// <summary>Down from the search box goes to the grid; Enter uses the template chosen there.</summary>
    private void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down) { _grid.Focus(); e.Handled = true; }
    }

    private void DeleteChosen()
    {
        if (_grid.Selected is not { IsUser: true } t) return;
        if (!MessageDialog.Confirm(this, string.Format(Strings.TplDeleteConfirm, t.Name), Strings.TplDelete,
                Strings.TplDelete, Strings.Cancel, DialogKind.Warning))
            return;
        try
        {
            TemplateLibrary.Delete(t);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.Error(this, ex.Message, Strings.TplDeleteFailed);
            return;
        }
        _all = _library.All();
        Refill();
    }

    /// <summary>A template drawn as it prints: built-in ones at the window's size, a user's at its own.</summary>
    private Bitmap Render(LabelTemplate t, SizeF labelMm)
    {
        var doc = t.DocumentFor("", (decimal)labelMm.Width, (decimal)labelMm.Height) ?? new LabelDocument { Text = "" };
        var content = doc.ToContent(_now);
        try
        {
            float w = t.IsUser ? (float)doc.WidthMm : labelMm.Width, h = t.IsUser ? (float)doc.HeightMm : labelMm.Height;
            return LabelRenderer.Render(w, h, content);
        }
        finally
        {
            content.Picture?.Dispose();
        }
    }

    /// <summary>A group in the list: rounded highlight with an accent bar when chosen, as Windows 11 navigation.</summary>
    private void DrawGroup(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var g = e.Graphics;
        using (var back = new SolidBrush(Theme.Card)) g.FillRectangle(back, e.Bounds);
        bool chosen = (e.State & DrawItemState.Selected) != 0;
        var r = Rectangle.Inflate(e.Bounds, 0, -S(2));
        if (chosen)
        {
            Theme.FillRounded(g, Theme.Checked, r, S(4));
            int barHeight = r.Height / 2;
            Theme.FillRounded(g, Theme.Accent, new RectangleF(r.X, r.Y + (r.Height - barHeight) / 2f, S(3), barHeight), S(2));
        }
        string text = GroupName((TemplateCategory)_groups.Items[e.Index]);
        TextRenderer.DrawText(g, text, Font, new Rectangle(r.X + S(12), r.Y, r.Width - S(12), r.Height), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
