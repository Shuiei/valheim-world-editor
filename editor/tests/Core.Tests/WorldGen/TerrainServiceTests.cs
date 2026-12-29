using TerrainEditor.Save;
using TerrainEditor.Terrain;
using ValheimGen;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The terrain's zone caches: <see cref="TerrainService.Warm"/> makes a zone's ground and paint mask in one generator
/// pass, the same as <see cref="TerrainService.BaseZone"/> and <see cref="TerrainService.BaseMask"/> make them apart; the
/// mask has the locations' cleared paint.
/// </summary>
[Collection("World files")]
public class TerrainServiceTests
{
    [Fact]
    public void WarmMakesTheGroundAndTheMaskInOnePass()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        var warmed = new TerrainService(world, null);
        warmed.Warm(3, -2);
        Assert.Equal(1, warmed.ZoneBuilds);
        float[] heights = warmed.BaseZone(3, -2), mask = warmed.BaseMask(3, -2);
        Assert.Equal(1, warmed.ZoneBuilds);
        // Warm again: both kept.
        warmed.Warm(3, -2);
        Assert.Equal(1, warmed.ZoneBuilds);
        var apart = new TerrainService(world, null);
        Assert.Equal(apart.BaseZone(3, -2), heights);
        Assert.Equal(apart.BaseMask(3, -2), mask);
        Assert.Equal(2, apart.ZoneBuilds);
    }

    [Fact]
    public void WarmMakesOnlyWhatIsMissing()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        var t = new TerrainService(world, null);
        float[] mask = t.BaseMask(0, 0);
        t.Warm(0, 0);
        Assert.Equal(2, t.ZoneBuilds);
        Assert.Same(mask, t.BaseMask(0, 0));
        float[] heights = t.BaseZone(1, 0);
        t.Warm(1, 0);
        Assert.Equal(4, t.ZoneBuilds);
        Assert.Same(heights, t.BaseZone(1, 0));
        Assert.Equal(4, t.ZoneBuilds);
    }

    [Fact]
    public void WarmGivesThePlayersModifiersToTheGroundAndTheMaskAsReadingThemDoes()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        var plain = new TerrainService(world, null);
        const int Centre = 32 * 65 + 32;
        float generated = plain.BaseZone(3, -2)[Centre];
        // The hoe's raise at the zone's centre, a metre above the ground: it levels half a metre above that.
        var mods = new TerrainModifiers([new PlacedObject(StableHash.Of("raise"), 0, new System.Numerics.Vector3(3 * 64, generated + 1, -2 * 64), System.Numerics.Vector3.Zero, 0)]);
        var warmed = new TerrainService(world, mods);
        warmed.Warm(3, -2);
        float[] heights = warmed.BaseZone(3, -2);
        Assert.True(heights[Centre] > generated + 1);
        Assert.Equal(new TerrainService(world, mods).BaseZone(3, -2), heights);
        Assert.Equal(new TerrainService(world, mods).BaseMask(3, -2), warmed.BaseMask(3, -2));
        Assert.Equal(1, warmed.ZoneBuilds);
    }

    [Fact]
    public void ThePlayersModifiersMoveTheGameWindowForSavedEdits()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        Assert.Null(new TerrainService(world, null).HoldZone(3, -2));
        const int Centre = 32 * 65 + 32;
        float generated = new TerrainService(world, null).BaseZone(3, -2)[Centre];
        var mods = new TerrainModifiers([new PlacedObject(StableHash.Of("raise"), 0, new System.Numerics.Vector3(3 * 64, generated + 1, -2 * 64), System.Numerics.Vector3.Zero, 0)]);
        foreach (bool warm in new[] { false, true })
        {
            var t = new TerrainService(world, mods);
            if (warm)
            {
                t.Warm(3, -2);
            }
            float raised = t.BaseZone(3, -2)[Centre];
            float[] hold = Assert.IsType<float[]>(t.HoldZone(3, -2));
            // The window sits on the ground before the raise: the raise's height below the ground it made.
            Assert.Equal(generated - raised, hold[Centre], 3);
            // A saved edit of +8 m shows 8 m above the ground before the raise, as the game holds it, not 8 m above the raise.
            var edit = new TerrainEditor.Editing.ZoneEdit(3, -2);
            edit.Modified[Centre] = true;
            edit.Level[Centre] = 8f;
            Assert.Equal(generated + 8f, edit.HeightAt(Centre, raised, hold[Centre]), 3);
        }
    }

    [Fact]
    public void RebasedOntoAnotherWindowAZoneShowsTheSameGround()
    {
        // A level of 8 m held 1 m lower (hold -1) shows 7 m above base 1 with a 20 m lift: 28. Moved onto base 12 with
        // hold 8, the lift takes both differences.
        var edit = new TerrainEditor.Editing.ZoneEdit(0, 0);
        edit.Modified[0] = true;
        edit.Level[0] = 8f;
        edit.Lift[0] = 20f;
        float[] from = new float[65 * 65], to = new float[65 * 65], holdFrom = new float[65 * 65], holdTo = new float[65 * 65];
        from[0] = 1f;
        holdFrom[0] = -1f;
        to[0] = 12f;
        holdTo[0] = 8f;
        float shown = edit.HeightAt(0, from[0], holdFrom[0]);
        Assert.Equal(28f, shown, 3);
        edit.Rebase(from, to, holdFrom, holdTo);
        Assert.Equal(shown, edit.HeightAt(0, to[0], holdTo[0]), 3);
    }

    [Fact]
    public void TheMaskHasALocationsClearedPaintWithinItsRadiusOnly()
    {
        using var w = new TempWorld();
        WorldSave world = w.Load();
        // Eikthyr's altar (dirt over 4.14 m) at vertex 37, 34 of zone 3, -2.
        var altar = new PlacedObject(0, StableHash.Of("Eikthyrnir"), new System.Numerics.Vector3(3 * 64 + 5, 40, -2 * 64 + 2), System.Numerics.Vector3.Zero, 0);
        var mods = new TerrainModifiers([altar]);
        float[] bare = new TerrainService(world, null).BaseMask(3, -2);
        float[] painted = new TerrainService(world, mods).BaseMask(3, -2);
        for (int i = 0; i < 65; i++)
        {
            for (int j = 0; j < 65; j++)
            {
                int o = (i * 65 + j) * 4;
                float d = MathF.Sqrt((j - 37) * (j - 37) + (i - 34) * (i - 34));
                if (d > 4.14f)
                {
                    Assert.Equal(bare[o..(o + 4)], painted[o..(o + 4)]);
                }
                else
                {
#pragma warning disable S1244 // Exactly 1 is ground already all dirt.
                    Assert.True(painted[o] > bare[o] || bare[o] == 1f, $"vertex {j}, {i} has no dirt");
#pragma warning restore S1244
                    Assert.Equal(bare[o + 3], painted[o + 3]);
                }
            }
        }
        Assert.Equal(1f, painted[(34 * 65 + 37) * 4]);
        // Warm paints the same.
        var warmed = new TerrainService(world, mods);
        warmed.Warm(3, -2);
        Assert.Equal(painted, warmed.BaseMask(3, -2));
        Assert.Equal(1, warmed.ZoneBuilds);
    }
}
