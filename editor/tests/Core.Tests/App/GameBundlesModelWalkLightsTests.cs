using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// The point lights read with a prefab's model (GameBundles.ModelWalk.WalkLights): placed, those a fire shows while it
/// burns counted though the prefab has them off, and the others that do not shine left out.
/// </summary>
public class GameBundlesModelWalkLightsTests
{
    /// <summary>The model of a prefab built so.</summary>
    private static GameBundles.Model Model(TestGame game, Action<PrefabNode> build)
    {
        game.Bundle("b_lamp").Prefab("Lamp", build);
        game.Save();
        return game.Bundles().LoadModel("Lamp", false)!;
    }

    /// <summary>A child that is off in the prefab, with a light of this range.</summary>
    private static PrefabNode Off(PrefabNode r, string name, double range) => r.Child(name, c =>
    {
        c.Active = false;
        c.Light((1, 1, 1), 1, range);
    });

    /// <summary>A fire's script, showing these objects while it burns.</summary>
    private static void Fire(PrefabNode r, long shown, long high, long low) =>
        r.Mono("Fireplace", new Fields { ["m_enabledObject"] = Fields.Ref(shown), ["m_enabledObjectHigh"] = Fields.Ref(high), ["m_enabledObjectLow"] = Fields.Ref(low) },
            fields: [Ref("m_enabledObject"), Ref("m_enabledObjectHigh"), Ref("m_enabledObjectLow")]);

    [Fact]
    public void ALightIsPlacedWithItsColourIntensityAndReach()
    {
        using var game = new TestGame();
        var model = Model(game, r => r.Child("pole", p =>
        {
            p.Position = (0, 1, 0);
            p.Child("bulb", c =>
            {
                c.Position = (0.5, 1, 2);
                c.Light((1, 0.5, 0.25), 1.5, 15);
            });
        }));
        var light = Assert.Single(model.Lights);
        Assert.Equal([0.5f, 2f, 2f], light.Position);
        Assert.Equal([1f, 0.5f, 0.25f], light.Color);
        Assert.Equal((1.5f, 15f), (light.Intensity, light.Range));
        Assert.Empty(model.Parts);
    }

    [Fact]
    public void OnlyPointLightsThatAreOnShine()
    {
        using var game = new TestGame();
        Assert.Empty(Model(game, r =>
        {
            Off(r, "off", 5);
            r.Child("spot", c => c.Light((1, 1, 1), 1, 5, type: 0));
            r.Child("disabled", c => c.Light((1, 1, 1), 1, 5, enabled: false));
            r.Child("no reach", c => c.Light((1, 1, 1), 1, 0));
            r.Child("no light", c => c.Light((1, 1, 1), 0, 5));
        }).Lights);
    }

    [Fact]
    public void AFireShinesAsWhenItBurnsWell()
    {
        using var game = new TestGame();
        var model = Model(game, r =>
        {
            // Both levels are under what it shows while it burns, the low one on in the prefab.
            PrefabNode high = null!, low = null!;
            var shown = r.Child("_enabled", e =>
            {
                e.Active = false;
                high = Off(e, "_enabled_high", 10);
                low = e.Child("_enabled_low", c => c.Light((1, 1, 1), 1, 2.5));
            });
            Fire(r, shown.Go, high.Go, low.Go);
            Off(r, "smoke", 3);
        });
        Assert.Equal(10, Assert.Single(model.Lights).Range);
    }

    [Fact]
    public void AFireWithOneLevelShinesWithIt()
    {
        using var game = new TestGame();
        // No high level: the low one is all it has. And a script of another kind shows nothing.
        var model = Model(game, r =>
        {
            Fire(r, 0, 0, r.Child("low", c => c.Light((1, 1, 1), 1, 4)).Go);
            r.Mono("Smelter", new Fields { ["m_enabledObject"] = Fields.Ref(Off(r, "working", 6).Go) }, fields: [Ref("m_enabledObject")]);
        });
        Assert.Equal(4, Assert.Single(model.Lights).Range);
    }

    [Fact]
    public void TheWornAndBrokenLooksGiveNoLight()
    {
        using var game = new TestGame();
        var model = Model(game, r =>
        {
            var fresh = r.Child("new", c => c.Light((1, 1, 1), 1, 6));
            var worn = r.Child("worn", c => c.Light((1, 1, 1), 1, 7));
            var broken = r.Child("broken", c => c.Light((1, 1, 1), 1, 8));
            r.Mono("WearNTear", new Fields { ["m_new"] = Fields.Ref(fresh.Go), ["m_worn"] = Fields.Ref(worn.Go), ["m_broken"] = Fields.Ref(broken.Go) });
        });
        Assert.Equal(6, Assert.Single(model.Lights).Range);
    }
}
