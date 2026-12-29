namespace TerrainEditor.App;

/// <summary>
/// What the editor reads of the game's files at its start (GameData), in C# on the same reader as the
/// models: the kinds found in the bundles, all in one pass over them (ReadAtStart), and those with their
/// own readers. Each is written as CatalogueJson writes it.
/// </summary>
public static partial class GameCatalogues
{
    /// <summary>
    /// The kinds read in the one pass over the bundles, each found from the scripts it needs up to their
    /// prefabs, not by reading every object of every bundle (seconds, not minutes). Each bundle is opened
    /// once and given to each kind's reader, in the order of their file names: the order entries come in,
    /// and which one wins when a name is found twice.
    /// </summary>
    public static readonly string[] AtStart = ["terrain-modifiers", "prefabs", "pieces", "piece-support", "piece-place", "piece-fronts", "piece-cost", "dungeon-rooms", "wake-draws", "world-options"];

    /// <summary>
    /// The kinds named (of AtStart), as their JSON. Throws ArgumentException for a kind not in <c>AtStart</c>.
    /// </summary>
    /// <param name="bundles">The game's bundles (its folder is what is read).</param>
    /// <param name="kinds">The kinds to read, of <c>AtStart</c>.</param>
    /// <param name="progress">Told the bundles read, of all of them, before each.</param>
    /// <returns>Each kind's JSON, by kind.</returns>
    public static Dictionary<string, string> ReadAtStart(GameBundles bundles, IReadOnlyList<string> kinds, Action<int, int>? progress = null)
    {
        var scans = kinds.Select(k => (Kind: k, Scan: k == "world-options" ? new OptionsScan(bundles.Folder) : NewScan(k, () => Localization.English(bundles.Folder)))).ToList();
        Pass(bundles, [.. scans.Select(s => s.Scan)], progress);
        return scans.ToDictionary(s => s.Kind, s => s.Scan.Json());
    }

    /// <summary>
    /// A kind's reader, of those a mod's bundles have too (not "world-options": the game's own dialog and texts). Throws
    /// ArgumentException for another.
    /// </summary>
    /// <param name="kind">The kind, of <c>AtStart</c>.</param>
    /// <param name="english">The English texts the costs are named from (read only for "piece-cost").</param>
    /// <param name="loose">Mods' bundles: root prefabs with snap points and no Piece count as pieces (PieceScan.Loose).</param>
    private static IStartScan NewScan(string kind, Func<Dictionary<string, string>> english, bool loose = false) => kind switch
    {
        "terrain-modifiers" => new ModifierScan(),
        "prefabs" => new PrefabScan(),
        "pieces" => new PieceScan { Loose = loose },
        "piece-support" => new SupportScan(),
        "piece-place" => new PlaceScan(),
        "piece-fronts" => new FrontScan(),
        "piece-cost" => new CostScan(english()),
        "dungeon-rooms" => new DungeonScan(),
        "wake-draws" => new WakeScan(),
        _ => throw new ArgumentException($"no kind {kind} is read at the start"),
    };

    /// <summary>
    /// The kinds named (of AtStart) of each bundle of a folder on its own (the mods' bundles: which one a prefab comes
    /// from tells its mod), as their JSON, by the bundle's file name; root prefabs with snap points and no Piece are
    /// pieces too ("loose", PieceScan.Loose). A bundle that cannot be read is left out (said in the log).
    /// </summary>
    /// <param name="folder">The bundles' folder.</param>
    /// <param name="kinds">The kinds to read, of <c>AtStart</c>.</param>
    /// <param name="english">The English texts the costs are named from, by token without "$".</param>
    /// <param name="progress">Told the bundles read, of all of them, before each.</param>
    public static Dictionary<string, Dictionary<string, string>> ReadEach(string folder, IReadOnlyList<string> kinds, Dictionary<string, string> english, Action<int, int>? progress = null)
    {
        var read = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        using var game = new Game(folder);
        try
        {
            game.IndexCabs();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Mods' bundles, made by each mod its own way: without the index, a bundle's scripts are still found in it.
            Log.Caught(e, "indexing the mods' bundles (each bundle is read on its own)");
        }
        int done = 0;
        foreach (string name in game.Bundles)
        {
            progress?.Invoke(done++, game.Bundles.Count);
            var scans = kinds.Select(k => (Kind: k, Scan: NewScan(k, () => english, loose: true))).ToList();
            try
            {
                using var b = game.Open(name);
                if (b == null)
                {
                    continue;
                }
                foreach (var (_, scan) in scans)
                {
                    scan.Read(b, game);
                }
                read[name] = scans.ToDictionary(s => s.Kind, s => s.Scan.Json());
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // A mod's bundle made in a way the readers do not follow: its pieces are not listed, the others are.
                Log.Caught(e, $"reading the pieces of the mod bundle {name} (left out)");
            }
        }
        return read;
    }

    /// <summary>
    /// The fields of the game's components of the script classes named (for mods' extensions: ModComponents), as JSON:
    /// by class, a list of {"prefab", "object", "fields"}, in the order found. One pass over the bundles.
    /// </summary>
    /// <param name="bundles">The game's bundles.</param>
    /// <param name="classes">The script classes.</param>
    /// <param name="progress">Told the bundles read, of all of them, before each.</param>
    public static string ReadComponents(GameBundles bundles, IReadOnlyCollection<string> classes, Action<int, int>? progress = null)
    {
        var scan = new ComponentScan(classes);
        Pass(bundles, [scan], progress);
        return scan.Json();
    }

    /// <summary>Opens each bundle once, in the order of their names, and gives it to every scan.</summary>
    private static void Pass(GameBundles bundles, IReadOnlyList<IStartScan> scans, Action<int, int>? progress)
    {
        using var game = new Game(bundles.Folder);
        game.IndexCabs();
        int done = 0;
        foreach (string name in game.Bundles)
        {
            progress?.Invoke(done++, game.Bundles.Count);
            using var b = game.Open(name);
            if (b != null)
            {
                foreach (var scan in scans)
                {
                    scan.Read(b, game);
                }
            }
        }
    }

    /// <summary>
    /// One kind's reading of every bundle at the editor's start (the game's other bundles are found
    /// through game), and its JSON.
    /// </summary>
    private interface IStartScan
    {
        /// <summary>
        /// Reads what this kind needs of one bundle; <c>game</c> gives the others (scripts, references).
        /// </summary>
        void Read(Bundle b, Game game);

        /// <summary>
        /// The kind's JSON, once every bundle is read.
        /// </summary>
        string Json();
    }

    // ---- The bundles.

    /// <summary>
    /// An object of another internal file of the bundles: the file's name (lower case) and its path id.
    /// </summary>
    /// <param name="Cab">The internal file's name, lower case.</param>
    /// <param name="PathId">The object's path id in that file.</param>
    internal readonly record struct Ref(string Cab, long PathId);
}
