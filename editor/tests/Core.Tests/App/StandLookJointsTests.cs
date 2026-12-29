using TerrainEditor.App;
using Xunit;
using static TerrainEditor.App.GameBundles;

namespace WorldEditor.Tests;

/// <summary>
/// The joint an armour stand's slot hangs an item from (StandLook.OnArmourStand): the hands and the head by the slot,
/// the back by the item's type and the side of the back the slot is.
/// </summary>
public class StandLookJointsTests
{
    private static readonly string[] JointNames =
        ["leftHand", "rightHand", "helmet", "body", "backShield", "backMelee", "backTool", "backBow", "backAtgeir", "backTwohandedMelee"];

    /// <summary>
    /// The joint an item of this type goes to in a slot of this part of the player's look: a stand with each joint its
    /// place in the list out along x; null for none.
    /// </summary>
    private static string? JointOf(int slot, int itemType)
    {
        var joints = JointNames.Select((name, i) => (name, Matrix.Trs(i, 0, 0, 0, 0, 0, 1, 1, 1, 1))).ToDictionary(j => j.name, j => j.Item2);
        var held = new HeldModel(new Model("item", [], [1, 1, 1]), [0, 0, 0], [0, 0, 0, 1], [1, 1, 1], false, 0, [], null);
        return StandLook.OnArmourStand(new StandPoints(null, 0, [slot], joints), held, 0, itemType) is { } at ? JointNames[(int)at[3]] : null;
    }

    [Theory]
    [InlineData(0, 3, "leftHand")]
    [InlineData(1, 3, "rightHand")]
    [InlineData(6, 6, "helmet")]
    [InlineData(9, 6, "helmet")]
    [InlineData(10, 6, "helmet")]
    [InlineData(5, 7, null)]
    // The back's two sides: a torch is a tool on the left and a weapon on the right.
    [InlineData(2, 15, "backTool")]
    [InlineData(3, 15, "backMelee")]
    [InlineData(2, 3, "backMelee")]
    [InlineData(2, 4, "backBow")]
    [InlineData(2, 5, "backShield")]
    [InlineData(3, 14, "backTwohandedMelee")]
    [InlineData(3, 22, "backTwohandedMelee")]
    [InlineData(3, 19, "backTool")]
    [InlineData(3, 20, "backAtgeir")]
    [InlineData(3, 1, null)]
    public void AnItemHangsFromItsSlotsJoint(int slot, int itemType, string? joint) => Assert.Equal(joint, JointOf(slot, itemType));
}
