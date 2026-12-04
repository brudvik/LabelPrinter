namespace LabelPrinter;

/// <summary>
/// Asks for a short text, such as a template's name: a prompt, a field, a hint under it, and the reason the
/// text cannot be used (if it cannot), shown as the user types. The OK button waits until the text is usable.
/// </summary>
public sealed class TextPromptDialog : AppDialog
{
    private readonly TextBox _box = new();
    private readonly Label _problem = new() { AutoSize = true, ForeColor = Theme.Critical, Margin = Padding.Empty };
    private readonly Func<string, string?> _check;
    private readonly Button _ok;

    /// <summary>What was typed, trimmed.</summary>
    public string Value => _box.Text.Trim();

    /// <param name="check">Why a text cannot be used, or null if it can.</param>
    public TextPromptDialog(string caption, string prompt, string hint, string okText, string initial, Func<string, string?> check)
        : base(caption)
    {
        _check = check;
        int width = (int)(S(380) * Theme.TextScale);
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(new Label { Text = prompt, AutoSize = true, Margin = new Padding(0, 0, 0, S(6)) });
        _box.Text = initial;
        layout.Controls.Add(new FieldFrame(_box) { Width = width, Margin = new Padding(0, 0, 0, S(6)) });
        layout.Controls.Add(new Label
        {
            Text = hint, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 0, 0, S(4)),
        });
        _problem.MaximumSize = new Size(width, 0);
        layout.Controls.Add(_problem);
        SetContent(layout);

        _ok = AddButton(okText, DialogResult.OK);
        AddButton(Strings.Cancel, DialogResult.Cancel);
        _box.TextChanged += (_, _) => CheckText(showProblem: true);
        CheckText(showProblem: false); // an empty start is not an error yet, only not ready
    }

    private void CheckText(bool showProblem)
    {
        string? problem = _check(_box.Text);
        _ok.Enabled = problem is null;
        _problem.Text = showProblem ? problem ?? "" : "";
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = _box;
        _box.SelectAll();
    }
}
