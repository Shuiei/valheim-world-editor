using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

using Group = TerrainEditor.App.DungeonContents.Group;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The dungeon found at a place (DungeonSites): from its entrance and from inside, of the game's rooms, of building
/// pieces, without rooms (a troll cave) and on the ground (a sealed tower); one the game has not made yet; and the
/// entrance a ray meets.
/// </summary>
[Collection("World files")]
public class DungeonSitesTests
{
    [Fact]
    public void TheDungeonOfAnEntranceIsReadWithAllThatIsInIt()
    {
        var (s, at) = MadeCrypt.Flat();
        var site = DungeonSites.At(s.Scene, at)!;
        Assert.Equal("Burial Chambers", site.Name.English);
        Assert.Equal(at, site.Entrance);
        Assert.True(Vector3.Distance(at + MadeCrypt.Arrival, site.Arrival) < 0.01f, site.Arrival.ToString());
        Assert.True(Vector3.Distance(Vector3.UnitZ, site.Facing) < 0.01f, site.Facing.ToString());
        Assert.Equal((3, null), (site.Rooms, site.Problem));
        Assert.Equal(2, site.Layout.Floors.Count);
        Assert.Equal(0, site.ArrivalLevel);
        Assert.Equal(at.Y + 4996, site.FloorOf(0), 0.01f);
        Assert.Equal(at.Y + 5008, site.FloorOf(1), 0.01f);
        // A level that is not there: where a player arrives.
        Assert.Equal(site.Arrival.Y, site.FloorOf(7));
        Assert.Equal(at + new Vector3(0, MadeCrypt.Floor, 19), Assert.Single(site.Doors));
        Assert.Equal([(Group.Chest, 2), (Group.Loot, 1), (Group.Ore, 2), (Group.Spawner, 1)], site.Found.GroupBy(f => f.Group).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));
        Assert.All(site.Things, i => Assert.True(s.Scene.Things[i].Position.Y > 3000), throwIfEmpty: true);
        // From inside it, the same.
        Assert.Equal(site.Things, DungeonSites.At(s.Scene, site.Arrival)!.Things);
        // Another zone has none.
        Assert.Null(DungeonSites.At(s.Scene, at + new Vector3(64, 0, 64)));
    }

    [Fact]
    public void WhatIsDeletedIsNotListed()
    {
        var (s, at) = MadeCrypt.Flat();
        var chest = DungeonSites.At(s.Scene, at)!.Found.First(f => f.Items != null);
        s.Delete([chest.Index]);
        Assert.Single(DungeonSites.At(s.Scene, at)!.Found, f => f.Group == Group.Chest);
    }

    [Fact]
    public void OneTheGameHasNotMadeYetSaysSo()
    {
        var s = TestScenes.Flat();
        Vector3 bare = new(0, 30, 0), begun = new(64, 30, 0);
        s.Commit("Entrances", null, [], [MadeCrypt.Location("Crypt2", bare), MadeCrypt.Location("Crypt2", begun), MadeCrypt.Object("DG_ForestCrypt", begun + new Vector3(0, 5000, -1))]);
        foreach (var at in new[] { bare, begun })
        {
            var site = DungeonSites.At(s.Scene, at)!;
            Assert.Equal("The game has not laid this dungeon out yet (nobody has been near it).", site.Problem?.English);
            Assert.Equal("Burial Chambers", site.Name.English);
            Assert.Empty(site.Layout.Floors);
            Assert.Empty(site.Found);
        }
    }

    [Fact]
    public void ADungeonOfPiecesIsLaidOutByItsFloorsAndEnteredByItsPortal()
    {
        var s = TestScenes.Flat();
        s.Commit("Pieces", null, [],
        [
            MadeCrypt.Object("wood_floor", new(0, 5000, 0), piece: true), MadeCrypt.Object("wood_floor", new(2, 5000, 0), piece: true),
            MadeCrypt.Object("wood_floor", new(0, 5006, 0), piece: true), MadeCrypt.Object("wood_wall_half", new(0, 5006.5f, 0), piece: true),
            // Nothing stands on it: the roof.
            MadeCrypt.Object("wood_floor", new(0, 5012, 0), piece: true),
            // It faces east.
            MadeCrypt.Object("portal_wood", new(2, 5000, 0), turn: new Vector3(0, 90, 0), piece: true),
        ]);
        var site = DungeonSites.At(s.Scene, new Vector3(5, 5001, 5))!;
        Assert.Equal("Dungeon of building pieces", site.Name.English);
        Assert.Equal((null, null, null), (site.Entrance, site.Rooms, site.Problem));
        // The levels are the floors' tops, 10 cm over their places.
        Assert.Equal([5000.1f, 5006.1f], site.Layout.Floors.Select(f => MathF.Round(f, 1)));
        Assert.Equal(3, site.Layout.Areas.Count);
        Assert.True(Vector3.Distance(new Vector3(3.5f, 5000, 0), site.Arrival) < 0.01f, site.Arrival.ToString());
        Assert.True(Vector3.Distance(Vector3.UnitX, site.Facing) < 0.01f, site.Facing.ToString());
    }

    [Fact]
    public void WithNoWayInKnownOneStartsInTheMiddle()
    {
        var s = TestScenes.Flat();
        // Walls only: they show how it is laid out, then.
        s.Commit("Pieces", null, [], [MadeCrypt.Object("wood_wall_half", new(0, 5000, 0), piece: true), MadeCrypt.Object("wood_wall_half", new(4, 5000, 2), piece: true)]);
        var site = DungeonSites.At(s.Scene, new Vector3(0, 5000, 0))!;
        Assert.Equal((new Vector3(2, 5000, 1), Vector3.UnitZ), (site.Arrival, site.Facing));
        Assert.Equal(2, site.Layout.Areas.Count);
    }

    [Fact]
    public void WithoutItsEntranceItIsEnteredAtItsFirstRoom()
    {
        var s = TestScenes.Flat();
        var at = new Vector3(0, 30, 0);
        var dungeon = at + new Vector3(0, 5000, -1);
        s.Commit("Rooms", null, [], [MadeCrypt.Object("DG_ForestCrypt", dungeon, MadeObjects.Dungeon("DG_ForestCrypt", dungeon, MadeCrypt.Rooms(at)))]);
        var site = DungeonSites.At(s.Scene, dungeon)!;
        Assert.Null(site.Entrance);
        Assert.Equal((dungeon + Vector3.UnitZ, Vector3.UnitZ), (site.Arrival, site.Facing));
    }

    [Fact]
    public void ASealedTowerIsWhatStandsInItsRoomsOnTheGround()
    {
        var s = TestScenes.Flat();
        Vector3 tower = new(0, 40, 0);
        var room = new Dungeons.Placed(StableHash.Of("forestcrypt_Corridor1"), tower, Quaternion.Identity);
        s.Commit("Tower", null, [],
        [
            MadeCrypt.Object("DG_Hildir_PlainsFortress", tower, MadeObjects.Dungeon("DG_Hildir_PlainsFortress", tower, [room])),
            MadeCrypt.Object("TreasureChest_forestcrypt", tower + new Vector3(1, -1, 3)),
            // Beside it, in the same zone.
            MadeCrypt.Object("TreasureChest_forestcrypt", tower + new Vector3(8, -1, 3)),
        ]);
        var site = DungeonSites.At(s.Scene, tower)!;
        Assert.Equal("Sealed Tower (Hildir)", site.Name.English);
        Assert.Equal(tower + new Vector3(1, -1, 3), Assert.Single(site.Found).Position);
    }

    [Fact]
    public void ACaveWithoutRoomsIsWhatIsNearerItsEntranceThanAnyOther()
    {
        try
        {
            LocationPrefabs.Use("""{"dungeons":{},"rooms":{},"locations":{"TrollCave02":{"clearArea":0,"randomDamage":0,"interior":1,"contents":[],"spawns":[],"picks":[],"nodes":[-1]}}}""");
            var s = TestScenes.Flat();
            Vector3 cave = new(20, 30, 0), other = new(70, 30, 0);
            s.Commit("Caves", null, [],
            [
                MadeCrypt.Location("TrollCave02", cave), MadeCrypt.Location("TrollCave02", other),
                // Over the zone's edge, and still this cave's.
                MadeCrypt.Object("Pickable_Mushroom_yellow", new(40, 5030, 0)),
                MadeCrypt.Object("Pickable_Mushroom_yellow", new(60, 5030, 0)),
            ]);
            var site = DungeonSites.At(s.Scene, cave)!;
            Assert.Equal("Troll Cave", site.Name.English);
            Assert.Equal((null, null), (site.Rooms, site.Problem));
            Assert.Empty(site.Layout.Areas);
            Assert.Equal(new Vector3(40, 5030, 0), Assert.Single(site.Found).Position);
        }
        finally
        {
            LocationPrefabs.Use(File.ReadAllText(Path.Combine(Fixtures.Root, "dungeon-rooms.json")));
        }
    }

    [Fact]
    public void AnEntranceIsMetByItsWallsAndByItsOpenDoorway()
    {
        var (s, at) = MadeCrypt.Flat();
        var models = MadeCrypt.Models();
        LocationParts.Shown? Meets(ModelStore? m, Vector3 from, float reach = 100) => DungeonSites.EntranceAt(s.Scene, m, at + from, Vector3.UnitZ, reach);
        // The wall, 8 m ahead.
        Assert.Equal(MadeCrypt.Entrance, Meets(models, new(-5, 1, -10))?.Location);
        var entrance = Assert.Single(DungeonSites.Entrances(s.Scene));
        Assert.Equal(8f, RoomSurfaces.Hit(entrance, models, at + new Vector3(-5, 1, -10), Vector3.UnitZ)!.Value, 3);
        // Not as far as that, beside it, and with its model unknown.
        Assert.Null(Meets(models, new(-5, 1, -10), reach: 7));
        Assert.Null(Meets(models, new(-10, 1, -10)));
        Assert.Null(Meets(null, new(-5, 1, -10)));
        // Through the open doorway, where nothing is drawn; not from behind it.
        Assert.Equal(MadeCrypt.Entrance, Meets(null, new(0, 1, -10))?.Location);
        Assert.Null(Meets(null, new(0, 1, 10)));
    }
}
