using System.Text.Json;

namespace TerrainEditor.App;

/// <summary>
/// What the World page shows of the game, read from the player's own (the "world-options" game data): the world
/// modifiers, switches and presets of the game's dialog with the keys they stand for, the bosses with the keys their
/// defeat sets, the length of a day, and the names of the keys. Empty when the game's files did not tell: a world's keys
/// are then shown and nothing can be changed (<see cref="Known"/>).
/// </summary>
public sealed class WorldOptions
{
    /// <summary>A name or a text of the game, by language code.</summary>
    /// <param name="Texts">The texts; the languages without their own are left out.</param>
    public sealed record GameText(IReadOnlyDictionary<string, string> Texts)
    {
        /// <summary>No text.</summary>
        public static GameText None { get; } = new(new Dictionary<string, string>());

        /// <summary>The text in the language in use, else in English; empty for none.</summary>
        public string Shown => Texts.GetValueOrDefault(Lang.Current) ?? English;

        /// <summary>The text in English; empty for none.</summary>
        public string English => Texts.GetValueOrDefault(Lang.Source, "");

        /// <summary>The text in both, for a message; <paramref name="id"/> where the game has none.</summary>
        /// <param name="id">What it is called in the game's code.</param>
        public Said Said(string id) => new(Shown is { Length: > 0 } s ? s : id, English is { Length: > 0 } e ? e : id);
    }

    /// <summary>A setting of a modifier, or a preset: the keys it puts in the world.</summary>
    /// <param name="Id">What the game calls it ("veryhard").</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Tip">What the game says of it.</param>
    /// <param name="Keys">The keys, each "name" or "name value".</param>
    public sealed record Choice(string Id, GameText Name, GameText Tip, IReadOnlyList<string> Keys);

    /// <summary>A world modifier: one of its settings holds.</summary>
    /// <param name="Id">What the game calls it ("combat").</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Tip">What the game says of it.</param>
    /// <param name="Choices">Its settings, in the game's order.</param>
    public sealed record Modifier(string Id, GameText Name, GameText Tip, IReadOnlyList<Choice> Choices)
    {
        /// <summary>The names of the keys its settings use.</summary>
        public IReadOnlySet<string> Names { get; } = Choices.SelectMany(c => c.Keys).Select(Save.WorldSettings.NameOf).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>A switch of the game's dialog: a key that is there or not.</summary>
    /// <param name="Key">The key.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Tip">What the game says of it.</param>
    public sealed record Switch(string Key, GameText Name, GameText Tip);

    /// <summary>A boss, and the keys its defeat sets (one per phase that sets any).</summary>
    /// <param name="Id">What the game calls its fight.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Keys">The keys.</param>
    public sealed record Boss(string Id, GameText Name, IReadOnlyList<string> Keys);

    /// <summary>The options in use (GameData); empty before any.</summary>
    public static WorldOptions Current { get; private set; } = new();

    /// <summary>The length of a day, in seconds; 0 when not known.</summary>
    public int DayLength { get; init; }

    /// <summary>The names of the keys that are a world's settings: the game takes them from the world file.</summary>
    public IReadOnlySet<string> SettingKeys { get; init; } = new HashSet<string>();

    /// <summary>The names of the game's other keys (its progress), the bosses' and creatures' included.</summary>
    public IReadOnlySet<string> ProgressKeys { get; init; } = new HashSet<string>();

    /// <summary>The bosses, in the order players meet them.</summary>
    public IReadOnlyList<Boss> Bosses { get; init; } = [];

    /// <summary>The names of the creatures that set a key when they die, by key.</summary>
    public IReadOnlyDictionary<string, GameText> Creatures { get; init; } = new Dictionary<string, GameText>();

    /// <summary>The world modifiers, in the game's order.</summary>
    public IReadOnlyList<Modifier> Modifiers { get; init; } = [];

    /// <summary>The switches, in the game's order.</summary>
    public IReadOnlyList<Switch> Switches { get; init; } = [];

    /// <summary>The presets, in the game's order.</summary>
    public IReadOnlyList<Choice> Presets { get; init; } = [];

    /// <summary>Whether the game told which keys are settings: without, a key's place in the save is not known and none is changed.</summary>
    public bool Known => SettingKeys.Count > 0;

    /// <summary>Takes the "world-options" JSON as the options in use.</summary>
    /// <param name="json">The JSON GameCatalogues writes.</param>
    public static void Use(string json) => Current = Parse(json);

    /// <summary>Reads the "world-options" JSON.</summary>
    /// <param name="json">The JSON.</param>
    /// <exception cref="JsonException">It is not JSON.</exception>
    public static WorldOptions Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        List<Boss> bosses = [.. r.GetProperty("bosses").EnumerateArray().Select(b => new Boss(Text(b, "id"), Named(b, "name"), Texts(b, "keys")))];
        var creatures = r.GetProperty("creatures").EnumerateObject().ToDictionary(p => p.Name, p => Named(p.Value), StringComparer.Ordinal);
        return new WorldOptions
        {
            DayLength = r.GetProperty("dayLength").GetInt32(),
            SettingKeys = Texts(r, "settingKeys").ToHashSet(StringComparer.Ordinal),
            ProgressKeys = Texts(r, "otherKeys").Concat(bosses.SelectMany(b => b.Keys)).Concat(creatures.Keys).ToHashSet(StringComparer.Ordinal),
            Bosses = bosses,
            Creatures = creatures,
            Modifiers = [.. r.GetProperty("modifiers").EnumerateArray().Select(m => new Modifier(Text(m, "id"), Named(m, "name"), Named(m, "tip"), Choices(m, "options")))],
            Switches = [.. r.GetProperty("switches").EnumerateArray().Select(s => new Switch(Text(s, "key"), Named(s, "name"), Named(s, "tip")))],
            Presets = Choices(r, "presets"),
        };
    }

    /// <summary>A list of settings or presets.</summary>
    private static List<Choice> Choices(JsonElement e, string name) =>
        [.. e.GetProperty(name).EnumerateArray().Select(c => new Choice(Text(c, "id"), Named(c, "name"), Named(c, "tip"), Texts(c, "keys")))];

    /// <summary>A text of an object.</summary>
    private static string Text(JsonElement e, string name) => e.GetProperty(name).GetString() ?? "";

    /// <summary>A list of texts of an object.</summary>
    private static List<string> Texts(JsonElement e, string name) => [.. e.GetProperty(name).EnumerateArray().Select(t => t.GetString() ?? "")];

    /// <summary>A name by language of an object.</summary>
    private static GameText Named(JsonElement e, string name) => Named(e.GetProperty(name));

    /// <summary>A name by language.</summary>
    private static GameText Named(JsonElement e) => new(e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal));
}
