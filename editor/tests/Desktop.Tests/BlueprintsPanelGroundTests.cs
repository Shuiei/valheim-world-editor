using System.Text.Json.Nodes;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Whether a copy holds ground: a height other than the "none" marker (-32768) in its list of heights. A copy with
/// ground gets a sentence saying what became of it (kept, left out, impossible to keep); one without gets nothing.
/// </summary>
public class BlueprintsPanelGroundTests
{
    [Fact]
    public void ACopyWithOnlyNoneMarkersHoldsNoGround()
    {
        var clip = new JsonObject { ["rel"] = new JsonArray(-32768, -32768) };
        Assert.False(BlueprintsPanel.HasGround(clip));
    }

    [Fact]
    public void AHeightAmongTheMarkersIsGround()
    {
        // A height of 0 is ground (the marker is only -32768).
        var clip = new JsonObject { ["rel"] = new JsonArray(-32768, 0) };
        Assert.True(BlueprintsPanel.HasGround(clip));
    }

    [Fact]
    public void ACopyWithoutAHeightListHoldsNoGround()
    {
        JsonObject clip = [];
        Assert.False(BlueprintsPanel.HasGround(clip));
    }

    /// <summary>A copy of one point with ground, whose lists match its size.</summary>
    private static JsonObject OnePoint() => new() { ["w"] = 1, ["h"] = 1, ["rel"] = new JsonArray(120), ["wt"] = new JsonArray(255), ["pnt"] = new JsonArray(-255, -255, -255, -255) };

    [Fact]
    public void WhatIsSaidOfTheGroundFollowsTheChoice()
    {
        var details = new Homestead.Details("Hut", "", []);
        Assert.Equal(Said.Of("blueprints.msg.groundKept"), BlueprintsPanel.GroundSaid(OnePoint(), details with { Ground = new(true) }));
        Assert.Equal(Said.Of("blueprints.msg.groundLeftOut"), BlueprintsPanel.GroundSaid(OnePoint(), details with { Ground = new(false) }));
        Assert.Equal(Said.Of("blueprints.msg.groundLeftOut"), BlueprintsPanel.GroundSaid(OnePoint(), details));
    }

    [Fact]
    public void AGroundABlueprintCannotHoldIsSaidNotToBeKept()
    {
        // 20 km up: further from the anchor than a blueprint's ground goes.
        var clip = OnePoint();
        clip["rel"] = new JsonArray(2_000_000);
        Assert.Equal(Said.Of("blueprints.msg.groundNotKept"), BlueprintsPanel.GroundSaid(clip, new("Hut", "", []) { Ground = new(true) }));
    }

    [Fact]
    public void ACopyWithoutGroundSaysNothingAndAsksNothing()
    {
        var clip = new JsonObject { ["rel"] = new JsonArray(-32768) };
        var details = new Homestead.Details("Hut", "", []);
        Assert.Equal(Said.Empty, BlueprintsPanel.GroundSaid(clip, details with { Ground = new(true) }));
        Assert.Null(BlueprintsPanel.WithGround(details, clip).Ground);
        Assert.Equal(new Homestead.GroundChoice(true), BlueprintsPanel.WithGround(details, OnePoint()).Ground);
    }
}
