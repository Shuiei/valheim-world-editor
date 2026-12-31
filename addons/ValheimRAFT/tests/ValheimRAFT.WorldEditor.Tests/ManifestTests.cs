using System.Text.Json.Nodes;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

/// <summary>The add-on's worldeditor.json against the keys and prefabs its extension reads.</summary>
public sealed class ManifestTests
{
    private readonly JsonNode _manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "worldeditor.json")))!;

    /// <summary>The keys a copy leaves out.</summary>
    private List<string?> DropsOnCopy() =>
        [.. Assert.Single(_manifest["links"]!.AsArray())!["dropOnCopy"]!.AsArray().Select(p => (string?)p)];

    [Fact]
    public void ItServesTheModAndNamesTheExtension()
    {
        Assert.Equal("ValheimRAFT.dll", (string?)_manifest["serves"]);
        Assert.Equal(typeof(Extension).Assembly.GetName().Name + ".dll", (string?)_manifest["extension"]);
    }

    [Fact]
    public void TheVehiclesLinkByTheIdsTheRopesName()
    {
        var link = Assert.Single(_manifest["links"]!.AsArray())!;
        Assert.Equal(Keys.Id, (string?)link["id"]);
        // A sail names its mast first, a piece on a swivel the swivel, then the vehicle; a cart is carried by it.
        Assert.Equal(["SailParentId", "SwivelParentId", "MBParentId", "VehicleTempPieceParentId"], link["parents"]!.AsArray().Select(p => (string?)p));
        Assert.Equal("SailParentPosition", (string?)link["placements"]!["SailParentId"]!["offset"]);
        Assert.True((bool)link["placements"]!["VehicleTempPieceParentId"]!["carried"]!);
        // The ropes are rewritten by the extension; without it a copy leaves them out.
        Assert.Contains(Keys.Ropes, link["dropOnCopy"]!.AsArray().Select(p => (string?)p));
    }

    [Fact]
    public void ACopyIsNotDockedAndItsHullShapeIsWorkedOutAgain()
    {
        // ValheimRAFT 5.1: a docked vehicle names its dock clamp by the game's object id (two longs), and keeps the hull
        // shape it worked out with its revision; a copy keeps neither (a mirrored copy's hull would be the original's).
        var drops = DropsOnCopy();
        Assert.All(["vehicle_dockZdoId_u", "vehicle_dockZdoId_i", "VehicleConvexHullData", "VehicleConvexHullDataVersionHash"], k => Assert.Contains(k, drops));
    }

    [Fact]
    public void ACopyDoesNotClaimTheOriginalsPiecesNorItsRailAndCrateIds()
    {
        // ValheimRAFT 6.0.4 lists a vehicle's pieces by the game's object ids and takes them all for the vehicle's; rail
        // vehicles, stations, spires and crates name each other by ids the mod makes when there is none. A name is kept.
        var drops = DropsOnCopy();
        Assert.All(["VehiclePieceZdoIds", "RailCarId", "RailCarStationId", "RailCarTripState", "RailStationId", "RailPoleId", "LogisticsCrateId"],
            k => Assert.Contains("ValheimVehicles_" + k, drops));
        Assert.All(["VV_RailCarId", "VV_RailStationId", "VV_RailPoleId", "VV_LogisticsCrateId"], k => Assert.Contains(k, drops));
        Assert.DoesNotContain("ValheimVehicles_RailStationName", drops);
        Assert.Equal(drops.Count, drops.Distinct().Count());
    }

    [Theory]
    [InlineData("hull_floor_2x2_wood", "Hull")]
    [InlineData("hull_wall_4x4_iron", "Hull")]
    [InlineData("RailVehicle", "Vehicles")]
    [InlineData("VehicleStation", "Vehicles")]
    [InlineData("RailRelaySpire", "Rail system")]
    [InlineData("LogisticsCrate_Collector", "Storage")]
    [InlineData("HarnessMechanism", "Propulsion")]
    [InlineData("CustomWaterMaskCube_4x4", "Tools")]
    public void TheNewPiecesAreUnderTheHammersHeadings(string piece, string group) =>
        Assert.Equal(group, (string?)_manifest["prefabs"]!["ValheimVehicles_" + piece]?["group"]);

    // The mod makes its pieces from its models under other names: the manifest tells which.
    [Theory]
    [InlineData("MBRopeAnchor", "anchor_rope")]
    [InlineData("MBRopeLadder", "rope_ladder")]
    [InlineData("MBPier_Pole", "wood_pole_log_4")]
    public void ARenamedPieceSaysWhichModelItIs(string piece, string model) =>
        Assert.Equal(model, (string?)_manifest["prefabs"]![piece]?["model"]);

    [Fact]
    public void APieceTheModTurnsRoundSaysNoModel()
    {
        // A model is drawn as it is: those the mod turns, and sails, which are woven, are not one.
        var prefabs = _manifest["prefabs"]!.AsObject();
        Assert.All(prefabs.Where(p => p.Key.EndsWith("_inverse", StringComparison.Ordinal)), p => Assert.Null(p.Value!["model"]));
        Assert.Null(prefabs[Keys.Sail]!["model"]);
        Assert.All(prefabs.Where(p => p.Value!["model"] != null), p => Assert.NotEqual(p.Key, (string?)p.Value!["model"]));
    }

    [Fact]
    public void TheNewToolsThatDeleteThemselvesAreNotOffered() =>
        Assert.All(["ShipSailEraser", "ShipWaterMaskEraser", "WaterMaskEditModeToggle", "DeletionChest"],
            p => Assert.True((bool)_manifest["prefabs"]!["ValheimVehicles_" + p]!["hidden"]!));

    [Fact]
    public void TheKeysTheExtensionReadsAreLabelled()
    {
        var data = _manifest["data"]!.AsObject();
        Assert.All(new[] { Keys.Id, Keys.Ropes, Keys.SailCorners, Keys.SailColour, Keys.PatternColour, Keys.LogoColour, Keys.SwivelStart, Keys.SwivelStartTurn }.Concat(Enumerable.Range(1, 4).Select(Keys.SailCornerKey)),
            k => Assert.True(data.ContainsKey(k), k));
    }

    [Fact]
    public void ThePrefabsTheExtensionDrawsAreTheModsPieces()
    {
        var prefabs = _manifest["prefabs"]!.AsObject();
        Assert.All([Keys.Sail, Keys.RopeAnchor, Keys.DockAnchor, Keys.Swivel, Keys.LandVehicle, Keys.RopeLadder], p => Assert.NotNull(prefabs[p]?["group"]));
    }

    [Fact]
    public void TheBuildModeToggleIsNotOfferedAndTheIronBowIsAHullPiece()
    {
        // ValheimRAFT 5.1's new pieces: the build mode toggle deletes itself once placed, as the boundary tools do.
        var prefabs = _manifest["prefabs"]!.AsObject();
        Assert.True((bool)prefabs["ValheimVehicles_BuildModeToggle"]!["hidden"]!);
        Assert.All(["ValheimVehicles_hull_bow_center_iron", "ValheimVehicles_hull_bow_center_iron_inverse"], p => Assert.Equal("Hull", (string?)prefabs[p]?["group"]));
    }
}
