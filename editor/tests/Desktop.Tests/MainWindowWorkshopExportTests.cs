using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>Export 3D model in the top bar: in the Workshop only, and told when there is nothing to export.</summary>
public class MainWindowWorkshopExportTests
{
    [AvaloniaFact]
    public async Task TheButtonShowsInTheWorkshopOnly()
    {
        using var r = new BlueprintsPanelRun();
        var w = r.W;
        Assert.False(w.ExportButton.IsVisible);
        // Not in a world.
        await w.ExportBuilding();
        Assert.Empty(w.OwnedWindows);
        await r.OpenWorkshop();
        Assert.True(w.ExportButton.IsVisible);
        await w.LeaveWorkshop();
        Assert.False(w.ExportButton.IsVisible);
        w.StartPage?.Stop();
    }

    [AvaloniaFact]
    public async Task WithoutModelsOrPiecesItIsSaid()
    {
        using var r = new BlueprintsPanelRun();
        var w = r.W;
        await r.OpenWorkshop();
        var told = new List<string>();
        w.Tell = t => { told.Add(t); return Task.CompletedTask; };
        w.View.Show(w.View.Scene!, null);
        await w.ExportBuilding();
        w.View.Show(w.View.Scene!, new ModelStore(new BoxModels()));
        await w.ExportBuilding();
        Assert.Equal([Lang.T("export.error.noGame"), Lang.T("export.error.nothing")], told);
        Assert.Empty(w.OwnedWindows);
        await w.LeaveWorkshop();
        w.StartPage?.Stop();
    }
}
