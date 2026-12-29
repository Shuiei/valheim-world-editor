using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Terrain;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Place panel with no world open, which takes any kind, and with one, which takes only what the world can make and the
/// Build tool does not put down; and its elevation, typed, emptied or shown.
/// </summary>
[Collection("World files")]
public class PlacePanelNoWorldTests
{
    private const string Unknown = "vwe_no_such_kind";

    [AvaloniaFact]
    public void AnyKindGoesUntilAWorldSaysWhichItCanMake()
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            var scene = WorldScene.Load(dir, 0, 0, 1);
            WorldScene? open = null;
            var input = new PlaceInput(new GlView(), new PlaceTool { Scene = () => scene });
            var p = new PlacePanel(input, () => open, PrefabCatalog.NameOf, new PlaceMemory { Favourites = ["Beech1", Unknown] });
            var chosen = input.Tool.Chosen;
            chosen.Clear();
            Click(p.FavAllButton);
            Assert.Equal(["Beech1", Unknown], chosen);
            p.Choose("woodwall", add: false);
            Assert.Equal(["woodwall"], chosen);

            open = scene;
            p.Choose("Beech1", add: false);
            p.Choose("woodwall", add: false);
            Assert.Equal(["Beech1"], chosen);
            chosen.Clear();
            Click(p.FavAllButton);
            Assert.Equal(["Beech1"], chosen);

            // Picked in the view: a piece is the Build tool's, and a kind nobody knows cannot be placed.
            Click(p.PickButton);
            var said = new List<string>();
            p.Message += m => said.Add(m.English);
            var pick = input.PickOnce!;
            pick("woodwall", false);
            pick(Unknown, false);
            Assert.Equal([Said.Of("place.msg.usesBuild", "woodwall").English, Said.Of("select.msg.cannotPlace", Unknown).English], said);
            Assert.Equal(["Beech1"], chosen);
            input.PickOnce = null;
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true);
        }
    }

    [AvaloniaFact]
    public void TheElevationTypedIsTheToolsAndAnEmptyBoxIsNone()
    {
        var tool = new PlaceTool();
        var p = new PlacePanel(new PlaceInput(new GlView(), tool), () => null, PrefabCatalog.NameOf, new PlaceMemory());
        p.ElevBox.Value = 2.5m;
        Assert.Equal(2.5f, tool.Elev);
        p.ElevBox.Value = null;
        Assert.Equal(0, tool.Elev);
        // Shown from the tool: the box follows it.
        tool.Elev = 4;
        p.Fill();
        Assert.Equal(4m, p.ElevBox.Value);
        Assert.Equal(4, tool.Elev);
    }
}
