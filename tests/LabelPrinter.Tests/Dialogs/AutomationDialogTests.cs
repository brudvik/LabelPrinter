namespace LabelPrinter.Tests;

/// <summary>
/// The settings for jobs: running beside the clock and starting at sign-in do nothing while no way in is on,
/// so they are greyed until the folder or the web address is turned on, and a start at sign-in is never
/// asked for with nothing to take.
/// </summary>
public sealed class AutomationDialogTests
{
    private static List<CheckBox> Boxes(Control root) =>
        [.. root.Controls.Cast<Control>().SelectMany(c => c is CheckBox box ? [box] : Boxes(c))];

    [Fact]
    public void Running_beside_the_clock_is_greyed_until_a_way_in_is_on() => UiThread.Run(() =>
    {
        using var dialog = new AutomationDialog(new AutomationSettings { StartWithWindows = true });
        var boxes = Boxes(dialog);
        var inbox = boxes.Single(b => b.Text == Strings.AutoInboxOn);
        var http = boxes.Single(b => b.Text == Strings.AutoHttpOn);
        var tray = boxes.Single(b => b.Text == Strings.AutoTray);
        var startup = boxes.Single(b => b.Text == Strings.AutoStartup);

        Assert.False(tray.Enabled);
        Assert.False(startup.Enabled);
        Assert.False(dialog.Result.StartWithWindows);

        http.Checked = true;
        Assert.True(tray.Enabled);
        Assert.True(startup.Enabled);
        Assert.True(dialog.Result.StartWithWindows);

        http.Checked = false;
        inbox.Checked = true;
        Assert.True(tray.Enabled);
    });

    [Fact]
    public void Settings_say_whether_the_app_takes_jobs_without_saving_it()
    {
        Assert.False(new AutomationSettings().TakesJobs);
        Assert.True(new AutomationSettings { InboxEnabled = true }.TakesJobs);
        Assert.DoesNotContain("TakesJobs", System.Text.Json.JsonSerializer.Serialize(new AutomationSettings()));
    }
}
