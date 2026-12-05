namespace LabelPrinter.Tests;

/// <summary>
/// Updating in a copy that was not installed (as the tests and debug builds are): it knows it is not installed,
/// never looks on GitHub, has nothing waiting, and closing does nothing. Also the command that opens .label files.
/// </summary>
public sealed class AppUpdaterTests
{
    [Fact]
    public void A_copy_that_was_not_installed_says_so()
    {
        Assert.False(AppUpdater.IsInstalled);
        Assert.Null(AppUpdater.ReadyVersion);
    }

    [Fact]
    public async Task Checking_in_a_copy_that_was_not_installed_answers_without_looking()
    {
        var result = await AppUpdater.CheckAndDownloadAsync();
        Assert.Equal(UpdateState.NotInstalled, result.State);
    }

    [Fact]
    public void Closing_without_a_downloaded_update_does_nothing()
    {
        AppUpdater.ApplyOnExit(restart: true); // must neither throw nor start anything
    }

    [Fact]
    public void Updates_come_from_the_projects_GitHub_releases()
    {
        Assert.Equal("https://github.com/brudvik/LabelPrinter", AppUpdater.RepositoryUrl);
    }

    [Fact]
    public void A_label_file_opens_in_the_app_with_its_path_quoted()
    {
        Assert.Equal("\"C:\\Users\\a b\\LabelPrinter\\current\\LabelPrinter.exe\" \"%1\"",
            FileAssociation.OpenCommand(@"C:\Users\a b\LabelPrinter\current\LabelPrinter.exe"));
    }
}
