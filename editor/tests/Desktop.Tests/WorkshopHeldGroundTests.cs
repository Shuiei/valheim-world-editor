using System.Text.Json.Nodes;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The ground of a blueprint open in the Workshop (Workshop.HeldGround): put back in the building's copy when it is
/// saved, with the trees that followed it, and told to fit no longer when most of the building was moved.
/// </summary>
public class WorkshopHeldGroundTests
{
    /// <summary>The ground held for the test blueprint, as opened.</summary>
    private static Workshop.HeldGround Held() =>
        Workshop.HeldGround.Of(BlueprintFormats.Parse("Cellar.blueprint", Homestead.Write(GroundedFiles.Clip(), "Cellar", "test", null, DateTime.Now, ground: GroundedFiles.Ground())))!;

    /// <summary>The building as the plot gives it: no ground, nothing following it, changed as asked.</summary>
    private static JsonObject Building(Action<List<JsonObject>>? change = null)
    {
        var objects = GroundedFiles.Clip()["objects"]!.AsArray().Select(o => o!.DeepClone().AsObject()).ToList();
        objects.ForEach(o => o.Remove("follow"));
        change?.Invoke(objects);
        return BlueprintFormats.OneCellClip(new JsonArray([.. objects]), []);
    }

    /// <summary>The objects of the copy that follow the ground.</summary>
    private static List<string> Following(JsonObject clip) =>
        [.. clip["objects"]!.AsArray().Where(o => (bool?)o!["follow"] ?? false).Select(o => (string)o!["name"]!)];

    [Fact]
    public void ABuildingLeftWhereItStoodGetsItsGroundBack()
    {
        var clip = Building();
        Assert.False(Held().Into(clip));
        Assert.Equal(GroundedFiles.Ground().Line(), BlueprintGround.FromClip(clip)!.Line());
        Assert.Equal(["Beech1"], Following(clip));
    }

    [Fact]
    public void AFewPiecesChangedAreNotAMove()
    {
        // One wall of four pieces gone, one moved, others added.
        var clip = Building(o =>
        {
            o.RemoveAt(1);
            o[1]["dx"] = 3;
            o.Add(new JsonObject { ["name"] = "woodwall", ["dx"] = 5, ["dy"] = 1, ["dz"] = 5 });
        });
        Assert.False(Held().Into(clip));
    }

    [Theory]
    [InlineData("dx")]
    [InlineData("dy")]
    [InlineData("ry")]
    public void ABuildingMovedOrTurnedNoLongerStandsOnIt(string moved)
    {
        var clip = Building(objects => objects.ForEach(o => o[moved] = (float)o[moved]! + 2));
        Assert.True(Held().Into(clip));
        // The ground goes with it all the same: leaving it out is the user's choice.
        Assert.NotNull(BlueprintGround.FromClip(clip));
        Assert.Equal(moved == "ry" ? ["Beech1"] : [], Following(clip));
    }

    [Fact]
    public void ABlueprintWithoutGroundHoldsNone() =>
        Assert.Null(Workshop.HeldGround.Of(BlueprintFormats.Parse("Hut.blueprint", "#Name:Hut\n#Pieces\nwoodwall;Building;0;0;0;0;0;0;1;\"\";1;1;1\n")));
}
