using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public partial class MainWindow
{
    /// <summary>The Export 3D model window, while it is open (tests wait for it).</summary>
    internal Task Exporting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Export 3D model: the building on the plot, as the 3D view shows it now, written for Blender or a 3D printer. Said
    /// instead when there is nothing on the plot, or no Valheim to take the models from.
    /// </summary>
    internal async Task ExportBuilding()
    {
        if (!InWorkshop)
        {
            return;
        }
        View.SelectTool.Commit();
        var shown = View.ShownNow();
        if (shown is not { Objects.Count: > 0 })
        {
            await Tell(Lang.T(shown == null ? "export.error.noGame" : shown.Hidden > 0 ? "export.error.allHidden" : "export.error.nothing"));
            return;
        }
        string name = _workshopName ?? Lang.T("workshop.defaultName");
        Exporting = ExportDialog.Show(this, name, cancel => BuildingReader.Read(shown, name, cancel), Prefs);
        await Exporting;
    }
}
