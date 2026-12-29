using System.Numerics;
using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The furniture of generated dungeons stands with its front to the room (PieceFronts): a torch or a wardrobe against a wall
/// does not look at that wall.
/// </summary>
public class DungeonDresserFrontsTests
{
    /// <summary>The way a placed object's front faces in the world.</summary>
    private static Vector3 Front(DungeonGen.Item i)
    {
        var (sin, cos) = MathF.SinCos(PieceFronts.Of(i.Prefab)!.Value * MathF.PI / 180);
        return Vector3.Transform(new Vector3(sin, 0, cos), i.Rotation);
    }

    /// <summary>Whether a world point is between the walls of a room.</summary>
    private static bool InRoom(DungeonDresser.Frame f, Vector3 p)
    {
        var at = p - f.W(0, 0, 0);
        return MathF.Abs(Vector3.Dot(at, f.W(1, 0, 0) - f.W(0, 0, 0))) < f.HalfA && MathF.Abs(Vector3.Dot(at, f.W(0, 1, 0) - f.W(0, 0, 0))) < f.HalfD;
    }

    [Fact]
    public void AWardrobeAtAWallFacesTheRoom()
    {
        for (int seed = 1; seed <= 5; seed++)
        {
            var room = DungeonDresserSupport.ClearRoom("Crypt", farEndClear: true);
            var (dresser, o) = DungeonDresserInstance.Of(room, seed);
            PrivateCall.Instance(dresser, "Quarters", room.Frame);

            var wardrobe = Assert.Single(o.Items, i => i.Prefab == "prop_chest_warderobe");
            // Against the far wall or a side one: a step ahead of it is in the room, a step behind it past the wall.
            Assert.True(InRoom(room.Frame, wardrobe.Position + Front(wardrobe) * 2), $"a wardrobe facing the wall in seed {seed}");
            Assert.False(InRoom(room.Frame, wardrobe.Position - Front(wardrobe) * 2), $"a wardrobe off the wall in seed {seed}");
        }
    }

    [Fact]
    public void AStatueFacesTheWayAskedAndTheEvilOneStandsAhead()
    {
        var room = DungeonDresserSupport.ClearRoom("Crypt");
        var f = room.Frame;
        var way = Vector3.Normalize(f.W(1, 0, 0) - f.W(0, 0, 0));
        foreach (var (statue, ahead) in new[] { ("StatueThor", 0f), ("StatueEvil", 0.16f) })
        {
            var (dresser, o) = DungeonDresserInstance.Of(room);
            PrivateCall.Instance(dresser, "Face", f, statue, f.W(0, 0, 1), 90f, null!);

            var item = Assert.Single(o.Items);
            Assert.Equal(1, Vector3.Dot(Front(item), way), 3);
            Assert.Equal(0, Vector3.Distance(f.W(0, 0, 1) + way * ahead, item.Position), 3);
        }
    }
}
