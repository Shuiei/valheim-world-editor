using HarmonyLib;

namespace DrawnWorlds;

/// <summary>
/// The generator of a drawn world: its continents and biomes from the map (the rest of the game's generator runs on
/// them unchanged), no gaps along the Ashlands' and Deep North's edges (the drawing places them), the Ashlands as
/// craggy wherever they were drawn as the game makes them along its edge, and the start temple looked for from the
/// start drawn. Each answer is the editor's (ValheimGen.WorldGenerator with a drawn land), so the ground the editor
/// shows is the ground the game makes.
/// </summary>
public sealed partial class DrawnWorldsPlugin
{
    /// <summary>The world's land before the generator lays its water out: the map of the world being started.</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Initialize))]
    private static class Initialize
    {
        private static void Prefix(World world)
        {
            if (world == null || world.m_menu)
            {
                Use(null, "");
                return;
            }
            // Read from the world's file (the server, or a game played alone), or sent by the server as the player joined.
            byte[] kept = MapOf(world) ?? (ZNet.instance != null && !ZNet.instance.IsServer() ? Received : null);
            try
            {
                SizeOf(world);
                Use(kept, world.m_name);
            }
            catch (InvalidDataException e)
            {
                // The game's own land would make another world: nothing is laid out rather than that.
                Log.LogError($"{world.m_name}: the drawn world's map cannot be read ({e.Message}).");
                throw;
            }
        }
    }

    /// <summary>No world running: no land of a map.</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Deitialize))]
    private static class Deinitialize
    {
        private static void Postfix() => Use(null, "");
    }

    /// <summary>The drawn continents inside the world, sunk past its edge as the game sinks its own.</summary>
    internal static float DrawnBaseHeight(float wx, float wy)
    {
        float h = Land.Continent(wx, wy);
        float fromMiddle = DUtils.Length(wx, wy);
        if (fromMiddle > WorldSize)
        {
            h = DUtils.Lerp(h, -0.2f, DUtils.LerpStep(WorldSize, EdgeOfWorld, fromMiddle));
            if (fromMiddle > EdgeInner)
            {
                h = DUtils.Lerp(h, -2f, Utils.LerpStep(EdgeInner, EdgeOfWorld, fromMiddle));
            }
        }
        return h * 1f + 0f;
    }

    /// <summary>The continents: the drawing's (not for the main menu's land).</summary>
    [HarmonyPatch(typeof(WorldGenerator), "GetBaseHeight")]
    private static class BaseHeight
    {
        private static bool Prefix(float wx, float wy, bool menuTerrain, ref float __result)
        {
            if (Land == null || menuTerrain)
            {
                return true;
            }
            __result = DrawnBaseHeight(wx, wy);
            return false;
        }
    }

    /// <summary>The game's biome of a kind of the map.</summary>
    internal static Heightmap.Biome BiomeOf(byte kind) => kind switch
    {
        DrawnLand.Meadows => Heightmap.Biome.Meadows,
        DrawnLand.BlackForest => Heightmap.Biome.BlackForest,
        DrawnLand.Swamp => Heightmap.Biome.Swamp,
        DrawnLand.Mountain => Heightmap.Biome.Mountain,
        DrawnLand.Plains => Heightmap.Biome.Plains,
        DrawnLand.Mistlands => Heightmap.Biome.Mistlands,
        DrawnLand.AshLands => Heightmap.Biome.AshLands,
        DrawnLand.DeepNorth => Heightmap.Biome.DeepNorth,
        _ => Heightmap.Biome.Ocean,
    };

    /// <summary>The biomes: the drawing's inside the world, the sea past its edge.</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), [typeof(float), typeof(float), typeof(float), typeof(bool)])]
    private static class Biome
    {
        private static bool Prefix(float wx, float wy, World ___m_world, ref Heightmap.Biome __result)
        {
            if (Land == null || ___m_world.m_menu)
            {
                return true;
            }
            __result = DUtils.Length(wx, wy) > WorldSize ? Heightmap.Biome.Ocean : BiomeOf(Land.BiomeKind(wx, wy));
            return false;
        }
    }

    /// <summary>The Ashlands are where they were drawn (the boiling sea, the game's checks).</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands))]
    private static class Ashlands
    {
        private static bool Prefix(float x, float y, ref bool __result)
        {
            if (Land == null)
            {
                return true;
            }
            __result = Land.BiomeKind(x, y) == DrawnLand.AshLands;
            return false;
        }
    }

    /// <summary>The Deep North is where it was drawn.</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth))]
    private static class DeepNorth
    {
        private static bool Prefix(float x, float y, ref bool __result)
        {
            if (Land == null)
            {
                return true;
            }
            __result = Land.BiomeKind(x, y) == DrawnLand.DeepNorth;
            return false;
        }
    }

    /// <summary>No gap along the Ashlands' edge ring: a drawn world has none there.</summary>
    [HarmonyPatch(typeof(WorldGenerator), "CreateAshlandsGap")]
    private static class AshlandsGap
    {
        private static bool Prefix(ref double __result)
        {
            if (Land == null)
            {
                return true;
            }
            __result = 1.0;
            return false;
        }
    }

    /// <summary>No gap along the Deep North's edge ring.</summary>
    [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.CreateDeepNorthGap))]
    private static class DeepNorthGap
    {
        private static bool Prefix(ref double __result)
        {
            if (Land == null)
            {
                return true;
            }
            __result = 1.0;
            return false;
        }
    }

    /// <summary>
    /// A location kind of a biome the drawing does not have is skipped: the game would fail picking a point of that
    /// biome, and stop laying out every kind after it. Each kind draws from its own seed, so the others are laid out as
    /// they would be (and as the editor lays them out: SeedLocations.Placer skips the same kinds).
    /// </summary>
    [HarmonyPatch(typeof(ZoneSystem), "GenerateLocationsTimeSliced", [typeof(ZoneSystem.ZoneLocation), typeof(System.Diagnostics.Stopwatch), typeof(ZPackage)])]
    private static class MissingBiome
    {
        private static bool Prefix(ZoneSystem.ZoneLocation location, ZPackage iterationsPkg, ref System.Collections.IEnumerator __result)
        {
            if (Land == null || location.m_centerFirst || !Lacks(location.m_biome))
            {
                return true;
            }
            Log.LogInfo($"{location.m_prefabName}: not laid out, the drawn world has none of its biome ({location.m_biome}).");
            // As a kind that tried nothing: no tries made (the game reads them back for its progress).
            iterationsPkg.Write(0);
            iterationsPkg.SetPos(0);
            __result = Array.Empty<object>().GetEnumerator();
            return false;
        }

        /// <summary>
        /// A kind the player marked is laid out once, looked for from its marker out wherever the marker is from the
        /// middle: while the game lays it out, it is one laid out from the middle out (as the start temple), of one, with
        /// no ring round the middle to keep to (the search starts at its inner edge), and the search starts at the
        /// marker's zone (<see cref="StartZoneSearch"/>). As SeedLocations.Placer lays it out in the editor. Runs after the skip above,
        /// which reads the kind's own way.
        /// </summary>
        private static void Postfix(ZoneSystem.ZoneLocation location, ref System.Collections.IEnumerator __result)
        {
            if (Land != null && MarkerZones.TryGetValue(location.m_prefabName, out var zone))
            {
                __result = Marked(location, zone, __result);
            }
        }

        /// <summary>The game's laying out of a marked kind, with the kind made one looked for from its marker meanwhile.</summary>
        private static System.Collections.IEnumerator Marked(ZoneSystem.ZoneLocation location, Vector2s zone, System.Collections.IEnumerator inner)
        {
            bool centerFirst = location.m_centerFirst;
            int quantity = location.m_quantity;
            float minDistance = location.m_minDistance, maxDistance = location.m_maxDistance;
            location.m_centerFirst = true;
            location.m_quantity = 1;
            location.m_minDistance = 0f;
            location.m_maxDistance = 0f;
            MarkerSearch = zone;
            Log.LogInfo($"{location.m_prefabName}: one laid out, looked for from its marker (zone {zone.x}, {zone.y}).");
            try
            {
                while (inner.MoveNext())
                {
                    yield return inner.Current;
                }
            }
            finally
            {
                location.m_centerFirst = centerFirst;
                location.m_quantity = quantity;
                location.m_minDistance = minDistance;
                location.m_maxDistance = maxDistance;
                MarkerSearch = null;
            }
        }

        /// <summary>Whether one of these biomes has no point at all on the world's biome map.</summary>
        private static bool Lacks(Heightmap.Biome biomes)
        {
            var points = ZNet.World.m_biomeData.Biomes;
            for (int bit = 1; bit != 0 && bit <= (int)biomes; bit <<= 1)
            {
                if (((int)biomes & bit) != 0 && (!points.TryGetValue((Heightmap.Biome)bit, out var info) || info.AllPoints.Count == 0))
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>The zone the marked kind being laid out is looked for from (<see cref="MissingBiome"/>), or null.</summary>
    private static Vector2s? MarkerSearch;

    /// <summary>
    /// The start temple, the one kind the game lays out from the middle out, looked for from the start drawn, and a kind
    /// the player marked from its marker: the same draws, around that zone (ZoneSystem.GetRandomZone serves only kinds
    /// laid out from the middle out).
    /// </summary>
    [HarmonyPatch(typeof(ZoneSystem), "GetRandomZone")]
    private static class StartZoneSearch
    {
        private static bool Prefix(float range, ref Vector2s __result)
        {
            if (Land == null || (MarkerSearch ?? StartZone) is not { } start)
            {
                return true;
            }
            int n = (int)range / 64;
            Vector2s zone;
            do
            {
                zone = new Vector2s(start.x + UnityEngine.Random.Range(-n, n), start.y + UnityEngine.Random.Range(-n, n));
            }
            // Inside the world, as the game measures it (its radius, not stretched).
            while (!(ZoneSystem.GetZonePos(zone).magnitude < Radius));
            __result = zone;
            return false;
        }
    }
}
