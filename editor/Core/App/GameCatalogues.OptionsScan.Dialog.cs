using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Dict = TerrainEditor.App.CatalogueJson.Dict;

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    private sealed partial class OptionsScan
    {
        /// <summary>
        /// The game's world modifiers dialog: its sliders, switches and preset buttons, those it shows only (it keeps older
        /// ones switched off, with keys the game no longer has).
        /// </summary>
        private sealed class Dialog
        {
            /// <summary>Unity's class id of an interface object's place (a Transform with a rectangle).</summary>
            private const int RectTransformType = (int)AssetClassID.RectTransform;

            /// <summary>The sliders, in the dialog's order.</summary>
            private readonly List<AssetTypeValueField> _sliders = [];
            /// <summary>The switches, with the text shown beside each.</summary>
            private readonly List<(AssetTypeValueField Fields, string Text)> _switches = [];
            /// <summary>The preset buttons, with the text shown on each.</summary>
            private readonly List<(AssetTypeValueField Fields, string Text)> _presets = [];

            /// <summary>The dialog of one ServerOptionsGUI; null when it has no slider (nothing to show).</summary>
            /// <param name="b">The bundle.</param>
            /// <param name="game">The game's bundles.</param>
            /// <param name="f">The file the script is in.</param>
            /// <param name="gui">The script's fields.</param>
            public static Dialog? Read(Bundle b, Game game, Bundle.Inner f, AssetTypeValueField gui)
            {
                var d = new Dialog();
                foreach (var (cls, m, go) in Scripts(b, game, f, gui["m_modifiersRoot.m_PathID"].AsLong))
                {
                    if (cls == "KeySlider")
                    {
                        d._sliders.Add(m);
                    }
                    else if (cls == "KeyToggle")
                    {
                        d._switches.Add((m, TextOf(b, game, f, go)));
                    }
                }
                d._presets.AddRange(Scripts(b, game, f, gui["m_presetsRoot.m_PathID"].AsLong).Where(s => s.Class == "KeyButton").Select(s => (s.Fields, TextOf(b, game, f, s.Go))));
                return d._sliders.Count > 0 ? d : null;
            }

            /// <summary>The text shown on an object or below it; empty for none.</summary>
            private static string TextOf(Bundle b, Game game, Bundle.Inner f, long go) =>
                Scripts(b, game, f, go).Select(s => s.Fields["m_text"]).FirstOrDefault(t => !t.IsDummy)?.AsString ?? "";

            /// <summary>
            /// The scripts of an object and of those below it, top down, those switched off left out with what is below
            /// them (as the game finds them).
            /// </summary>
            /// <param name="b">The bundle.</param>
            /// <param name="game">The game's bundles.</param>
            /// <param name="f">The file the object is in.</param>
            /// <param name="go">The object's path id.</param>
            private static List<(string Class, AssetTypeValueField Fields, long Go)> Scripts(Bundle b, Game game, Bundle.Inner f, long go)
            {
                var found = new List<(string, AssetTypeValueField, long)>();
                var next = new Stack<long>([go]);
                var seen = new HashSet<long>();
                while (next.TryPop(out long at))
                {
                    if (!seen.Add(at) || b.Field(f, at) is not { } o || !Active(o))
                    {
                        continue;
                    }
                    foreach (long pid in o["m_Component.Array"].Children.Select(c => c["component.m_PathID"].AsLong))
                    {
                        int type = Bundle.TypeOf(f, pid);
                        if (type is TransformType or RectTransformType && b.Field(f, pid) is { } place)
                        {
                            foreach (var child in Enumerable.Reverse(place["m_Children.Array"].Children))
                            {
                                if (b.Field(f, child["m_PathID"].AsLong) is { } below)
                                {
                                    next.Push(below["m_GameObject.m_PathID"].AsLong);
                                }
                            }
                        }
                        else if (type == MonoBehaviourType && f.Assets.file.GetAssetInfo(pid) is { } info && game.ScriptClass(b, f, info) is { } cls && b.Field(f, pid) is { } m)
                        {
                            found.Add((cls, m, at));
                        }
                    }
                }
                return found;
            }

            /// <summary>The modifiers: each with its settings and the keys each setting puts in the world.</summary>
            /// <param name="modifiers">The code's names of the modifiers, by value.</param>
            /// <param name="options">The code's names of their settings, by value.</param>
            /// <param name="names">Gives the names.</param>
            public List<object?> Modifiers(Dictionary<long, string> modifiers, Dictionary<long, string> options, Names names)
            {
                var list = new List<object?>();
                foreach (var s in _sliders)
                {
                    if (!modifiers.TryGetValue(s["m_modifier"].AsLong, out string? id))
                    {
                        continue;
                    }
                    // The dialog's row titles are the raids' as "events", the others' as the modifier is called.
                    list.Add(new Dict
                    {
                        ["id"] = id,
                        ["name"] = names.Of(id == "raids" ? "$menu_events" : "$menu_" + id),
                        ["tip"] = names.Of(s["m_toolTip"].AsString),
                        ["options"] = s["m_settings.Array"].Children.Select(o => (object?)new Dict
                        {
                            ["id"] = options.GetValueOrDefault(o["m_modifierValue"].AsLong, o["m_name"].AsString),
                            ["name"] = names.Of(o["m_name"].AsString),
                            ["tip"] = names.Of(o["m_toolTip"].AsString),
                            ["keys"] = Keys(o),
                        }).ToList(),
                    });
                }
                return list;
            }

            /// <summary>The switches: each one key, there or not.</summary>
            /// <param name="names">Gives the names.</param>
            public List<object?> Switches(Names names) =>
            [
                .. _switches.Where(s => s.Fields["m_enabledKey"].AsString.Length > 0).DistinctBy(s => s.Fields["m_enabledKey"].AsString.ToLowerInvariant()).Select(s => new Dict
                {
                    ["key"] = s.Fields["m_enabledKey"].AsString.ToLowerInvariant(),
                    ["name"] = names.Of(s.Text),
                    ["tip"] = names.Of(s.Fields["m_toolTip"].AsString),
                }),
            ];

            /// <summary>The presets in the order the code lists them, with the keys each puts in the world.</summary>
            /// <param name="presets">The code's names of the presets, by value.</param>
            /// <param name="names">Gives the names.</param>
            public List<object?> Presets(Dictionary<long, string> presets, Names names) =>
            [
                .. _presets.Select(p => (Value: p.Fields["m_preset"].AsLong, p.Fields, p.Text)).Where(p => presets.ContainsKey(p.Value)).DistinctBy(p => p.Value).OrderBy(p => p.Value).Select(p => new Dict
                {
                    ["id"] = presets[p.Value],
                    ["name"] = names.Of(p.Text),
                    ["tip"] = names.Of(p.Fields["m_toolTip"].AsString),
                    ["keys"] = Keys(p.Fields),
                }),
            ];

            /// <summary>The keys of a setting or a preset, as the game puts them in the world (lower case).</summary>
            private static List<object?> Keys(AssetTypeValueField f) => [.. f["m_keys.Array"].Children.Select(k => k.AsString.ToLowerInvariant())];
        }
    }
}
