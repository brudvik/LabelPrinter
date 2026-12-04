namespace LabelPrinter.Tests;

/// <summary>
/// A window left open beside the main window (shown with Show, as the job list is) opens over the middle of
/// its owner, as one shown with ShowDialog does; Windows does not do this for Show on its own.
/// </summary>
public sealed class AppDialogPlacementTests
{
    private sealed class Probe : AppDialog
    {
        public Probe() : base("Test") => SetContent(new Panel { Size = new Size(300, 200) });
    }

    [Fact]
    public void A_modeless_dialog_opens_centred_on_its_owner() => UiThread.Run(() =>
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        using var owner = new Form
        {
            StartPosition = FormStartPosition.Manual, ShowInTaskbar = false,
            Bounds = new Rectangle(area.Left + 50, area.Top + 40, Math.Min(1100, area.Width - 100), Math.Min(800, area.Height - 80)),
        };
        owner.Show();
        using var dialog = new Probe();
        dialog.Show(owner);
        var centre = new Point(owner.Left + owner.Width / 2, owner.Top + owner.Height / 2);
        var mine = new Point(dialog.Left + dialog.Width / 2, dialog.Top + dialog.Height / 2);
        Assert.InRange(mine.X, centre.X - 2, centre.X + 2);
        Assert.InRange(mine.Y, centre.Y - 2, centre.Y + 2);
        dialog.Close();
        owner.Close();
    });
}
