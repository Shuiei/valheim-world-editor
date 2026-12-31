using TerrainEditor.Save;

namespace TerrainEditor.App;

/// <summary>
/// What mod authors can tell the editor about their mod, in a worldeditor.json shipped with it (anywhere in its
/// folder under BepInEx/plugins; docs/modding.md, docs/worldeditor.schema.json): labels, help and read-only flags for
/// the data their objects keep (the inspector), prefabs the editor should not offer (tools, effects, helpers), groups
/// for their pieces (the Build panel's Mods tab), how their objects link into one (ObjectLinks: a ship and its
/// pieces), and the editor extension they offer (ModExtensions). Everything else the editor learns by itself (ModCatalogue, ModKeys). Read from the plugins folders the
/// editor knows (LocalGame.BepInExFolders) as a world or the Workshop opens; of two manifests saying something of the
/// same name, the newest file's wins. A file that is not a manifest is skipped. The editor ships none for any mod:
/// supporting a mod is its author's to do.
/// </summary>
public static partial class ModManifests
{
    /// <summary>The manifest's file name.</summary>
    public const string FileName = "worldeditor.json";

    /// <summary>The format version this editor reads ("version"); a manifest of a later one is skipped.</summary>
    public const int Version = 1;

    /// <summary>A manifest larger than this is not read.</summary>
    private const long MaxFile = 1 << 20;

    /// <summary>
    /// What a manifest says of a data key.
    /// </summary>
    /// <param name="Label">How the inspector names it (else its key's name).</param>
    /// <param name="ReadOnly">The inspector shows it without letting it be changed.</param>
    /// <param name="Help">What it is, shown when pointing at it.</param>
    public sealed record DataNote(string? Label, bool ReadOnly, string? Help);

    /// <summary>An editor extension a mod or an add-on offers (its manifest's "extension").</summary>
    /// <param name="Dll">The extension's DLL, its full path (inside the mod's or the add-on's folder).</param>
    /// <param name="Mod">The mod, as its folder under plugins is named, or the add-on, as its folder is.</param>
    /// <param name="GameComponents">The game's scripts whose fields it asks for ("gameComponents"; ModComponents reads them).</param>
    /// <param name="SettingsFiles">The BepInEx settings files it asks for ("settingsFiles"; ModSettings reads them).</param>
    /// <param name="AddOn">An add-on's (AddOns): it runs without being allowed in Settings.</param>
    public sealed record Offered(string Dll, string Mod, IReadOnlyList<string> GameComponents, IReadOnlyList<string> SettingsFiles, bool AddOn = false)
    {
        /// <summary>The world generators it registers, by id, with the mod's name ("worldGenerators"); null for none.</summary>
        public IReadOnlyDictionary<string, string>? WorldGenerators { get; init; }
    }

    /// <summary>
    /// What a manifest says of a prefab.
    /// </summary>
    /// <param name="Hidden">Not offered in Place or the Build panel (objects already in a world still show).</param>
    /// <param name="Group">The heading it is listed under in the Mods tab (else its crafting station).</param>
    /// <param name="Data">
    /// Objects of it only hold the mod's data (no model): never drawn, picked or listed in an area, and kept by a zone reset
    /// that keeps the buildings.
    /// </param>
    /// <param name="Piece">
    /// A build piece the mod makes in code, which the game's files do not hold ("piece"): the Workshop lists it with this
    /// name and cost even before a live game told the editor of it; null for none.
    /// </param>
    /// <param name="Mod">The mod whose manifest says it (its folder's name), when it is one's.</param>
    /// <param name="Front">Which side is its front, in degrees clockwise from its +z seen from above (PieceFronts); null when it says none.</param>
    /// <param name="Model">
    /// The prefab of the game's files or of a mod's bundles it is drawn as when nothing is found under its own name (a mod
    /// that makes its piece from another prefab); null when it says none.
    /// </param>
    public sealed record PrefabNote(bool Hidden, string? Group, bool Data = false, PieceNote? Piece = null, string? Mod = null, int? Front = null,
        string? Model = null);

    /// <summary>
    /// A build piece a manifest describes ("piece" of a prefab).
    /// </summary>
    /// <param name="Name">Its name for the player.</param>
    /// <param name="Cost">What it costs, item prefab name and amount (none: not known).</param>
    /// <param name="Station">The crafting station it needs near, by its English name; null for none.</param>
    public sealed record PieceNote(string Name, IReadOnlyList<(string Item, int Amount)> Cost, string? Station);

    /// <summary>The build pieces the manifests describe, by prefab name, with what they say of each.</summary>
    public static IEnumerable<(string Prefab, PrefabNote Note)> Pieces => _notes.Prefabs.Where(p => p.Value.Piece != null).Select(p => (p.Key, p.Value));

    /// <summary>
    /// What the manifests say.
    /// </summary>
    /// <param name="Data">By data key name.</param>
    /// <param name="Prefabs">By prefab name.</param>
    /// <param name="Links">How objects link into one, by the name of the id key (in the order first read).</param>
    /// <param name="Extensions">The extensions mods offer (ModExtensions), by their DLL's full path.</param>
    private sealed record Notes(Dictionary<string, DataNote> Data, Dictionary<string, PrefabNote> Prefabs, OrderedDictionary<string, LinkRule> Links,
        Dictionary<string, Offered> Extensions)
    {
        /// <summary>The link rules, with the keys they read.</summary>
        public LinkSet LinkSet { get; set; } = LinkSet.Empty;

        /// <summary>How objects are tied to a root that names them (ObjectTies), by their root and member keys (in the order first read).</summary>
        public OrderedDictionary<(int Root, int Member), TieRule> Ties { get; init; } = [];

        /// <summary>The tie rules in their order, worked out once the notes are complete.</summary>
        public IReadOnlyList<TieRule> TieList => field ??= [.. Ties.Values];

        /// <summary>The hashes of the prefabs whose objects only hold data, worked out once the notes are complete.</summary>
        public HashSet<int> DataPrefabs => field ??= [.. Prefabs.Where(p => p.Value.Data).Select(p => StableHash.Of(p.Key))];

        /// <summary>The prefabs the manifests say something of, by their hash, worked out once the notes are complete.</summary>
        public Dictionary<int, string> PrefabNames => field ??= Prefabs.Keys.GroupBy(StableHash.Of).ToDictionary(g => g.Key, g => g.First());

        /// <summary>The data keys the manifests name, by their hash, worked out once the notes are complete.</summary>
        public Dictionary<int, string> KeyNames => field ??= Data.Keys.GroupBy(StableHash.Of).ToDictionary(g => g.Key, g => g.First());
    }

    /// <summary>
    /// Manifests read before the mods' own, as a mod's would be: none in the editor. The tests give their made-up
    /// example mod's here (before anything is read), so every test sees it whatever another test refreshes.
    /// </summary>
    internal static IReadOnlyList<string> Base
    {
        get;
        set
        {
            field = value;
            _baseNotes = null;
            _notes = BaseNotes();
            Interlocked.Increment(ref _generation);
        }
    } = [];

    /// <summary>What <see cref="Base"/> says, read once: each refresh starts from a copy, so its rules stay the same instances.</summary>
    private static Notes? _baseNotes;

    /// <summary>What is in use, swapped in whole.</summary>
    private static volatile Notes _notes = new([], [], [], []);

    /// <summary>Counts each time what is in use is replaced, for lists worked out from it to be worked out again.</summary>
    public static int Generation => _generation;
    /// <summary>Backs <see cref="Generation"/>.</summary>
    private static volatile int _generation;

    /// <summary>What a manifest says of a data key; null when none says anything.</summary>
    public static DataNote? DataOf(string? key) => key == null ? null : _notes.Data.GetValueOrDefault(key);

    /// <summary>
    /// The name of a data key a manifest names under "data", by its hash (ZdoKeys.NameOf: a key whose name is not in
    /// the mod's DLL text, made while the game runs); null when none names it.
    /// </summary>
    /// <param name="hash">The key's hash, as the game saves it.</param>
    public static string? KeyNameOf(int hash) => _notes.KeyNames.GetValueOrDefault(hash);

    /// <summary>
    /// The name of a prefab a manifest names under "prefabs", by its hash (PrefabCatalog.DisplayName: a mod's prefab
    /// neither the game's files nor a live game told of); null when none names it.
    /// </summary>
    /// <param name="hash">The prefab's hash, as the game saves it.</param>
    public static string? PrefabNameOf(int hash) => _notes.PrefabNames.GetValueOrDefault(hash);

    /// <summary>What a manifest says of a prefab; null when none says anything.</summary>
    public static PrefabNote? PrefabOf(string? prefab) => prefab == null ? null : _notes.Prefabs.GetValueOrDefault(prefab);

    /// <summary>Whether a manifest says the objects of a prefab only hold its mod's data (<see cref="PrefabNote.Data"/>).</summary>
    /// <param name="prefab">The prefab's hash.</param>
    public static bool IsData(int prefab) => _notes.DataPrefabs.Contains(prefab);

    /// <summary>The hashes of every prefab whose objects only hold a mod's data.</summary>
    public static IReadOnlyCollection<int> DataPrefabs => _notes.DataPrefabs;

    /// <summary>Whether a manifest asks for a prefab not to be offered.</summary>
    public static bool IsHidden(string? prefab) => PrefabOf(prefab)?.Hidden == true;

    /// <summary>How the manifests say objects link into one (ObjectLinks).</summary>
    public static LinkSet Links => _notes.LinkSet;

    /// <summary>
    /// The editor extensions mods and the add-ons in use offer (ModExtensions decides which run), in no particular order.
    /// </summary>
    public static IReadOnlyCollection<Offered> Extensions => _notes.Extensions.Values;

    /// <summary>The add-ons installed (AddOns), used or not, by folder name.</summary>
    public static IReadOnlyList<AddOns.AddOn> InstalledAddOns => _addOns;

    /// <summary>Backs <see cref="InstalledAddOns"/>.</summary>
    private static volatile IReadOnlyList<AddOns.AddOn> _addOns = [];

    /// <summary>A copy of what <see cref="Base"/> says (a manifest there that cannot be read is a bug: it throws).</summary>
    private static Notes BaseNotes()
    {
        if (_baseNotes is not { } once)
        {
            once = new Notes([], [], [], []);
            foreach (string json in Base)
            {
                if (!Read(json, once, null))
                {
                    throw new InvalidDataException("a base manifest is not a worldeditor.json this editor reads.");
                }
            }
            _baseNotes = once;
        }
        var notes = new Notes(new(once.Data), new(once.Prefabs), new(once.Links), new(once.Extensions)) { Ties = new(once.Ties) };
        notes.LinkSet = new LinkSet([.. notes.Links.Values]);
        return notes;
    }

    /// <summary>Only <see cref="Base"/> in use (the tests).</summary>
    internal static void Forget()
    {
        _notes = BaseNotes();
        _addOns = [];
        Interlocked.Increment(ref _generation);
    }
}
