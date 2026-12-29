using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

using static WorldEditor.Tests.GameBundlesTestAssets;
using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// Stands and held items with something missing (GameBundles.LoadStandPoints, LoadHeld): a joint nowhere under the
/// stand, a stand without its equipment script or body, a prefab the bundles do not hold, scripts without the fields a
/// newer game has, and the "attachobj" child an item stand draws in the attach child's place.
/// </summary>
public class GameBundlesStandGapsTests
{
    /// <summary>An armour stand of one slot whose equipment script has these references; none: no such script.</summary>
    private static void ArmourStand(TestBundle b, string name, Func<PrefabNode, Fields>? equipment) => b.Prefab(name, r =>
    {
        r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
        long vis = equipment != null ? r.Mono("VisEquipment", equipment(r)) : 0;
        r.Mono("ArmorStand", new Fields { ["m_slots"] = new List<Fields> { new() { ["m_slot"] = 4 } }, ["m_visEquipment"] = Fields.Ref(vis), ["m_poseCount"] = 1 });
    });

    [Fact]
    public void JointsThatAreNotUnderTheStandAreLeftOut()
    {
        using var game = new TestGame();
        var b = game.Bundle("stands");
        long elsewhere = 0;
        b.Prefab("Post", r => elsewhere = r.Child("hook").Tr);
        ArmourStand(b, "NoScript", null);
        ArmourStand(b, "Broken", r => new Fields
        {
            ["m_helmet"] = Fields.Ref(4242),
            ["m_leftHand"] = Fields.Ref(elsewhere),
            ["m_rightHand"] = Fields.Ref(r.Child("hand", h => h.Position = (0, 2, 0)).Tr),
            ["m_bodyModel"] = Fields.Ref(4243),
        });
        var bundles = SavedGameBundles.Of(game);

        var none = bundles.LoadStandPoints("NoScript")!;
        Assert.Equal([4], none.Slots);
        Assert.Empty(none.Joints);
        // Neither the helmet nor the body are there, and the left hand is another prefab's.
        var (name, hand) = Assert.Single(bundles.LoadStandPoints("Broken")!.Joints);
        Assert.Equal(("rightHand", 2f), (name, hand[7]));
    }

    [Fact]
    public void AnItemStandWithoutAnOrientationHangsAsTheFirst()
    {
        using var game = new TestGame();
        game.Bundle("stands").Prefab("itemstand", r =>
        {
            r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
            r.Mono("ItemStand", new Fields { ["m_attachOther"] = Fields.Ref(0) }, fields: [Ref("m_attachOther"), List("m_supportedTypes", Of("int", "data"))]);
        });
        var stand = SavedGameBundles.Of(game).LoadStandPoints("itemstand")!;
        Assert.Equal(1, stand.Orientation);
        Assert.Null(stand.Attach);
        Assert.Null(stand.Slots);
    }

    [Fact]
    public void AnItemStandDrawsTheAttachObject()
    {
        using var game = new TestGame();
        var b = game.Bundle("items");
        long quad = Quad("quad").Add(b), mat = TestAssets.Material(b, "paint");
        void Draw(PrefabNode c) => c.Renderer(Fields.Ref(quad), [Fields.Ref(mat)]);
        b.Prefab("Horn", r =>
        {
            r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
            // Fields of an item from before stands had offsets.
            r.Mono("ItemDrop", new Fields { ["m_itemData"] = new Fields { ["m_shared"] = new Fields { ["m_itemType"] = 5 } } },
                fields: [Struct("ItemData", "m_itemData", Struct("SharedData", "m_shared", Of("int", "m_itemType")))]);
            r.Child("attach", c =>
            {
                c.Position = (0, 0.3, 0);
                c.Child("strap", Draw);
                c.Child("attachobj", o => o.Child("horn", h =>
                {
                    h.Position = (0, 0.7, 0);
                    Draw(h);
                }));
            });
        });
        b.Prefab("Prop", r => r.Child("attach", Draw));
        var bundles = SavedGameBundles.Of(game);

        // On a stand, only what is under "attachobj", placed as the attach child; in a hand, all of the attach child.
        var stand = bundles.LoadHeld("Horn", GameBundles.HeldUse.Stand)!;
        Assert.Equal(0.7f, Assert.Single(stand.Model.Parts).Matrix[7]);
        Assert.Equal([0f, 0.3f, 0f], stand.Position);
        Assert.Equal(0f, stand.ScaleByQuality);
        Assert.Empty(stand.Offsets);
        Assert.Equal(2, bundles.LoadHeld("Horn", GameBundles.HeldUse.Hand)!.Model.Parts.Count);

        // Without an item script: its model, and nothing said of its placing.
        var prop = bundles.LoadHeld("Prop", GameBundles.HeldUse.Stand)!;
        Assert.Single(prop.Model.Parts);
        Assert.Equal((0f, 0), (prop.ScaleByQuality, prop.Offsets.Count));
    }

    [Fact]
    public void APrefabTheIndexNamesButNoBundleHoldsHasNothing()
    {
        using var game = new TestGame();
        game.Bundle("stands").Prefab("Post", r => r.Mono("ZNetView", new Fields { ["m_persistent"] = true }));
        game.Save();
        string cache = Path.Combine(game.Root, "index.json");
        Assert.Equal(["Post"], game.Bundles(cache).Index.Keys);
        File.WriteAllText(cache, File.ReadAllText(cache).Replace("\"Post\":", "\"Ghost\":\"stands:4242\",\"Post\":", StringComparison.Ordinal));
        var bundles = game.Bundles(cache);

        Assert.Contains("Ghost", bundles.Index.Keys);
        Assert.Null(bundles.LoadStandPoints("Ghost"));
        Assert.Null(bundles.LoadHeld("Ghost", GameBundles.HeldUse.Stand));
    }
}
