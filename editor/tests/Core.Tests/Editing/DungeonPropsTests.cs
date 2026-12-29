using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// How the dungeons' hangings go on a wall: a long cloth only in rooms tall enough for it, and nothing for a prop that
/// is not a hanging; and how a prop is turned so its front faces the room.
/// </summary>
public class DungeonPropsTests
{
    [Fact]
    public void ALongClothHangsOnlyInATallRoom()
    {
        Assert.Equal((-0.25f, 0.1f, 0f), DungeonProps.Hanging("cloth_hanging_long", 10));
        Assert.Null(DungeonProps.Hanging("cloth_hanging_long", 4));
        // A banner goes just under the ceiling.
        Assert.Equal((9.9f, 0.2f, 90f), DungeonProps.Hanging("piece_banner01", 10));
        Assert.Null(DungeonProps.Hanging("Beech1", 10));
    }

    // Turned so its front faces the way asked: back from the side its front is on.
    [Theory]
    [InlineData("piece_chest_wood", 0)]
    [InlineData("prop_chest_warderobe", -180)]
    [InlineData("piece_walltorch", -90)]
    [InlineData("smelter", -90)]
    [InlineData("Beech1", 0)]
    public void APropIsTurnedByItsFront(string prefab, float turn) => Assert.Equal(turn, DungeonProps.Turn(prefab));

    [Fact]
    public void OnlyTheEvilStatueStandsAheadOfItsSpot()
    {
        Assert.Equal(0.16f, DungeonProps.Ahead("StatueEvil"));
        Assert.Equal(0, DungeonProps.Ahead("StatueThor"));
    }
}
