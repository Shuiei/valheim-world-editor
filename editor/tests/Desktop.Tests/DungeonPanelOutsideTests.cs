using System.Numerics;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Dungeon panel opening a dungeon by its place, which has none anywhere else, and Outside: the camera over the dungeon
/// on the ground, roofs shown, and nothing with no dungeon open.
/// </summary>
[Collection("World files")]
public class DungeonPanelOutsideTests
{
    [AvaloniaFact]
    public void ADungeonIsOpenedByItsPlaceAndSeenFromOutside()
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            int cave = StableHash.Of("DG_Cave");
            var at = new Vector3(10, 5100, 10);
            var scene = WorldScene.Load(dir, 0, 0, 1);
            var w = TestWindows.Editing(scene.Session!);
            var p = w.DungeonPanel;
            var before = w.View.WorldCamera;
            p.Outside();
            Assert.Equal(before, w.View.WorldCamera);
            Assert.False(p.Select(at));

            byte[] blank = ZdoBuilder.Blank(cave, Terrain.PrefabCatalog.Get(cave)!.Flags, at, Vector3.Zero, 0f);
            var entrance = new Dungeons.Placed(StableHash.Of("cave_new_entrance02"), at, Quaternion.Identity);
            scene.Session!.Commit("Dungeon", null, [], [(new NewObject(0, cave, at, Vector3.Zero, 0, null, false, Dungeons.WithRooms(blank, [entrance])), false)]);
            w.Tools.ChooseMode(ToolMode.Dungeon);
            Dispatcher.UIThread.RunJobs();
            Assert.False(p.Select(at + new Vector3(5, 0, 0)));
            Assert.True(p.Select(at));
            Assert.Equal(at, w.View.Dungeon.Dungeon!.Thing.Position);
            p.Inside();
            Assert.NotNull(w.View.CutY);
            p.Outside();
            Assert.Null(w.View.CutY);
            var (_, _, distance, over) = w.View.WorldCamera!.Value;
            Assert.Equal((10f, 10f), (MathF.Round(over.X, 2), MathF.Round(over.Z, 2)));
            Assert.Equal(40, distance, 3);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true);
        }
    }
}
