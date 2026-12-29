using System.Globalization;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

/// <summary>The generate check: zones of a COPY of a world generated as the map's Generate does (see Program.cs for the usage).</summary>
internal static class GenerateCheck
{
    /// <summary>Generates the zones within the radius of a zone, saves the world and prints what was made and what was left; returns the exit code.</summary>
    /// <param name="args">generate, the world, the radius in zones, then the zone's x and z (0 0 when left out).</param>
    /// <param name="world">The world, loaded.</param>
    /// <param name="terrain">Its ground.</param>
    internal static int Run(string[] args, WorldSave world, ValheimGen.TerrainService terrain)
    {
        // Written to: a copy only.
        if (!Path.GetFullPath(world.Directory).StartsWith("/tmp/", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("generate writes into the world: give it a copy under /tmp.");
            return 2;
        }
        int[] numbers = [.. args.Skip(2).Select(a => int.TryParse(a, CultureInfo.InvariantCulture, out int n) ? n : -1000)];
        if (numbers.Length is not (1 or 3) || numbers[0] < 0 || numbers.Contains(-1000))
        {
            Console.Error.WriteLine("generate needs <world copy> <radius> [<zone x> <zone z>]");
            return 2;
        }
        GameLocations.UseGameRules(GameBundles.ForGame(GameLook.FindValheim(AppSettings.Load().ValheimPath), GameLook.IndexFile)).Wait();
        if (ZoneMaker.Problem(world, terrain) is { } problem)
        {
            Console.Error.WriteLine(problem.English);
            return 1;
        }
        var (r, cx, cz) = (numbers[0], numbers.ElementAtOrDefault(1), numbers.ElementAtOrDefault(2));
        var asked = Enumerable.Range(-r, 2 * r + 1).SelectMany(z => Enumerable.Range(-r, 2 * r + 1).Where(x => x * x + z * z <= r * r + r).Select(x => (cx + x, cz + z)));
        var plan = ZoneMaker.Choose(world, terrain, asked);
        if (plan.Zones.Count > ZoneMaker.MaxZones)
        {
            Console.Error.WriteLine($"{plan.Zones.Count} zones: {ZoneMaker.MaxZones} at most at once.");
            return 1;
        }
        var edits = new EditStore(world);
        var size = ZoneMaker.Estimate(world, terrain, edits, plan);
        var made = ZoneMaker.Make(world, terrain, edits, plan);
        var saved = WorldWriter.Save(world, [], options: new(Made: made));
        Console.WriteLine($"{saved.Message} Estimated {size.Objects:N0} objects; {plan.Already} zones were generated already.");
        foreach (var g in made.LeftToGame.GroupBy(l => (l.Reason, l.Kind)).OrderBy(g => g.Key.Reason).ThenBy(g => g.Key.Kind, StringComparer.Ordinal))
        {
            Console.WriteLine($"  left to the game ({g.Key.Reason}): {g.Key.Kind}, {g.Count()} zone(s)");
        }
        return saved.Saved ? 0 : 1;
    }
}
