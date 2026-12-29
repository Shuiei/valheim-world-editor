using System.Numerics;
using Avalonia.Headless.XUnit;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The arrow before a piece being placed (FrontArrow): out of its front, turning with it, on the ground or the floor it
/// stands on; none for a piece without a front, one for a big scatter; and the arrows of what the Place input shows.
/// </summary>
public class FrontArrowTests
{
    /// <summary>A model 1 m wide, 2 m deep and 1 m tall.</summary>
    private static readonly (Vector3 Min, Vector3 Max) Model = (new(-0.5f, 0, -1), new(0.5f, 1, 1));

    /// <summary>A piece at (10, 30, 20), turned like this.</summary>
    private static PlaceTool.Placement At(string name, Vector3 rotation = default, float scale = 0) => new(name, new(10, 30, 20), rotation, scale, default);

    /// <summary>The arrows of these pieces, on ground at 30 m unless given.</summary>
    private static List<Vector3> Of(IReadOnlyList<PlaceTool.Placement> shown, float ground = 30, bool model = true) =>
        FrontArrow.Of(shown, _ => model ? Model : null, (_, _) => ground);

    /// <summary>The way an arrow points: from the middle of its tail to its head.</summary>
    private static Vector3 Way(List<Vector3> arrow) => Vector3.Normalize(arrow[8] - (arrow[0] + arrow[1]) / 2);

    /// <summary>Whether two points are within a millimetre.</summary>
    private static void Near(Vector3 want, Vector3 got) => Assert.True(Vector3.Distance(want, got) < 0.001f, $"{got} instead of {want}");

    [Theory]
    [InlineData("piece_chair", 0, 0, 1)]
    [InlineData("piece_chair", 90, 1, 0)]
    [InlineData("piece_chair", 180, 0, -1)]
    [InlineData("smelter", 0, 1, 0)]
    [InlineData("smelter", 90, 0, -1)]
    [InlineData("piece_logbench01", 0, 0, -1)]
    public void TheArrowPointsOutOfTheFrontAndTurnsWithThePiece(string name, float yaw, float x, float z)
    {
        var arrow = Of([At(name, new(0, yaw, 0))]);

        Assert.Equal(9, arrow.Count);
        Near(new(x, 0, z), Way(arrow));
        Assert.All(arrow, p => Assert.Equal(30.06f, p.Y, 3));
        // It starts just past the model, not under it.
        Assert.True(Vector3.Dot((arrow[0] + arrow[1]) / 2 - new Vector3(10, 30, 20), Way(arrow)) > 0.5f);
    }

    [Fact]
    public void TheArrowStartsPastTheModelAtItsSize()
    {
        Near(new(10, 30.06f, 21.15f), Tail(Of([At("piece_chair")])));
        Near(new(10, 30.06f, 23.15f), Tail(Of([At("piece_chair", scale: 3)])));
        // No model known: half a metre stands for it.
        Near(new(10, 30.06f, 20.65f), Tail(Of([At("piece_chair")], model: false)));

        static Vector3 Tail(List<Vector3> arrow) => (arrow[0] + arrow[1]) / 2;
    }

    [Fact]
    public void ThereIsNoArrowWithoutAFrontOrForOneTurnedStraightUp()
    {
        Assert.Empty(Of([At("piece_table_round"), At("woodwall")]));
        Assert.Empty(Of([At("piece_chair", new(90, 0, 0))]));
        Assert.Empty(Of([]));
        // Tilted a little, it still points along the ground.
        Near(new(0, 0, 1), Way(Of([At("piece_chair", new(30, 0, 0))])));
    }

    // On a slope up to a metre above the piece's foot the arrow is over the ground; on a floor above the ground, or in a cellar
    // well under it, it is at the piece's foot.
    [Theory]
    [InlineData(30.5f, 30.56f)]
    [InlineData(25, 30.06f)]
    [InlineData(40, 30.06f)]
    public void TheArrowIsOnTheGroundOrThePiecesFoot(float ground, float height) =>
        Assert.All(Of([At("piece_chair")], ground), p => Assert.Equal(height, p.Y, 3), throwIfEmpty: true);

    [Fact]
    public void ARowShowsAllItsArrowsABigScatterOnlyTheFirst()
    {
        Assert.Equal(9 * FrontArrow.Most, Of([.. Enumerable.Repeat(At("piece_chair"), FrontArrow.Most)]).Count);
        Assert.Equal(9, Of([.. Enumerable.Repeat(At("piece_chair"), FrontArrow.Most + 1)]).Count);
        // A mixed row: only those with a front.
        Assert.Equal(18, Of([At("piece_chair"), At("woodwall"), At("smelter")]).Count);
    }

    [AvaloniaFact]
    public void WhatIsShownHasItsArrows()
    {
        var r = new PlaceInputTests.Rig(PlaceTool.Modes.Brush);
        r.T.NameOf = _ => null;
        r.T.Chosen.Clear();
        r.T.Chosen.Add("piece_chair");
        r.T.OneAtATime = true;
        r.T.RandomYaw = false;
        r.In.Moved(r.At(64, 64), r.Size);

        Assert.Single(r.In.Shown);
        Assert.Equal(9, r.In.Fronts.Length);
        // Off the ground: nothing shown, no arrow.
        r.In.Moved(new Avalonia.Point(2, 2), r.Size);
        Assert.Empty(r.In.Fronts);
    }
}
