using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Copies made with no world or edit session open, and with them: which objects go, what they are called and copied
/// from, the paint that goes with the ground, and the builders taken out.
/// </summary>
public class CopyDataEdgesTests
{
    private const int Unknown = 12345;
    private static readonly int Beech = StableHash.Of("Beech1"), Wall = StableHash.Of("woodwall");

    /// <summary>The test's kinds by name; null for one it does not know.</summary>
    private static string? NameOf(int prefab) => prefab == Beech ? "Beech1" : prefab == Wall ? "woodwall" : null;

    /// <summary>A thing of this kind at world point (x, y, z).</summary>
    private static WorldScene.Thing T(int id, int prefab, float x, float y, float z, bool piece = false) => new(id, prefab, new Vector3(x, y, z), Vector3.Zero, 1, piece);

    [Fact]
    public void ThingsAreCopiedWithNoWorldOpenAndOnlyThoseItCanMakeWithOne()
    {
        // No world: every thing that is there goes, one of an unknown kind by its number.
        var s = TestScenes.FlatScene(T(7, Beech, 5, 36, 5), T(-3, Unknown, 9, 35, 5), T(8, Beech, 20, 35, 20) with { Gone = true });
        var c = CopyData.FromThings(s, [0, 1, 2], NameOf, (_, _) => 35)!;
        Assert.Equal([0, 1], c.Taken);
        Assert.Equal([("Beech1", 7), ("12345", null)], c.Objects.Select(o => (o.Name, o.SourceId)));
        Assert.Equal([1f, 0], c.Objects.Select(o => o.Dy));
        Assert.Equal(new Vector3(7, 35, 5), c.Middle);
        // No piece: no ground goes with them.
        Assert.True(float.IsNaN(Assert.Single(c.Rel)));
        Assert.Null(CopyData.FromThings(s, [2], NameOf, (_, _) => 35));

        // An edit session of a world: not the kind the world cannot make; a piece takes the ground under it.
        var session = TestScenes.Flat(2, T(7, Beech, 5, 31, 5), T(9, Unknown, 9, 30, 5), T(8, Wall, 12, 30, 5, piece: true));
        c = CopyData.FromThings(session.Scene, [0, 1, 2], NameOf, (_, _) => 30)!;
        Assert.Equal([0, 2], c.Taken);
        Assert.Equal([true, false], c.Objects.Select(o => o.Follow));
        Assert.True(c.W > 1);
        Assert.Contains(0f, c.Rel);
    }

    [Fact]
    public void AnAreasCopyCarriesItsPaintAndTheThingsItCanMake()
    {
        var g = new Ground(65, 65, 0, 0, 1);
        Array.Fill(g.Base, 35f);
        const int Painted = 25 * 65 + 25;
        g.StartPaint(Painted);
        (g.Paint[Painted * 4], g.Paint[Painted * 4 + 3]) = (1, 1);
        // Grid point (25, 25) is world -7, -7.
        var s = TestScenes.FlatScene(T(1, Wall, -7, 35, -7, piece: true), T(2, Unknown, -5, 35, -5));
        var c = CopyData.FromArea(AreaBoxes.Box(20, 20, 30, 30), g, s, [0, 1], NameOf)!;
        Assert.Equal(["woodwall", "12345"], c.Objects.Select(o => o.Name));
        int x0 = (int)(c.Middle.X + 32 - (c.W - 1) / 2f), z0 = (int)(c.Middle.Z + 32 - (c.H - 1) / 2f), i = (25 - z0) * c.W + 25 - x0;
        Assert.Equal([1f, 0, 0, 1], c.Pnt.AsSpan(i * 4, 4).ToArray());
        // Its neighbour has ground and no paint of its own.
        Assert.Equal(0, c.Rel[i + 1], 3);
        Assert.Equal([-1f, -1, -1, -1], c.Pnt.AsSpan((i + 1) * 4, 4).ToArray());

        // An open world cannot make the unknown kind.
        var session = TestScenes.Flat(1, T(1, Wall, -7, 30, -7, piece: true), T(2, Unknown, -5, 30, -5));
        c = CopyData.FromArea(AreaBoxes.Box(20, 20, 30, 30), session.Ground, session.Scene, [0, 1], NameOf)!;
        Assert.Equal([0], c.Taken);
        Assert.Equal("woodwall", Assert.Single(c.Objects).Name);
        Assert.Null(CopyData.FromArea(new AreaTool(), session.Ground, session.Scene, [0], NameOf));
    }

    [Fact]
    public void ACopysBuildersAreTakenOutAndNothingElse()
    {
        var other = new ObjectField("ints", 5, "1");
        static CopyData.Obj Piece(params ObjectField[]? data) => new(Wall, "woodwall", 0, 0, 0, Vector3.Zero, 0, null, Data: data);
        var c = new CopyData
        {
            W = 1,
            H = 1,
            Rel = [float.NaN],
            Wt = [0f],
            Pnt = [-1f, -1, -1, -1],
            Objects = [Piece(null), Piece(new ObjectField("longs", ObjectField.CreatorKey, "42"), other), Piece(ObjectField.NoBuilder, other)],
            Poly = [],
        };
        var kept = c.WithoutBuilders();
        Assert.Null(kept.Objects[0].Data);
        Assert.Equal([other], kept.Objects[1].Data!);
        // Built by nobody is kept: the game takes the piece for a ruin's.
        Assert.Equal([ObjectField.NoBuilder, other], kept.Objects[2].Data!);
    }
}
