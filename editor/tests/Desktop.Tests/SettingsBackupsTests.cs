using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SettingsDialogRun;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Settings window's World backups section: on with two copies at first, a number that is not one refused, and the
/// choice saved and taken by the next save. It saves to the tests' settings file, so it runs alone.
/// </summary>
[Collection("DataDir")]
public class SettingsBackupsTests
{
    [AvaloniaFact]
    public async Task TheCopiesKeptAreChosenAndSaved()
    {
        using var t = new Temp();
        int before = SaveBackups.Kept;
        try
        {
            var settings = new AppSettings();
            var owner = Owner();
            var shown = SettingsDialog.Show(owner, settings);
            var d = TestWindows.Shown(owner);
            var kept = Named(d, "BackupsKept");
            Assert.True(Switch(d).IsChecked);
            Assert.Equal("2", kept.Text);
            foreach (string bad in new[] { "0", "-1", "100", "two", "" })
            {
                kept.Text = bad;
                Click(Buttons(d, "Save").Single());
                Assert.Contains(Lang.T("settings.badBackupsKept"), Texts(d));
            }
            Assert.Equal(2, settings.BackupsKept);
            kept.Text = " 5 ";
            Click(Buttons(d, "Save").Single());
            Assert.True(await shown);
            Assert.Equal((true, 5), (AppSettings.Load().BackupBeforeSave, AppSettings.Load().BackupsKept));
            Assert.Equal(5, SaveBackups.Kept);
            // Turned off: the number is greyed out, and none is made.
            shown = SettingsDialog.Show(owner, settings);
            d = TestWindows.Shown(owner);
            Switch(d).IsChecked = false;
            Assert.False(Named(d, "BackupsKept").IsEnabled);
            Click(Buttons(d, "Save").Single());
            Assert.True(await shown);
            Assert.False(AppSettings.Load().BackupBeforeSave);
            Assert.Equal(0, SaveBackups.Kept);
        }
        finally
        {
            SaveBackups.Kept = before;
        }
    }

    /// <summary>The switch that turns the copies on.</summary>
    private static CheckBox Switch(Window d) => d.GetLogicalDescendants().OfType<CheckBox>().Single(b => b.Name == "BackupBeforeSave");
}
