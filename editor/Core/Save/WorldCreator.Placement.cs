using System.Numerics;
using Rnd = ValheimGen.UnityEngine.Random;

namespace TerrainEditor.Save;

public static partial class WorldCreator
{
    /// <summary>
    /// The turn (degrees about the vertical) the game gives a location it spawns: facing down the slope under it when its
    /// kind asks (<see cref="DownhillYaw"/>), else a random multiple of 22.5° when its kind asks, else none. The game
    /// draws from whatever its random generator is at then, so no two runs of it agree; the editor draws from the zone's
    /// seed, so its own always do. Rolled on the shared Unity random, which the caller puts back.
    /// </summary>
    private static float Yaw(ValheimGen.LocationRule rule, ValheimGen.TerrainService terrain, Vector3 at, int zoneSeed)
    {
        if (rule.SlopeRotation == 0 && rule.RandomRotation == 0)
        {
            return 0f;
        }
        Rnd.InitState(zoneSeed);
        return rule.SlopeRotation != 0 ? DownhillYaw(terrain, at, rule.ExteriorRadius) : Rnd.Range(0, 16) * YawStep;
    }

    /// <summary>The step a location's turn is rounded to, degrees.</summary>
    private const float YawStep = 22.5f;

    /// <summary>
    /// The way down round a point (ZoneSystem.GetTerrainDelta): from the highest to the lowest of ten random spots within
    /// a radius, as a turn from 0 to 360° rounded to 22.5°; 0 on flat ground.
    /// </summary>
    private static float DownhillYaw(ValheimGen.TerrainService terrain, Vector3 at, float radius)
    {
        Vector3 low = at with { Y = float.MaxValue }, high = at with { Y = float.MinValue };
        for (int i = 0; i < 10; i++)
        {
            var c = Rnd.InsideUnitCircle;
            var spot = new Vector3(at.X + c.X * radius, 0f, at.Z + c.Y * radius);
            spot.Y = GroundHeight(terrain, spot);
            low = spot.Y < low.Y ? spot : low;
            high = spot.Y > high.Y ? spot : high;
        }
        float yaw = MathF.Atan2(low.X - high.X, low.Z - high.Z) * 180f / MathF.PI;
        return MathF.Round((yaw + 360f) / YawStep) * YawStep % 360f;
    }

    /// <summary>
    /// Expand World Data's turn to a random cardinal direction, in place of the location's own: a quarter turn drawn
    /// from the zone's seed. Rolled on the shared Unity random, which the caller puts back.
    /// </summary>
    private static float CardinalYaw(int zoneSeed)
    {
        Rnd.InitState(zoneSeed);
        return Rnd.Range(0, 4) * 90f;
    }

    /// <summary>Prefab hash of the game's per-zone terrain compiler object.</summary>
    private static readonly int TerrainCompiler = StableHash.Of("_TerrainCompiler");
}
