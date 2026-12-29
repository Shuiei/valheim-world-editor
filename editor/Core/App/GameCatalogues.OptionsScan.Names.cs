using System.Text.RegularExpressions;
using Dict = TerrainEditor.App.CatalogueJson.Dict;

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    private sealed partial class OptionsScan
    {
        /// <summary>The game's texts in the languages the editor speaks, by token; none when they cannot be read.</summary>
        private sealed partial class Names
        {
            /// <summary>The editor's language codes and what the game's tables call each (the game has no Filipino).</summary>
            private static readonly (string Code, string Game)[] Languages = [("en", "English"), ("fr", "French"), ("de", "German"), ("es", "Spanish"), ("pt-BR", "Portuguese_Brazilian"), ("th", "Thai")];

            /// <summary>The texts by token without "$", in the order of <see cref="Languages"/> (null: none).</summary>
            private readonly Dictionary<string, string?[]> _texts = [];

            /// <summary>A token in a text.</summary>
            [GeneratedRegex(@"\$(\w+)")]
            private static partial Regex Token();

            /// <summary>The text tags of the game's labels.</summary>
            [GeneratedRegex("<[^<>]+>")]
            private static partial Regex Tag();

            /// <summary>Reads the game's texts.</summary>
            /// <param name="bundles">The game's bundles folder.</param>
            public Names(string bundles)
            {
                try
                {
                    _texts = Localization.In(bundles, [.. Languages.Select(l => l.Game)]);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // The names only: the page shows the keys instead.
                    Log.Caught(e, "reading the game's texts for the world's settings (left out)");
                }
            }

            /// <summary>
            /// A label ("$menu_combat", or a text) by language code; the languages whose text is missing or the English are
            /// left out. Empty for a label with no text in English.
            /// </summary>
            /// <param name="label">The label.</param>
            public Dict Of(string label)
            {
                var d = new Dict();
                for (int i = 0; i < Languages.Length; i++)
                {
                    int language = i;
                    bool missing = false;
                    string text = Token().Replace(label, m =>
                    {
                        string?[]? texts = _texts.GetValueOrDefault(m.Groups[1].Value);
                        missing |= texts?[0] == null;
                        return texts?[language] ?? texts?[0] ?? "";
                    });
                    text = Tag().Replace(text, "").Trim();
                    if (!missing && text.Length > 0 && (!d.TryGetValue("en", out object? english) || text != (string?)english))
                    {
                        d[Languages[i].Code] = text;
                    }
                }
                return d;
            }
        }
    }
}
