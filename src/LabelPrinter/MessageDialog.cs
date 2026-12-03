using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;

namespace LabelPrinter;

public enum DialogKind { Information, Question, Warning, Error }

/// <summary>
/// The app's own message box. Unlike Windows' MessageBox it follows the light or dark appearance,
/// and its buttons say what they do ("Save", "Don't save") instead of Yes and No.
/// Ctrl+C copies the message, as in Windows' own.
/// </summary>
public sealed class MessageDialog : AppDialog
{
    private readonly string _copyText;
    private readonly DialogKind _kind;

    private MessageDialog(string text, string caption, DialogKind kind, (string Text, DialogResult Result)[] buttons)
        : base(caption)
    {
        _kind = kind;
        _copyText = caption + Environment.NewLine + Environment.NewLine + text;

        var layout = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1,
            Margin = Padding.Empty, BackColor = SystemColors.Window,
        };
        int iconSize = S(32);
        layout.Controls.Add(new PictureBox
        {
            Size = new Size(iconSize, iconSize), Image = DrawIcon(kind, iconSize), Margin = new Padding(0, 0, S(16), 0),
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Text = text, AutoSize = true, MaximumSize = new Size(S(420), 0), UseMnemonic = false,
            Margin = new Padding(0, S(6), 0, 0), ForeColor = SystemColors.WindowText,
        }, 1, 0);
        SetContent(layout);

        foreach (var (label, result) in buttons)
            AddButton(label, result);
    }

    /// <summary>Shows a message. Without buttons it gets a single OK.</summary>
    public static DialogResult Show(IWin32Window? owner, string text, string caption, DialogKind kind,
        params (string Text, DialogResult Result)[] buttons)
    {
        using var dialog = new MessageDialog(text, caption, kind,
            buttons.Length > 0 ? buttons : [(Strings.Ok, DialogResult.OK)]);
        return dialog.ShowDialog(owner);
    }

    public static void Info(IWin32Window? owner, string text, string caption) =>
        Show(owner, text, caption, DialogKind.Information);

    public static void Warning(IWin32Window? owner, string text, string caption) =>
        Show(owner, text, caption, DialogKind.Warning);

    public static void Error(IWin32Window? owner, string text, string caption) =>
        Show(owner, text, caption, DialogKind.Error);

    /// <summary>A choice between doing something and not. True when the first button was chosen.</summary>
    public static bool Confirm(IWin32Window? owner, string text, string caption, string yes, string no,
        DialogKind kind = DialogKind.Question) =>
        Show(owner, text, caption, kind, (yes, DialogResult.Yes), (no, DialogResult.No)) == DialogResult.Yes;

    /// <summary>"Save changes to …?": Yes = save, No = don't save, Cancel = go back.</summary>
    public static DialogResult AskSave(IWin32Window? owner, string documentName) =>
        Show(owner, string.Format(Strings.SaveChangesText, documentName), Strings.AppTitle, DialogKind.Question,
            (Strings.SaveButton, DialogResult.Yes), (Strings.DontSave, DialogResult.No), (Strings.Cancel, DialogResult.Cancel));

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = AcceptButton as Control;
        (_kind switch
        {
            DialogKind.Warning => SystemSounds.Exclamation,
            DialogKind.Error => SystemSounds.Hand,
            DialogKind.Information => SystemSounds.Asterisk,
            _ => null,
        })?.Play();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C)
        {
            Clipboard.SetText(_copyText);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <summary>A round badge (i, ?, ×) or a warning triangle, drawn so it is sharp at any scaling.</summary>
    private static Bitmap DrawIcon(DialogKind kind, int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float pad = size * 0.04f;
        var box = new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad);

        string mark;
        Color markColor;
        if (kind == DialogKind.Warning)
        {
            using var amber = new SolidBrush(Color.FromArgb(247, 185, 0));
            using var path = new GraphicsPath();
            path.AddPolygon([new PointF(size / 2f, box.Top + size * 0.02f), new PointF(box.Right, box.Bottom - size * 0.04f),
                new PointF(box.Left, box.Bottom - size * 0.04f)]);
            g.FillPath(amber, path);
            mark = "!";
            markColor = Color.Black;
            box.Offset(0, size * 0.1f);
        }
        else
        {
            var fill = kind == DialogKind.Error ? Color.FromArgb(196, 43, 28) : Color.FromArgb(0, 103, 192);
            using var brush = new SolidBrush(fill);
            g.FillEllipse(brush, box);
            mark = kind switch { DialogKind.Error => "✕", DialogKind.Question => "?", _ => "i" };
            markColor = Color.White;
        }

        using var font = new Font("Segoe UI", size * (kind == DialogKind.Error ? 0.42f : 0.55f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var markBrush = new SolidBrush(markColor);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(mark, font, markBrush, box, fmt);
        return bmp;
    }
}
