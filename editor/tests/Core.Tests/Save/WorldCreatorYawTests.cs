using TerrainEditor.Save;
using ValheimGen;
using Xunit;
using Rnd = ValheimGen.UnityEngine.Random;
using Vector3 = System.Numerics.Vector3;

namespace WorldEditor.Tests;

/// <summary>
/// The turn a spawned location gets (WorldCreator.Yaw): down the slope under it when its kind asks, else a random
/// multiple of 22.5° from the zone's seed when its kind asks, else none.
/// </summary>
public class WorldCreatorYawTests
{
    /// <summary>The turn, with the shared Unity random put back as it was (the creator's caller does the same).</summary>
    private static float Yaw(LocationRule rule, TerrainService terrain, Vector3 at, int zoneSeed)
    {
        var was = Rnd.State;
        try
        {
            return PrivateMember.Call<float>(typeof(WorldCreator), "Yaw", null, rule, terrain, at, zoneSeed);
        }
        finally
        {
            Rnd.State = was;
        }
    }

    [Fact]
    public void TheTurnFollowsTheKindsRule()
    {
        using var w = new TempWorld();
        var terrain = new TerrainService(w.Load());
        var at = new Vector3(10f, 0f, 20f);

        Assert.Equal(0f, Yaw(new LocationRule(), terrain, at, 5));

        // Random: a multiple of 22.5° below 360, the same for the same zone seed, and taken from the seed.
        float random = Yaw(new LocationRule { RandomRotation = 1 }, terrain, at, 5);
        Assert.InRange(random, 0f, 337.5f);
        Assert.Equal(0f, random % 22.5f);
        Assert.Equal(random, Yaw(new LocationRule { RandomRotation = 1 }, terrain, at, 5));
        Assert.Contains(Enumerable.Range(0, 64), seed => Yaw(new LocationRule { RandomRotation = 1 }, terrain, at, seed) != random);

        // Down the slope: in steps of 22.5°, as the random turn; one that changes with the ground; the slope wins over the random turn.
        var downhill = new LocationRule { SlopeRotation = 1, ExteriorRadius = 20f };
        float slope = Yaw(new LocationRule { SlopeRotation = 1, RandomRotation = 1, ExteriorRadius = 20f }, terrain, at, 5);
        Assert.Equal(slope, Yaw(downhill, terrain, at, 5));
        Assert.InRange(slope, 0f, 337.5f);
        Assert.Equal(0f, slope % 22.5f);
        var spots = Enumerable.Range(0, 32).Select(i => new Vector3(at.X + (i * 7f), 0f, at.Z - (i * 5f))).ToList();
        Assert.Contains(spots, spot => Yaw(downhill, terrain, spot, 5) != slope);
        // Ahead is lower than behind, everywhere on this hillside.
        Assert.All(spots, spot =>
        {
            float turn = Yaw(downhill, terrain, spot, 5) * MathF.PI / 180f;
            var ahead = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn)) * 20f;
            Assert.True(Height(terrain, spot + ahead) < Height(terrain, spot - ahead), $"{spot} faces up the slope");
        });
        // A kind of no size sees no slope: the game looks for it within the kind's radius.
        Assert.Equal(0f, Yaw(new LocationRule { SlopeRotation = 1, RandomRotation = 1 }, terrain, at, 5));
    }

    /// <summary>The generated ground's height at the grid point nearest a place.</summary>
    private static float Height(TerrainService terrain, Vector3 at)
    {
        var (zx, zz) = ChunkMath.SectorOf(at.X, at.Z);
        int ix = (int)MathF.Round(at.X - (zx * 64f - 32f)), iz = (int)MathF.Round(at.Z - (zz * 64f - 32f));
        return terrain.BaseZone(zx, zz)[iz * 65 + ix];
    }

    [Fact]
    public void ACardinalTurnIsAQuarterDrawnFromTheZonesSeed()
    {
        static float Cardinal(int zoneSeed)
        {
            var was = Rnd.State;
            try
            {
                return PrivateMember.Call<float>(typeof(WorldCreator), "CardinalYaw", null, zoneSeed);
            }
            finally
            {
                Rnd.State = was;
            }
        }
        float[] turns = [.. Enumerable.Range(1, 50).Select(Cardinal)];

        Assert.Equal([0f, 90f, 180f, 270f], turns.Distinct().Order());
        Assert.Equal(turns, Enumerable.Range(1, 50).Select(Cardinal));
    }
}
