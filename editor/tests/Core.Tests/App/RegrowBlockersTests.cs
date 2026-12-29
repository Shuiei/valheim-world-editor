using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// What stands in the vegetation's way (Regrow.Blockers), seen from straight above, and the colliders it is told by.
/// </summary>
public class RegrowBlockersTests
{
    [Fact]
    public void AFloorCoversTheGroundUnderItWhereverItIsTurned()
    {
        var blockers = new Regrow.Blockers();
        blockers.Add("wood_floor", new Vector3(10f, 35f, 20f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f));
        Assert.True(blockers.Covers(10f, 20f));
        // Turned an eighth: its corner reaches 1.4 m along the axes, its sides less along the diagonals.
        Assert.True(blockers.Covers(11.3f, 20f));
        Assert.False(blockers.Covers(11.2f, 21.2f));
        Assert.False(blockers.Covers(13f, 20f));
    }

    [Fact]
    public void AThingWithNoColliderKnownIsInNoOnesWay()
    {
        var blockers = new Regrow.Blockers();
        blockers.Add("no_such_prefab", Vector3.Zero, Quaternion.Identity);
        Assert.False(blockers.Covers(0f, 0f));
    }

    [Fact]
    public void TheVegetationsCollidersAreReadWithItsRules()
    {
        var solids = Solids.Read("""[{"prefab":"Tree","solid":[["s",0,1,0,0.5]]},{"prefab":"Tree","solid":[]},{"prefab":"Grass"}]""");
        Assert.Equal(new Hammer.Sphere(new Vector3(0, 1, 0), 0.5f), Assert.Single(solids["Tree"]));
        Assert.DoesNotContain("Grass", solids.Keys);
    }

    [Fact]
    public void ACollidersHullReachesAllOfIt()
    {
        var (points, radius) = Hammer.Hull(new Hammer.Box(new Vector3(1, 0, 0), new Vector3(1, 2, 3), Quaternion.Identity));
        Assert.Equal((new Vector3(0, -2, -3), new Vector3(2, 2, 3), 0f), (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max), radius));
        Assert.Equal(0.5f, Hammer.Hull(new Hammer.Capsule(Vector3.Zero, Vector3.UnitY, 0.5f)).Radius);
        Assert.Equal(2f, Hammer.Hull(new Hammer.Sphere(Vector3.Zero, 2f)).Radius);
        Assert.Equal(3, Hammer.Hull(new Hammer.Mesh(false, [Vector3.Zero, Vector3.UnitX, Vector3.UnitZ], [0, 1, 2])).Points.Length);
    }
}
