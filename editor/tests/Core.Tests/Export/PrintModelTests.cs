using System.Numerics;
using TerrainEditor.Export;
using Xunit;
using static WorldEditor.Tests.ExportScenes;

namespace WorldEditor.Tests;

/// <summary>
/// A building made ready to print: one closed solid at the size asked, its thin parts thickened, what hangs in the air
/// left out, its rooms filled.
/// </summary>
public class PrintModelTests
{
    /// <summary>How the tests print: 1:100 and nothing under it.</summary>
    private static readonly PrintSettings Plain = new(100) { Base = false };

    private static PrintResult Make(ExportScene scene, PrintSettings settings)
    {
        var made = PrintModel.Make(scene, settings, null, TestContext.Current.CancellationToken)!;
        Assert.Equal(0, OpenSides(made.Mesh));
        Assert.Equal(0, Folds(made.Mesh));
        return made;
    }

    /// <summary>Whether a place on the printer's bed, in millimetres, is inside the print.</summary>
    private static bool IsIn(PrintResult made, Vector3 at) => new TriangleTree([.. made.Mesh.Triangles.Select(i => made.Mesh.Points[i])]).Inside(at);

    /// <summary>How much of a ball's surface faces more than 10 degrees away from where a ball's does (0..1).</summary>
    private static float Rough(SurfaceMesh mesh, Vector3 middle)
    {
        var (all, off) = (0f, 0f);
        foreach (int[] t in mesh.Triangles.Chunk(3))
        {
            var (a, b, c) = (mesh.Points[t[0]], mesh.Points[t[1]], mesh.Points[t[2]]);
            var face = Vector3.Cross(b - a, c - a);
            all += face.Length();
            off += Vector3.Dot(Vector3.Normalize(face), Vector3.Normalize((a + b + c) / 3 - middle)) < MathF.Cos(MathF.PI / 18) ? face.Length() : 0;
        }
        return off / all;
    }

    [Fact]
    public void PiecesThatRunIntoEachOtherAreOneSolid()
    {
        var made = Make(Of(Box(Vector3.Zero, new(2, 2, 2)), Box(new(1, 1, 1), new(3, 3, 3))), Plain);
        Assert.Equal(0, made.Loose);
        Assert.Equal(0, made.Thickened);
        // Two cubes of 2 cm, 1 cm of each in the other; the creases between them, seen from little, are filled a little.
        Assert.InRange(Volume(made.Mesh), 14500, 15500);
        Assert.InRange(made.Size.X, 29.5f, 30.5f);
    }

    [Fact]
    public void ItStandsOnTheBedInItsMiddleWithZUp()
    {
        var made = Make(Of(Box(new(10, 5, 10), new(14, 6, 12))), Plain);
        Assert.Equal(0, made.Mesh.Points.Min(p => p.Z), 3);
        Assert.Equal(0, made.Mesh.Points.Min(p => p.X) + made.Mesh.Points.Max(p => p.X), 2);
        Assert.InRange(made.Size.Z, 9.5f, 10.5f);
        Assert.InRange(made.Size.Y, 19.5f, 20.5f);
    }

    [Fact]
    public void ASheetGetsTheLeastThickness()
    {
        var made = Make(Of(Sheet(new(0, 0), new(2, 2), 1)), Plain with { Thickness = 1 });
        Assert.Equal(1, made.Thickened);
        Assert.InRange(made.Size.Z, 0.7f, 1.4f);
    }

    [Fact]
    public void WhatIsRoundIsSmooth()
    {
        var made = Make(Of(Ball(1)), Plain);
        Assert.InRange(made.Size.X, 19.5f, 20.5f);
        Assert.InRange(Rough(made.Mesh, new Vector3(0, 0, made.Size.Z / 2)), 0, 0.01f);
    }

    [Fact]
    public void ABaseGoesUnderItAndJoinsWhatStandsApart()
    {
        var two = Of(Box(Vector3.Zero, new(1, 1, 1)), Box(new(3, 0, 0), new(4, 1, 1)));
        Assert.Equal(1, Make(two, Plain).Loose);
        var made = Make(two, new PrintSettings(100));
        Assert.Equal(0, made.Loose);
        var said = PrintModel.SizeOf(two.Bounds()!.Value, new PrintSettings(100));
        Assert.Equal(46, said.X, 3);
        Assert.Equal(12, said.Z, 3);
        Assert.InRange((made.Size - said).Length(), 0, 1);
    }

    [Fact]
    public void TheBaseRisesToWhatStandsALittleOverIt()
    {
        var made = Make(Of(Box(Vector3.Zero, new(1, 1, 1)), Box(new(4, 0.6f, 0), new(5, 1.6f, 1))), new PrintSettings(100));
        Assert.Equal(0, made.Loose);
    }

    [Fact]
    public void ARailJustOverItsPostsIsJoinedToThem()
    {
        var posts = new[] { 0f, 2, 4 }.Select(x => Box(new(x, 0, 0), new(x + 0.3f, 2, 0.3f)));
        var made = Make(Of([.. posts, Box(new(0, 2.3f, 0), new(4.3f, 2.6f, 0.3f))]), new PrintSettings(50));
        Assert.Equal(0, made.Loose);
        // The first post goes up to the rail; between the posts it stays open.
        Assert.True(IsIn(made, new(-40, 0, 45)));
        Assert.False(IsIn(made, new(-20, 0, 45)));
    }

    [Fact]
    public void ALargePartOverNoGroundGetsAPlinth()
    {
        // A stair of a house on a hillside: 4 m long, 2 m over the base.
        var made = Make(Of(Box(Vector3.Zero, new(3, 3, 3)), Box(new(6, 2, 0), new(10, 3, 1))), new PrintSettings(100));
        Assert.Equal(0, made.Loose);
        Assert.True(IsIn(made, new(30, 10, 12)));
    }

    [Fact]
    public void WhatHangsInTheAirIsLeftOutUnlessItIsKept()
    {
        var scene = Of(Box(Vector3.Zero, new(3, 1, 3)), Box(new(1, 4, 1), new(2, 5, 2)));
        var left = Make(scene, new PrintSettings(100));
        var kept = Make(scene, new PrintSettings(100) { KeepLoose = true });
        Assert.Equal((1, 1), (left.Loose, kept.Loose));
        Assert.InRange(left.LargestLoose, 9.5f, 10.5f);
        Assert.InRange(left.Size.Z, 11, 13);
        Assert.InRange(kept.Size.Z, 51, 53);
    }

    [Fact]
    public void WhatIsUnderTheGroundIsCutOffByTheBase()
    {
        var scene = Of(Box(new(0, -2, 0), new(2, 1, 2)));
        Assert.InRange(Make(scene, new PrintSettings(100)).Size.Z, 11, 13);
        Assert.InRange(Make(scene, Plain).Size.Z, 29, 31);
    }

    [Fact]
    public void ARoomIsFilledAndItsDoorStaysANiche()
    {
        var made = Make(House(), Plain);
        // 60 x 60 x 33 mm in all. Its walls alone are about a third of that; the niche is a small part.
        Assert.InRange(Volume(made.Mesh), 0.85 * 118800, 0.99 * 118800);
        // Free just behind the door, solid by the far wall.
        Assert.False(IsIn(made, new(0, 22, 12)));
        Assert.True(IsIn(made, new(0, -20, 20)));
    }

    [Fact]
    public void RoomsStayEmptyWhenAsked()
    {
        var made = Make(House(), Plain with { EmptyRooms = true });
        // Its walls, floor and roof, and the box in it: about 40 of its 119 cm3.
        Assert.InRange(Volume(made.Mesh), 38000, 43000);
        Assert.False(IsIn(made, new(0, -20, 20)));
    }

    [Fact]
    public void AClosedRoomStaysEmptyTooButNotAGapBetweenPieces()
    {
        // A house without a door, a crate hanging in it, and by it two boards 1 mm apart, closed all round.
        var scene = Of(Box(new(0, 0, 0), new(4, 0.3f, 4)), Box(new(0, 3, 0), new(4, 3.3f, 4)), Box(new(0, 0, 0), new(0.3f, 3.3f, 4)), Box(new(3.7f, 0, 0), new(4, 3.3f, 4)),
            Box(new(0, 0, 0), new(4, 3.3f, 0.3f)), Box(new(0, 0, 3.7f), new(4, 3.3f, 4)), Box(new(1.5f, 1.3f, 1.5f), new(2, 1.8f, 2)),
            Box(new(4, 0, 0), new(4.3f, 3.3f, 4)), Box(new(4.4f, 0, 0), new(4.7f, 3.3f, 4)), Box(new(4, 0, 0), new(4.7f, 3.3f, 0.3f)), Box(new(4, 0, 3.7f), new(4.7f, 3.3f, 4)),
            Box(new(4, 0, 0), new(4.7f, 0.3f, 4)), Box(new(4, 3, 0), new(4.7f, 3.3f, 4)));
        var made = Make(scene, Plain with { EmptyRooms = true });
        Assert.Equal(1, made.Loose);
        // (The middle of the room is 3.5 mm left of the print's.)
        Assert.False(IsIn(made, new(-3.5f, 10, 8)));
        Assert.True(IsIn(made, new(20, 0, 15)));
        Assert.True(IsIn(Make(scene, Plain), new(-3.5f, 10, 8)));
    }

    [Fact]
    public void AHouseALittleOverTheBaseRestsOnIt()
    {
        // A floor 8 m wide 0.6 m up, held by one post in a corner, and a table as high, 1 m wide.
        var floor = Box(new(0, 0.6f, 0), new(8, 1, 8));
        var made = Make(Of(floor, Box(Vector3.Zero, new(0.3f, 1, 0.3f)), Box(new(11, 0.6f, 4), new(12, 1, 5)), Box(new(11, 0, 4), new(11.3f, 1, 4.3f))), new PrintSettings(100));
        // The base, 126 x 86 x 2 mm, the floor, 80 x 80 x 4, and most of the gap under it, 80 x 80 x 6.
        Assert.InRange(Volume(made.Mesh), 21672 + 25600 + 0.85 * 38400, 21672 + 25600 + 38400 + 1000);
        Assert.True(IsIn(made, new(-20, 0, 5)));
        Assert.True(IsIn(made, new(17, 0, 5)));
        // Under the table nothing.
        Assert.False(IsIn(made, new(55, -7, 5)));
    }

    [Fact]
    public void AnOpenShelterStaysOpen()
    {
        // A roof on four posts: all under it is seen.
        var made = Make(Of(Box(new(-3, 3, -3), new(3, 3.3f, 3)), Box(new(-3, 0, -3), new(-2.7f, 3, -2.7f)), Box(new(2.7f, 0, -3), new(3, 3, -2.7f)),
            Box(new(-3, 0, 2.7f), new(-2.7f, 3, 3)), Box(new(2.7f, 0, 2.7f), new(3, 3, 3))), Plain);
        Assert.InRange(Volume(made.Mesh), 10000, 14000);
    }

    [Fact]
    public void TheScaleForASizeGivesThatSize()
    {
        var bounds = (new Vector3(-4, -1, 0), new Vector3(6, 7, 5));
        foreach (bool flat in new[] { false, true })
        {
            var settings = new PrintSettings(1) { Base = flat };
            var size = PrintModel.SizeOf(bounds, settings with { Scale = PrintModel.ScaleFor(bounds, 150, settings) });
            Assert.Equal(150, MathF.Max(size.X, MathF.Max(size.Y, size.Z)), 2);
        }
    }

    [Fact]
    public void AVeryLargePrintSaysItIsThicker()
    {
        var made = PrintModel.Make(Of(Box(Vector3.Zero, new(1, 1, 30))), new PrintSettings(50) { Thickness = 0.4f, Base = false }, null, TestContext.Current.CancellationToken)!;
        Assert.InRange(made.Thickness, 1.2f, 1.3f);
    }

    [Fact]
    public void NothingIsNotPrintedAndAStopStopsIt()
    {
        Assert.Null(PrintModel.Make(new ExportScene("Empty", [], [], [], []), Plain, null, TestContext.Current.CancellationToken));
        Assert.ThrowsAny<OperationCanceledException>(() => PrintModel.Make(House(), Plain, null, new CancellationToken(true)));
    }

    [Fact]
    public void CutOutPartsOfATextureAreNotPrinted()
    {
        // A sheet whose texture is there in its left half only.
        var image = new ExportImage("half", 2, 1, [255, 255, 255, 255, 255, 255, 255, 0]);
        var scene = new ExportScene("Leaf", [image], [new ExportMaterial("leaf", Vector4.One, 0, 0.5f, true, false)], [new ExportMesh("leaf", [Sheet(new(0, 0), new(4, 2), 0)])],
            [new ExportObject("leaf", 0, Vector3.One, Quaternion.Identity, Vector3.Zero)]);
        Assert.InRange(Make(scene, Plain).Size.X, 19, 22);
    }
}
