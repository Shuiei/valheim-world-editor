using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Objects a mod says hold its own data ("data": true in its worldeditor.json) are left by the bulk edits as the game's
/// own are.
/// </summary>
[Collection("DataDir")]
public sealed class BulkEditsModDataTests : ModManifestsTestBase
{
    [Fact]
    public void AModsDataObjectsAreLeft()
    {
        Manifest("DigMod", """{ "version": 1, "prefabs": { "dig_record": { "data": true } } }""");
        ModManifests.Refresh(Settings);
        using var w = new BulkWorld();
        int health = StableHash.Of("health");
        int record = w.Add("dig_record", z => z.SetFloat(health, 1)), tool = w.Add("dig_tool", z => z.SetFloat(health, 1));

        var plan = w.Edit(BulkEdits.SetValues([new("floats", health, "50")]), record, tool);

        Assert.Equal([tool], plan.Remove);
        Assert.Equal(1, plan.Skipped[BulkSkip.Kept]);
    }
}
