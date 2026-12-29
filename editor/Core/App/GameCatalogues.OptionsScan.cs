// What the World page shows of the game: its world modifiers, bosses and day length (see GameCatalogues).

using AssetsTools.NET;
using Dict = TerrainEditor.App.CatalogueJson.Dict;

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    /// <summary>
    /// What the World page shows (WorldOptions), read at the editor's start (GameData): the world modifiers, switches and
    /// presets of the game's own dialog with the keys each sets, the bosses with the keys their defeat sets, the creatures
    /// that set one, the length of a day and which keys the game takes for a world's settings; names in every language the
    /// editor speaks. No world depends on it: what cannot be read is left out (said in the log), and the page then shows
    /// the keys as they are.
    /// </summary>
    /// <param name="bundles">The game's bundles folder.</param>
    private sealed partial class OptionsScan(string bundles) : IStartScan
    {
        /// <summary>The dialog's rows as found, in its order: the first dialog met (the game has the same one in several scenes).</summary>
        private Dialog? _dialog;

        /// <summary>The bosses' phases, by the key each one's defeat sets.</summary>
        private readonly Dictionary<string, Phase> _phases = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The names of the creatures that set a key when they die, by key.</summary>
        private readonly Dictionary<string, SortedSet<string>> _creatures = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The length of a day in seconds; 0 until it is found.</summary>
        private long _dayLength;

        /// <summary>One creature shown as a boss, whose defeat sets a key.</summary>
        /// <param name="Name">Its name's token.</param>
        /// <param name="Order">Its place among the bosses; 0 for an earlier phase, or one the game does not use.</param>
        /// <param name="Fight">The boss fight it belongs to (its event), shared by a boss's phases.</param>
        private sealed record Phase(string Name, long Order, string Fight);

        /// <summary>Reads what one bundle has of it.</summary>
        public void Read(Bundle b, Game game)
        {
            foreach (var (f, info) in b.Objects)
            {
                if (info.TypeId != MonoBehaviourType || game.ScriptClass(b, f, info) is not { } cls || cls is not ("Humanoid" or "Character" or "EnvMan" or "ServerOptionsGUI"))
                {
                    continue;
                }
                try
                {
                    if (b.Field(f, info.PathId) is { } m)
                    {
                        Take(b, game, f, cls, m);
                    }
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // The game changed how it keeps this one: the page does without it.
                    Log.Caught(e, $"reading a {cls} for the world's settings (left out)");
                }
            }
        }

        /// <summary>Takes one script's values.</summary>
        /// <param name="b">The bundle.</param>
        /// <param name="game">The game's bundles.</param>
        /// <param name="f">The file the script is in.</param>
        /// <param name="cls">Its class.</param>
        /// <param name="m">Its fields.</param>
        private void Take(Bundle b, Game game, Bundle.Inner f, string cls, AssetTypeValueField m)
        {
            switch (cls)
            {
                case "EnvMan" when _dayLength == 0 && !m["m_dayLengthSec"].IsDummy:
                    _dayLength = m["m_dayLengthSec"].AsLong;
                    break;
                case "ServerOptionsGUI" when _dialog == null:
                    _dialog = Dialog.Read(b, game, f, m);
                    break;
                case "Humanoid" or "Character" when m["m_defeatSetGlobalKey"] is { IsDummy: false } set && set.AsString is { Length: > 0 } key:
                    string name = m["m_name"].AsString;
                    if (Truthy(Py(m["m_boss"])))
                    {
                        _phases.TryAdd(key, new Phase(name, m["m_bossOrder"].AsLong, m["m_bossEvent"].AsString));
                    }
                    else
                    {
                        (_creatures.TryGetValue(key, out var all) ? all : _creatures[key] = new(StringComparer.Ordinal)).Add(name);
                    }
                    break;
                default:
                    break;
            }
        }

        /// <summary>The "world-options" JSON.</summary>
        public string Json()
        {
            var names = new Names(bundles);
            var enums = Enums();
            return CatalogueJson.Write(new Dict
            {
                ["dayLength"] = _dayLength,
                ["settingKeys"] = List(enums.Settings),
                ["otherKeys"] = List(enums.Others),
                ["bosses"] = Bosses(names),
                ["creatures"] = Creatures(names),
                ["modifiers"] = _dialog?.Modifiers(enums.Modifiers, enums.Options, names) ?? [],
                ["switches"] = _dialog?.Switches(names) ?? [],
                ["presets"] = _dialog?.Presets(enums.Presets, names) ?? [],
            }, new CatalogueJson.Style(",", ":", Ascii: false));
        }

        /// <summary>
        /// The bosses in the game's order: the phases of one fight are one boss, named as its last. A fight none of whose
        /// phases has a place in the order is a leftover of the game's making, not one a player meets.
        /// </summary>
        /// <param name="names">Gives the names.</param>
        private List<object?> Bosses(Names names) =>
        [
            .. _phases.GroupBy(p => p.Value.Fight.Length > 0 ? p.Value.Fight : p.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Id: g.Key, Phases: g.OrderBy(p => p.Value.Order).ToList()))
                .Where(g => g.Phases[^1].Value.Order > 0)
                .OrderBy(g => g.Phases[^1].Value.Order).ThenBy(g => g.Id, StringComparer.Ordinal)
                .Select(g => new Dict
                {
                    ["id"] = g.Id,
                    ["name"] = names.Of(g.Phases[^1].Value.Name),
                    ["keys"] = List(g.Phases.Select(p => p.Key.ToLowerInvariant())),
                }),
        ];

        /// <summary>The creatures that set a key when they die, by key: of several kinds, the plainest name ("Troll", not "Summoned Troll").</summary>
        /// <param name="names">Gives the names.</param>
        private Dict Creatures(Names names)
        {
            var d = new Dict();
            foreach (var (key, tokens) in _creatures.OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase))
            {
                d[key.ToLowerInvariant()] = tokens.Select(names.Of).Where(n => n.Count > 0).MinBy(n => ((string)n["en"]!).Length) ?? [];
            }
            return d;
        }

        /// <summary>Texts as a JSON list.</summary>
        private static List<object?> List(IEnumerable<string> texts) => [.. texts];

        /// <summary>The names the game's code gives its keys, modifiers, their settings and presets.</summary>
        /// <param name="Settings">The keys that are a world's settings (kept in its world file).</param>
        /// <param name="Others">The other keys the code knows.</param>
        /// <param name="Modifiers">The modifiers by value.</param>
        /// <param name="Options">The modifiers' settings by value.</param>
        /// <param name="Presets">The presets by value.</param>
        private sealed record Codes(List<string> Settings, List<string> Others, Dictionary<long, string> Modifiers, Dictionary<long, string> Options, Dictionary<long, string> Presets);

        /// <summary>The names of the game's code (assembly_valheim.dll's metadata); none when it cannot be read.</summary>
        private Codes Enums()
        {
            try
            {
                string dll = Code(GameData.ValheimOf(bundles));
                Dictionary<long, string> Named(string name) => EnumIn(dll, name).GroupBy(p => (long)p.Value!).ToDictionary(g => g.Key, g => g.First().Key.ToLowerInvariant());
                var keys = EnumIn(dll, "GlobalKeys");
                // The code's own marks in the list: the settings come before the one, and the other only counts them.
                long mark = keys.TryGetValue("NonServerOption", out object? n) ? (long)n! : 0;
                keys.Remove("Count");
                List<string> Keys(Func<long, bool> which) => [.. keys.Where(k => which((long)k.Value!)).Select(k => k.Key.ToLowerInvariant())];
                return new Codes(Keys(v => v < mark), Keys(v => v > mark), Named("WorldModifiers"), Named("WorldModifierOption"), Named("WorldPresets"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException or InvalidOperationException)
            {
                Log.Caught(e, "reading the names of the world's settings in the game's code (left out)");
                return new Codes([], [], [], [], []);
            }
        }
    }
}
