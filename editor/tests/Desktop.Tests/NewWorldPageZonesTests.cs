using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TerrainEditor.Editing;
using ValheimGen;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The New world page's choice to generate the zones round the start: off at first, only for the game's own rules; the
/// world made holds them, laid out as the game would, and can be edited at once.
/// </summary>
[Collection("World files")]
public sealed class NewWorldPageZonesTests : WorldsFolder
{
    /// <summary>A test's own folder for its worlds.</summary>
    public NewWorldPageZonesTests() : base("vwe-newzones-")
    {
    }

    [AvaloniaFact]
    public void TheChoiceIsOffAtFirstAndOnlyForTheGamesOwnRules()
    {
        using var page = new NewWorldPage([], previewSize: 16, rules: WorldRules.Vanilla);
        Assert.Equal(0, page.Radius);
        Assert.False(page.ZonesRadius.IsEnabled);
        page.ZonesBox.IsChecked = true;
        Assert.True(page.ZonesRadius.IsEnabled);
        Assert.Equal(5, page.Radius);
        Assert.True(((Control)page.ZonesBox.Parent!).IsVisible);
        using var mod = new NewWorldPage([], previewSize: 16, rules: new WorldRules { DataInstalled = true });
        mod.ZonesBox.IsChecked = true;
        Assert.Equal(0, mod.Radius);
        Assert.False(((Control)mod.ZonesBox.Parent!).IsVisible);
    }

    [AvaloniaFact]
    public async Task TheWorldIsMadeWithItsZones()
    {
        Fixtures.UseLocations();
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        var told = new List<string>();
        try
        {
            w.Show();
            w.Tell = text => { told.Add(text); return Task.CompletedTask; };
            string folder = Path.Combine(Dir, "Grown");
            Assert.Null(await w.CreateWorld(folder, "Grown", "GbXfypqU3G", WorldRules.Vanilla, radius: 1));
            Assert.Contains("with 9 zone(s) generated", told[0]);
            Assert.Equal(9, w.World!.World.Zones!.Generated.Count);
            Assert.True(w.World.World.Zones.LocationsGenerated);
            Assert.Null(w.World.GenerateProblem());
            // Its ground can be saved at once.
            var raised = new ZoneEdit(1, 1);
            raised.Modified[5] = true;
            raised.Level[5] = 1f;
            w.World.Edits.Put(raised);
            Assert.Empty(w.World.UnsavedZones());
            Assert.True(w.World.Save().Done);
        }
        finally
        {
            await w.LeaveWorld();
            w.CloseWithoutAsking();
        }
    }
}
