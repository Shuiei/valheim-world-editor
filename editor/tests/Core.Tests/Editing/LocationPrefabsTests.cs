using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The game's location prefabs as the dungeon scan describes them (editor/tests/fixtures/dungeon-rooms.json: the start temple
/// and a crypt's entrance), and what the game makes of one when it spawns it.
/// One test takes the catalogue away for a moment: in the "World files" collection, so nothing reads it meanwhile.
/// </summary>
[Collection("World files")]
public class LocationPrefabsTests
{
    [Fact]
    public void TheCatalogueDescribesTheStartTemple()
    {
        var temple = LocationPrefabs.Get("StartTemple");
        Assert.NotNull(temple);
        Assert.Equal(("StartTemple", StableHash.Of("StartTemple"), false, true), (temple.Name, temple.Hash, temple.Interior, temple.ClearArea));
        // Its boss stones are networked objects of their own, standing around it.
        Assert.Contains(temple.Contents, c => c.Prefab == "BossStone_Eikthyr");
        Assert.All(temple.Contents, c => Assert.InRange(c.Position.Length(), 0f, 40f), throwIfEmpty: true);
        Assert.Equal(temple.Nodes.Length, temple.Nodes.Count(n => n >= -1));
        Assert.Null(LocationPrefabs.Get("NoSuchPlace"));
        Assert.Contains(LocationPrefabs.All, p => p.Name == "StartTemple");
    }

    [Fact]
    public void ADungeonsEntranceHasAnInteriorTheGameLaysOut()
    {
        var crypt = LocationPrefabs.Get("Crypt2");
        Assert.NotNull(crypt);
        Assert.True(crypt.Interior);
    }

    [Fact]
    public void TheZoneSeedIsTheGames()
    {
        Assert.Equal(unchecked(-1261093776 + 3 * 4271 + -2 * 9187), LocationPrefabs.ZoneSeed(-1261093776, 3, -2));
        Assert.Equal(7, LocationPrefabs.ZoneSeed(7, 0, 0));
    }

    [Fact]
    public void WhatIsMadeStandsWithTheLocationAndIsRolledFromItsSeed()
    {
        var temple = LocationPrefabs.Get("StartTemple")!;
        var at = new Vector3(100f, 40f, -60f);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var made = LocationPrefabs.Made(temple, at, turn, 1234);
        Assert.InRange(made.Count, 1, temple.Contents.Length);
        // The same seed makes the same again; every object is one of the prefab's contents, moved and turned with it.
        Assert.Equal(made, LocationPrefabs.Made(temple, at, turn, 1234));
        Assert.All(made, m => Assert.Contains(temple.Contents, c => c.Prefab == m.Prefab && Vector3.Distance(at + Vector3.Transform(c.Position, turn), m.Position) < 0.001f), throwIfEmpty: true);
        // A part no random part decides over is always there.
        foreach (var c in temple.Contents.Where(c => c.Node < 0))
        {
            Assert.Contains(made, m => m.Prefab == c.Prefab && Vector3.Distance(at + Vector3.Transform(c.Position, turn), m.Position) < 0.001f);
        }
        // The Unity random is left as it was.
        var state = ValheimGen.UnityEngine.Random.State;
        LocationPrefabs.Made(temple, at, turn, 99);
        Assert.Equal(state, ValheimGen.UnityEngine.Random.State);
    }

    // Where the Yard's two modifiers stand, as the terrain-modifiers catalogue gives them.
    private static readonly Vector3[] At = [Vector3.Zero, new(0, 0, 2)];

    [Fact]
    public void ALocationsModifierUnderAPartRolledAwayIsNotMade()
    {
        string json = File.ReadAllText(Path.Combine(Fixtures.Root, "dungeon-rooms.json"));
        try
        {
            // One modifier on the root, one under a part there half the time (at 0, 0, 2); a plain yard with no random
            // part; an older scan says nothing of them.
            LocationPrefabs.Use("""
                {"dungeons":{},"rooms":{},"locations":{
                "Yard":{"clearArea":0,"randomDamage":0,"interior":0,"contents":[],"spawns":[[0,50.0,0,-1,-10000,10000]],"picks":[],"nodes":[-1],"modifiers":[[-1,0.0,0.0,0.0],[0,0.0,0.0,2.0]]},
                "Plain":{"clearArea":0,"randomDamage":0,"interior":0,"contents":[],"spawns":[],"picks":[],"nodes":[-1],"modifiers":[[-1,0.0,0.0,0.0],[0,0.0,0.0,2.0]]},
                "Old":{"clearArea":0,"randomDamage":0,"interior":0,"contents":[],"spawns":[[0,50.0,0,-1,-10000,10000]],"picks":[],"nodes":[-1]}}}
                """);
            var state = ValheimGen.UnityEngine.Random.State;
            var seen = new HashSet<bool>();
            for (int seed = 0; seed < 20; seed++)
            {
                ValheimGen.UnityEngine.Random.InitState(seed);
                bool there = ValheimGen.UnityEngine.Random.Range(0f, 100f) <= 50f;
                ValheimGen.UnityEngine.Random.State = state;
                Assert.Equal([true, there], LocationPrefabs.ModifiersKept("Yard", At, 40f, seed)!);
                seen.Add(there);
            }
            // Both ways among the seeds tried; the Unity random is left as it was.
            Assert.Equal(2, seen.Count);
            Assert.Equal(state, ValheimGen.UnityEngine.Random.State);
            // Another count than the catalogue's, a modifier standing elsewhere (the two scans' lists do not match), no
            // random part above any, an older scan, an unknown location: every modifier counts.
            Assert.Null(LocationPrefabs.ModifiersKept("Yard", [.. At, Vector3.One], 40f, 1));
            Assert.Null(LocationPrefabs.ModifiersKept("Yard", [At[1], At[0]], 40f, 1));
            Assert.Null(LocationPrefabs.ModifiersKept("Plain", At, 40f, 1));
            Assert.Null(LocationPrefabs.ModifiersKept("Old", At, 40f, 1));
            Assert.Null(LocationPrefabs.ModifiersKept("NoSuchPlace", At, 40f, 1));
        }
        finally
        {
            LocationPrefabs.Use(json);
        }
    }

    [Fact]
    public void NothingIsKnownWithoutALocationsPart()
    {
        string json = File.ReadAllText(Path.Combine(Fixtures.Root, "dungeon-rooms.json"));
        try
        {
            LocationPrefabs.Use("""{"dungeons":{},"rooms":{}}""");
            Assert.Null(LocationPrefabs.Get("StartTemple"));
            Assert.Empty(LocationPrefabs.All);
        }
        finally
        {
            LocationPrefabs.Use(json);
        }
    }

    [Fact]
    public void TeleportsThatAreNoListAreNone()
    {
        // "teleports": null threw from Use, and no location prefab loaded at all.
        string json = File.ReadAllText(Path.Combine(Fixtures.Root, "dungeon-rooms.json"));
        try
        {
            LocationPrefabs.Use("""
                {"dungeons":{},"rooms":{},"locations":{"Odd":{"clearArea":0,"randomDamage":0,"interior":0,"contents":[],"spawns":[],"picks":[],"nodes":[],"teleports":null}}}
                """);
            Assert.Empty(LocationPrefabs.Get("Odd")!.Doors);
        }
        finally
        {
            LocationPrefabs.Use(json);
        }
    }

    [Fact]
    public void ADungeonsEntranceHasItsDoorsAndMayMoveItsInteriorToTheZonesMiddle()
    {
        // A burial chamber: its door at the ground faces -z (a player leaving stands south of it), its door out stands
        // 5000 m up; its interior stays with it.
        var crypt = LocationPrefabs.Get("Crypt2")!;
        Assert.False(crypt.CustomInterior);
        Assert.Null(crypt.InteriorAt);
        Assert.Equal(2, crypt.Doors.Count);
        Assert.NotNull(crypt.Entrance);
        Assert.NotNull(crypt.Exit);
        Assert.True(crypt.Entrance.Position.Y < 10 && crypt.Exit.Position.Y > 4999);
        Assert.True(Vector3.Distance(-Vector3.UnitZ, Vector3.Transform(Vector3.UnitZ, crypt.Entrance.Rotation)) < 0.001f);
        // A Frost Cave: the game moves its interior (anchored 5000 m up) to the zone's middle.
        var cave = LocationPrefabs.Get("MountainCave02")!;
        Assert.True(cave.CustomInterior);
        Assert.NotNull(cave.InteriorAt);
        Assert.Equal(5000f, cave.InteriorAt.Position.Y);
        Assert.NotNull(cave.Exit);
        // The start temple has no doors; a prefab the copy describes without them has none either.
        Assert.Empty(LocationPrefabs.Get("StartTemple")!.Doors);
        var bare = new LocationPrefabs.Prefab("Bare", 1, false, false, false, [], [], [], []);
        Assert.Empty(bare.Doors);
        Assert.Null(bare.Exit);
    }

    // An object of its own scale carries it after its height above the ground, null when it has none.
    [Fact]
    public void AnObjectsScaleIsReadAfterItsSnap()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""{"contents":[["A",0,0,0,0,0,0,1,-1],["B",0,0,0,0,0,0,1,-1,0.5],["C",0,0,0,0,0,0,1,-1,null,2,3,4],["D",0,0,0,0,0,0,1,-1,0.5,2,2,2]],"spawns":[],"picks":[],"nodes":[]}""");
        var (contents, _, _, _) = Dungeons.Parts(doc.RootElement);
        Assert.Equal([(null, null), (0.5f, null), (null, new System.Numerics.Vector3(2, 3, 4)), (0.5f, new System.Numerics.Vector3(2, 2, 2))], contents.Select(c => (c.Snap, c.Scale)));
    }
}
