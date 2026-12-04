using System.Globalization;
using BepInEx.Bootstrap;

namespace DrawnWorlds;

/// <summary>
/// The world's size, as the generator measures it: the game's, or Expand World Size's when it is installed (its world
/// radius, edge and stretch, each from the world's starting global keys, else from its settings file, as that mod reads
/// them and as the editor's Expand World add-on does). The drawing covers the stretched world: Stretch world 2 makes a
/// 20 km drawing a 40 km world.
/// </summary>
public sealed partial class DrawnWorldsPlugin
{
    /// <summary>Expand World Size's plugin GUID.</summary>
    private const string SizeGuid = "expand_world_size";

    /// <summary>The world's radius, metres (the game's 10000, or Expand World Size's).</summary>
    internal static float Radius { get; private set; } = 10000f;

    /// <summary>Expand World Size's world stretch (1: none).</summary>
    internal static float Stretch { get; private set; } = 1f;

    /// <summary>The world's radius in the generator's coordinates (stretched), where the drawing ends.</summary>
    internal static float WorldSize => Radius / Stretch;

    /// <summary>Where the ground sinks to the edge's own depth, in the generator's coordinates.</summary>
    internal static float EdgeInner { get; private set; } = 10490f;

    /// <summary>The world's edge, in the generator's coordinates.</summary>
    internal static float EdgeOfWorld { get; private set; } = 10500f;

    /// <summary>The size of the world starting (the game's when Expand World Size is not installed).</summary>
    private static void SizeOf(World world)
    {
        float radius = 10000f, edge = 500f, stretch = 1f;
        if (Chainloader.PluginInfos.ContainsKey(SizeGuid))
        {
            radius = SizeSetting(world, "World radius", radius);
            edge = SizeSetting(world, "World edge size", edge);
            stretch = SizeSetting(world, "Stretch world", stretch);
            if (stretch <= 0f)
            {
                // As Expand World Size takes it: no stretch rather than dividing by nothing.
                stretch = 1f;
            }
            Log.LogInfo($"{world.m_name}: Expand World Size's world radius {radius}, edge {edge}, stretch {stretch}.");
        }
        Radius = radius;
        Stretch = stretch;
        EdgeOfWorld = (radius + edge) / stretch;
        EdgeInner = (radius + edge - 10f) / stretch;
    }

    /// <summary>
    /// An Expand World Size setting: the world's starting global key ("ews_world_radius 20000", the last of two the
    /// same), else its settings file's value, else the game's.
    /// </summary>
    private static float SizeSetting(World world, string name, float vanilla)
    {
        string key = "ews_" + name.ToLowerInvariant().Replace(' ', '_') + " ";
        string text = null;
        foreach (string k in world.m_startingGlobalKeys)
        {
            if (k.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                text = k.Substring(key.Length);
            }
        }
        if (text == null && Chainloader.PluginInfos.TryGetValue(SizeGuid, out var info) && info.Instance != null)
        {
            foreach (var entry in info.Instance.Config)
            {
                if (entry.Key.Key == name)
                {
                    text = Convert.ToString(entry.Value.BoxedValue, CultureInfo.InvariantCulture);
                }
            }
        }
        if (text == null)
        {
            return vanilla;
        }
        if (float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
        {
            return value;
        }
        Log.LogError($"{world.m_name}: Expand World Size's {name} \"{text}\" is not a number: the game's {vanilla} is used, and the drawn world will not be the one the editor showed.");
        return vanilla;
    }
}
