using System.Text.Json;
using System.Text.Json.Nodes;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;
using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// The draws one script makes as its object wakes (GameCatalogues.WakeScan), told from its fields and from whether its
/// object has a network view: with the value that makes it draw, and without.
/// </summary>
public class GameCataloguesWakeFieldsTests
{
    /// <summary>
    /// What a prefab with this one script draws, as text ("1", "melt", "loot" for a container's items); null when it
    /// draws nothing.
    /// </summary>
    private static string? Drawn(string script, UnityField[] fields, Fields? values = null, bool view = true)
    {
        using var game = new TestGame();
        game.Bundle("prefabs").Prefab("It", r =>
        {
            if (view)
            {
                r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
            }
            r.Mono(script, values, fields: fields);
        });
        game.Save();
        var scan = JsonNode.Parse(GameCatalogues.ReadAtStart(game.Bundles(), ["wake-draws"])["wake-draws"])!.AsObject();
        return scan["It"] is { } list ? string.Join(",", list.AsArray().Select(t => t!.GetValueKind() == JsonValueKind.Object ? "loot" : t.ToString())) : null;
    }

    [Theory]
    [InlineData("ItemDrop")]
    [InlineData("ResourceRoot")]
    [InlineData("SapCollector")]
    [InlineData("CreatureSpawner")]
    public void SomeDrawOnceOnlyWithANetworkView(string script)
    {
        Assert.Equal("1", Drawn(script, []));
        Assert.Null(Drawn(script, [], view: false));
    }

    [Fact]
    public void AnAreaDrawsWhenItsTimeToLiveVaries()
    {
        UnityField[] fields = [Of("float", "m_ttlMax")];
        Assert.Equal("1", Drawn("Aoe", fields, new Fields { ["m_ttlMax"] = 4.0 }));
        Assert.Null(Drawn("Aoe", fields));
    }

    [Fact]
    public void AVineWithItsOwnSeedDrawsOneLess()
    {
        UnityField[] fields = [Of("int", "m_forceSeed")];
        Assert.Equal("3", Drawn("Vine", fields));
        Assert.Equal("2", Drawn("Vine", fields, new Fields { ["m_forceSeed"] = 12 }));
    }

    [Fact]
    public void AMonsterDrawsItsWakeUpDelayWhenItHasOne()
    {
        UnityField[] fields = [Of("float", "m_wakeUpDelayMin"), Of("float", "m_wakeUpDelayMax")];
        Assert.Equal("4", Drawn("MonsterAI", fields));
        Assert.Equal("5", Drawn("MonsterAI", fields, new Fields { ["m_wakeUpDelayMin"] = 1.0 }));
        Assert.Equal("5", Drawn("MonsterAI", fields, new Fields { ["m_wakeUpDelayMax"] = 1.0 }));
    }

    [Fact]
    public void ATameCreatureDrawsANameWhenItHasSome()
    {
        UnityField[] fields = [List("m_randomStartingName", Text("data"))];
        Assert.Equal("1", Drawn("Tameable", fields, new Fields { ["m_randomStartingName"] = new List<object?> { "Bob", "Ann" } }));
        Assert.Null(Drawn("Tameable", fields));
        Assert.Null(Drawn("Tameable", []));
    }

    [Fact]
    public void LooksAndTimersDrawWhenTheyAreRandomOrStartAwake()
    {
        UnityField[] looks = [Of("int", "m_randomModelIndex")], timer = [Of("bool", "m_triggerOnAwake", align: true)];
        Assert.Equal("1", Drawn("VisEquipment", looks, new Fields { ["m_randomModelIndex"] = 1 }));
        Assert.Null(Drawn("VisEquipment", looks));
        Assert.Equal("1", Drawn("CharacterTimedDestruction", timer, new Fields { ["m_triggerOnAwake"] = true }));
        Assert.Null(Drawn("CharacterTimedDestruction", timer));
        // A radiator that is on.
        Assert.Equal("1", Drawn("Radiator", []));
    }

    [Fact]
    public void AnItemToPickDrawsWhenItPicksItsItem()
    {
        UnityField[] fields = [Ref("m_itemPrefab"), List("m_randomItemPrefabs", Struct("RandomItem", "data", Ref("m_itemPrefab")))];
        var some = new List<Fields> { new() { ["m_itemPrefab"] = Fields.Ref(7) } };
        Assert.Equal("2", Drawn("PickableItem", fields, new Fields { ["m_randomItemPrefabs"] = some }));
        Assert.Null(Drawn("PickableItem", fields, new Fields { ["m_randomItemPrefabs"] = some }, view: false));
        // Its item is set; there is none to pick from; it has no such fields.
        Assert.Null(Drawn("PickableItem", fields, new Fields { ["m_itemPrefab"] = Fields.Ref(7), ["m_randomItemPrefabs"] = some }));
        Assert.Null(Drawn("PickableItem", fields));
        Assert.Null(Drawn("PickableItem", [fields[0]]));
        Assert.Null(Drawn("PickableItem", [fields[1]], new Fields { ["m_randomItemPrefabs"] = some }));
    }

    [Fact]
    public void AFireMeltsSnowWithItsMelterAndAView()
    {
        UnityField[] fields = [Ref("m_snowMelter")];
        var melter = new Fields { ["m_snowMelter"] = Fields.Ref(9) };
        Assert.Equal("melt", Drawn("Fireplace", fields, melter));
        Assert.Null(Drawn("Fireplace", fields, melter, view: false));
        Assert.Null(Drawn("Fireplace", fields));
        Assert.Null(Drawn("Fireplace", []));
    }

    [Fact]
    public void AContainerUnderAnotherRootHasItsView()
    {
        UnityField[] fields = [Ref("m_rootObjectOverride"), Struct("DropTable", "m_defaultItems", List("m_drops", Struct("DropData", "data", Of("float", "m_weight"))))];
        var items = new Fields { ["m_drops"] = new List<Fields> { new() { ["m_weight"] = 1.0 } } };
        Assert.Equal("loot", Drawn("Container", fields, new Fields { ["m_rootObjectOverride"] = Fields.Ref(5), ["m_defaultItems"] = items }, view: false));
        // No override and no view of its own.
        Assert.Null(Drawn("Container", fields, new Fields { ["m_defaultItems"] = items }, view: false));
        Assert.Equal("loot", Drawn("Container", fields, new Fields { ["m_defaultItems"] = items }));
        // No table of items, and one without items.
        Assert.Null(Drawn("Container", [fields[0]]));
        Assert.Null(Drawn("Container", [Struct("DropTable", "m_defaultItems", Of("int", "m_dropMin"))]));
    }
}
