using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// What a dungeon's style and biome choose for its rooms (DungeonDresser): the biome's growths, lights, chests and cores,
/// the style's clusters, hero pieces, alcoves, nooks, altars and lofts, and what a name the kit does not know falls back to.
/// </summary>
public class DungeonDresserStylesTests
{
    /// <summary>The spot an alcove is asked for at when it must not be in the room.</summary>
    private const float Outside = 1000f;

    [Fact]
    public void ABiomeOfNoKnownNameHasNoGrowthsAndItsOwnTorchAndChest()
    {
        var room = DungeonOpenRoom.Of("Crypt");
        var (dresser, _) = DungeonDresserInstance.Of(room with { Biome = room.Biome with { Name = "Nowhere", Torch = "own_torch", Chest = "own_chest" } });

        Assert.Empty((Array)PrivateMember.Get(dresser, "BiomeGrowths")!);
        Assert.Equal(["own_torch"], (string[])PrivateMember.Get(dresser, "BiomeLamps")!);
        Assert.Equal(["own_chest"], (string[])PrivateMember.Get(dresser, "BiomeChests")!);
    }

    [Theory]
    [InlineData("Meadows", "Pickable_SurtlingCoreStand", false)]
    [InlineData("Black Forest", "Pickable_SurtlingCoreStand", false)]
    [InlineData("Swamp", "Pickable_SurtlingCoreStand", false)]
    [InlineData("Mountain", "Pickable_FrostCoreHanger", true)]
    [InlineData("Plains", null, false)]
    [InlineData("Mistlands", "Pickable_BlackCoreStand", false)]
    [InlineData("Ashlands", "Pickable_MoltenCoreStand", false)]
    [InlineData("Deep North", "Pickable_FrostCoreHanger", true)]
    public void ABiomesCoreIsOnAStandOrHungOnAWall(string biome, string? core, bool onWall)
    {
        var (dresser, _) = DungeonDresserInstance.Of(DungeonOpenRoom.Of("Crypt") with { Biome = DungeonKit.BiomeOf(biome) });

        Assert.Equal(core == null ? null : (core, onWall), ((string, bool)?)PrivateMember.Get(dresser, "BiomeCore"));
    }

    [Theory]
    [InlineData("Crypt", "bones", "altar")]
    [InlineData("Catacombs", "bones", "altar")]
    [InlineData("Temple", "altar", "scribe")]
    [InlineData("Fortress", "armoury", "meal")]
    [InlineData("Prison", "armoury", "meal")]
    [InlineData("Dvergr hold", "stores", "workshop")]
    [InlineData("Goblin warren", "camp", "bones")]
    [InlineData("Ruins", "bones", "stores")]
    public void AStyleHasItsOwnClusters(string style, string first, string second)
    {
        var (dresser, _) = DungeonDresserInstance.Of(DungeonOpenRoom.Of(style));

        Assert.Equal([first, second], (string[])PrivateMember.Get(dresser, "StyleClusters")!);
    }

    [Theory]
    [InlineData("Dvergr", "dvergrprops_table", "dvergrprops_stool")]
    [InlineData("Grausten", "Morkhalla_Table", "Morkhalla_Stool")]
    [InlineData("Marble", "piece_table_oak", "piece_chair03")]
    [InlineData("Stave", "piece_table_runed", "piece_chair_runed")]
    [InlineData("Stone", "piece_table", "piece_chair")]
    public void AMaterialHasItsOwnTableAndSeat(string material, string table, string seat)
    {
        var (dresser, _) = DungeonDresserInstance.Of(DungeonOpenRoom.Of("Crypt", material: material));
        var (gotTable, gotSeat, _) = ((string, string, string))PrivateMember.Get(dresser, "Furniture")!;

        Assert.Equal((table, seat), (gotTable, gotSeat));
    }

    // Each hero piece stands once in a dungeon: the style's three, then none.
    [Fact]
    public void AStyleOfNoKnownNameHasThreeHeroPiecesEachOnce()
    {
        var (dresser, _) = DungeonDresserInstance.Of(DungeonOpenRoom.Of("Other"));
        string?[] heroes = [.. Enumerable.Range(0, 4).Select(_ => (string?)PrivateCall.Instance(dresser, "Hero"))];

        Assert.Equal(["MemorialStone_Medium", "Morkhalla_StatuePieceFace", "RockDolmen_1"], heroes[..3].Order(StringComparer.Ordinal));
        Assert.Null(heroes[3]);
    }

    [Theory]
    [InlineData("Crypt", "highstone")]
    [InlineData("Ruins", "Ashlands_Boss_Pillar")]
    [InlineData("Temple", "highstone")]
    [InlineData("Fortress", "piece_Charred_Balista")]
    [InlineData("Dvergr hold", "dvergrtown_wood_crane")]
    public void AStylesTallestHeroPieceIsOnlyForATallRoom(string style, string tallest)
    {
        Assert.DoesNotContain(tallest, Heroes(style, tall: false));
        Assert.Contains(tallest, Heroes(style, tall: true));
    }

    /// <summary>Every hero piece a style has for a low or a tall room, until none is left.</summary>
    private static List<string> Heroes(string style, bool tall)
    {
        var (dresser, _) = DungeonDresserInstance.Of(DungeonOpenRoom.Of(style));
        PrivateMember.Set(dresser, "_tallHero", tall);
        List<string> heroes = [];
        while (PrivateCall.Instance(dresser, "Hero") is string hero)
        {
            heroes.Add(hero);
        }
        return heroes;
    }

    [Theory]
    [InlineData("Crypt")]
    [InlineData("Temple")]
    [InlineData("Fortress")]
    [InlineData("Dvergr hold")]
    [InlineData("Goblin warren")]
    [InlineData("Other")]
    public void AnAlcoveWithNoPlaceForItsPieceGetsNothing(string style)
    {
        List<bool> furnished = [];
        for (int seed = 1; seed <= 20; seed++)
        {
            var room = DungeonOpenRoom.Of(style);
            var (dresser, o) = DungeonDresserInstance.Of(room, seed);
            furnished.Add((bool)PrivateCall.Instance(dresser, "Alcove", room.Frame, Outside, Outside, 0f)!);
            Assert.Empty(o.Items);
        }
        Assert.Contains(false, furnished);
    }

    [Fact]
    public void AGoblinWarrensAlcoveIsATotemABedOrTrashOnStraw()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var room = DungeonOpenRoom.Of("Goblin warren");
            var (dresser, o) = DungeonDresserInstance.Of(room, seed);

            Assert.True((bool)PrivateCall.Instance(dresser, "Alcove", room.Frame, 0f, 0f, 0f)!);
            Assert.Equal(2, o.Items.Count);
            Assert.Equal("goblin_strawpile", o.Items[0].Prefab);
            Assert.True(o.Items[1].Prefab is "goblin_totempole" or "goblin_bed" or "goblin_trashpile", o.Items[1].Prefab);
        }
    }

    [Fact]
    public void ATemplesNookHasAStatueWithACandleBeside()
    {
        int statues = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var (room, o) = Nook("Temple", seed);
            var (u, v) = room.Frame.Local(27, 49);
            bool statue = DungeonDresserSupport.At(o, room.Frame.W(u, v, 0)).Any(i => i.Prefab is "StatueFreya" or "StatueThor" or "StatueSeed");
            statues += statue ? 1 : 0;
            Assert.Equal(statue, DungeonDresserSupport.At(o, room.Frame.W(u + 0.6f, v + 0.4f, 0)).Any(i => i.Prefab == "Candle_resin"));
        }
        Assert.True(statues > 0, "no nook with a statue in 20 seeds");
    }

    [Fact]
    public void ANookOfAStyleOfNoKnownNameHasBonesABarrelOrAStatue()
    {
        // A brazier now and then, whatever the style.
        HashSet<string> choices = [DungeonKit.BiomeOf("Black Forest").Brazier, "skull_pile", "barrell", "StatueDeer"];
        var found = Enumerable.Range(1, 20).SelectMany(seed => Nook("Other", seed).Out.Items).Select(i => i.Prefab).ToHashSet();

        Assert.Subset(choices, found);
        Assert.True(found.Count > 1, string.Join(", ", found));
    }

    /// <summary>A room whose one nook is its tile (13, 24), dressed: the room and the pieces placed.</summary>
    private static (DressingRoom Room, DungeonOut Out) Nook(string style, int seed)
    {
        var room = DungeonOpenRoom.Of(style);
        room.Frame.S.Recesses.Add(([(13, 24)], (0, 1)));
        var (dresser, o) = DungeonDresserInstance.Of(room, seed);
        PrivateCall.Instance(dresser, "Nooks", room.Frame);
        return (room, o);
    }

    [Theory]
    [InlineData("Goblin warren", "goblin_totempole")]
    [InlineData("Dvergr hold", "blackmarble_altar_crystal")]
    public void AnAltarHasItsStylesIdol(string style, string idol)
    {
        var room = DungeonOpenRoom.Of(style);
        var o = DungeonDresserSupport.DressCluster(room, "altar");

        Assert.Contains(DungeonDresserSupport.At(o, room.Frame.W(0, 0, 0)), i => i.Prefab == idol);
    }

    [Theory]
    [InlineData("Goblin warren", "goblin_totempole")]
    [InlineData("Dvergr hold", "dvergrprops_lantern_standing")]
    public void ALoftHasItsStylesSentinelInTheMiddle(string style, string sentinel)
    {
        var room = DungeonOpenRoom.Of(style, tall: true);
        var (dresser, o) = DungeonDresserInstance.Of(room);

        Assert.True((bool)PrivateCall.Instance(dresser, "Loft", room.Frame)!);
        // The deck is the room's first row, 4 m up: its middle a metre from the near end of the tiles.
        var there = Assert.Single(DungeonDresserSupport.At(o, room.Frame.W(0, -room.Frame.Deep + 1 - 0.2f, 0)), i => i.Prefab == sentinel);
        Assert.Equal(room.Frame.F + 4 + DungeonDresser.Lift + DungeonProps.Foot(sentinel), there.Position.Y, 3);
    }

    [Fact]
    public void AScribesTableHasTwoCandlesWhenTheDungeonIsClearedOnce()
    {
        var room = DungeonOpenRoom.Of("Temple");
        Assert.Equal(2, DungeonDresserSupport.DressCluster(room, "scribe").Items.Count(i => i.Prefab == "Candle_resin"));

        // One that comes back has a lantern in their place.
        room = DungeonOpenRoom.Of("Temple");
        var again = DungeonDresserSupport.DressCluster(room with { Settings = room.Settings with { Respawn = true } }, "scribe");
        Assert.DoesNotContain(again.Items, i => i.Prefab == "Candle_resin");
        Assert.Contains(DungeonDresserSupport.At(again, room.Frame.W(0, 0, 0)), i => i.Prefab == "piece_hoodedlantern");
    }

    [Theory]
    [InlineData("Stone", "piece_table")]
    [InlineData("Dvergr", "dvergrprops_table")]
    public void AMealsTableHasSomethingOnIt(string material, string table)
    {
        HashSet<string> on = [];
        for (int seed = 1; seed <= 20; seed++)
        {
            var room = DungeonOpenRoom.Of("Fortress", material: material);
            var o = new DungeonOut();
            DungeonDresser.DressClusterAs(room.Frame, "meal", room.Material, room.Biome, room.Style, room.Settings, new Random(seed), o);
            string[] middle = [.. DungeonDresserSupport.At(o, room.Frame.W(0, 0, 0)).Select(i => i.Prefab)];
            Assert.Equal(table, middle[0]);
            on.Add(Assert.Single(middle[1..]));
        }
        Assert.Equal(2, on.Count);
        Assert.Contains("prop_Tankard", on);
    }

    [Fact]
    public void ATallTortureChamberHasAHookOnAChain()
    {
        var room = DungeonOpenRoom.Of("Prison", tall: true);
        var (dresser, o) = DungeonDresserInstance.Of(room);
        PrivateCall.Instance(dresser, "Torture", room.Frame);
        var hook = Assert.Single(o.Items, i => i.Prefab == "dvergrprops_hooknchain");
        Assert.Equal(room.Frame.Top + room.Frame.H - 2.5f, hook.Position.Y, 3);

        room = DungeonOpenRoom.Of("Prison");
        (dresser, o) = DungeonDresserInstance.Of(room);
        PrivateCall.Instance(dresser, "Torture", room.Frame);
        Assert.DoesNotContain(o.Items, i => i.Prefab == "dvergrprops_hooknchain");
    }

    // The gallery's dead are the biome's remains; a palette without any has skulls and large bones.
    [Fact]
    public void AGalleryOfABiomeWithoutRemainsHasSkullsAndBonesAlongItsWalls()
    {
        HashSet<string> along = [];
        for (int seed = 1; seed <= 40; seed++)
        {
            var room = DungeonOpenRoom.Of("Crypt", across: 4, deep: 14);
            var (dresser, o) = DungeonDresserInstance.Of(room with { Biome = room.Biome with { Clutter = ["mudpile"] } }, seed);
            PrivateCall.Instance(dresser, "Gallery", room.Frame);
            along.UnionWith(o.Items.Where(i => MathF.Abs(MathF.Abs(room.Frame.Local(i.Position.X, i.Position.Z).U) - (room.Frame.HalfA - 0.6f)) < 0.01f).Select(i => i.Prefab));
        }
        Assert.Contains("Skull1", along);
        Assert.Contains("LargeBone", along);
        Assert.DoesNotContain(along, p => p.Contains("Remains", StringComparison.Ordinal));
    }
}
