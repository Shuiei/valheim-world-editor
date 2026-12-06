using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimGen;

/// <summary>The game's location rules and a seed's generator, for the checks against what the game made.</summary>
internal static class GameRules
{
    /// <summary>
    /// The game's location rules read from a Valheim folder (else the one the editor finds) and put in use; null, said,
    /// when they cannot be read.
    /// </summary>
    internal static LocationRuleSet? Use(string? valheim)
    {
        var bundles = GameBundles.ForGame(valheim ?? GameLook.FindValheim(AppSettings.Load().ValheimPath), null);
        if (bundles == null || GameLocations.Load(bundles, null) is not { } rules)
        {
            Console.Error.WriteLine("The game's location rules could not be read (Valheim not found?).");
            return null;
        }
        SeedLocations.Use(rules);
        return rules;
    }

    /// <summary>The generator of a new world of this seed name, as this game version makes it (a drawn world's: its land).</summary>
    internal static WorldGenerator Generator(string seedName, WorldRules? rules = null) =>
        WorldGenerator.Create(new World { SeedName = seedName, Seed = WorldCreator.SeedOf(seedName), WorldGenVersion = WorldCreator.WorldGenVersion, Rules = rules ?? WorldRules.Vanilla });

    /// <summary>
    /// <see cref="Drawn"/>, with what stops it (a master map that cannot be read, a size that is not a number) said on
    /// the error output; false then.
    /// </summary>
    internal static bool TryDrawn(ref string[] args, out WorldRules? rules)
    {
        try
        {
            (args, rules) = Drawn(args);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or OverflowException)
        {
            Console.Error.WriteLine($"--drawn/--size: {ex.Message}");
            rules = null;
            return false;
        }
    }

    /// <summary>
    /// A check's arguments without <c>--drawn &lt;master map.png&gt;</c> (and <c>--size &lt;radius&gt;[:&lt;stretch&gt;]</c>, Expand World
    /// Size's), and the rules of the drawn world it names (the
    /// WorldEditorDrawnWorlds mod's land, as Draw a world makes it); null rules when there is none.
    /// </summary>
    internal static (string[] Args, WorldRules? Rules) Drawn(string[] args)
    {
        int at = Array.IndexOf(args, "--drawn");
        MasterMap? map = null;
        if (at >= 0 && at + 1 < args.Length)
        {
            map = MasterMap.Read(File.ReadAllBytes(args[at + 1])).Map;
            args = [.. args[..at], .. args[(at + 2)..]];
        }
        // Expand World Size's world radius and stretch, as its settings file sets them: --size <radius>[:<stretch>].
        int size = Array.IndexOf(args, "--size");
        WorldRules? over = null;
        if (size >= 0 && size + 1 < args.Length)
        {
            string[] v = args[size + 1].Split(':');
            over = WorldRules.Vanilla with
            {
                SizeInstalled = true,
                Radius = float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture),
                Stretch = v.Length > 1 ? float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture) : 1f,
            };
            // The save's zone grid, as Expand World Size sizes it for the world (the Expand World add-on's GridWidthFor).
            over = over with { GridWidth = Math.Clamp((int)Math.Ceiling(over.TotalRadius / 32f / 64f) * 64, 512, 2048) };
            args = [.. args[..size], .. args[(size + 2)..]];
        }
        return (args, map != null ? MasterMapWorlds.Rules(map, over) : over);
    }
}
