namespace LabelPrinter.Tests;

/// <summary>The settings kept between starts: the user's own label sizes and each printer's model survive a restart.</summary>
public class AppSettingsTests
{
    [Fact]
    public void Saved_sizes_and_printer_models_come_back_after_a_restart()
    {
        string dir = Path.Combine(Path.GetTempPath(), "lp-settings-" + Guid.NewGuid().ToString("N"));
        string? before = Environment.GetEnvironmentVariable("LABELPRINTER_SETTINGS_DIR");
        Environment.SetEnvironmentVariable("LABELPRINTER_SETTINGS_DIR", dir);
        try
        {
            var settings = new AppSettings();
            settings.LabelSizes.Add(new SavedLabelSize("Syltetøy 35", 35, 25));
            settings.PrinterModels["Brother QL"] = "driver";
            settings.Save();

            var loaded = AppSettings.Load();
            Assert.Equal([new SavedLabelSize("Syltetøy 35", 35, 25)], loaded.LabelSizes);
            Assert.Equal("driver", loaded.PrinterModels["Brother QL"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LABELPRINTER_SETTINGS_DIR", before);
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
