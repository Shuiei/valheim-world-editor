// The English names and texts of the game's localisation, read from its text assets (see GameCatalogues).

using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    /// <summary>
    /// The game's English texts (its localization tables, in resources.assets): token -&gt; text.
    /// </summary>
    internal static partial class Localization
    {
        /// <summary>
        /// Unity's class id of a TextAsset.
        /// </summary>
        private const int TextAssetType = (int)AssetClassID.TextAsset;

        /// <summary>
        /// The English texts of the localisation tables in resources.assets (three folders up from the bundles, or
        /// packed in data.unity3d there, as in the Microsoft Store build); the first text of a token wins.
        /// </summary>
        public static Dictionary<string, string> English(string bundlesDir)
        {
            var english = new Dictionary<string, string>();
            foreach (var row in Tables(bundlesDir).SelectMany(t => t))
            {
                if (row.Count > 1 && row[0].Length > 0 && row[1].Length > 0)
                {
                    english.TryAdd(Strip(row[0]), Strip(row[1]));
                }
            }
            return english;
        }

        /// <summary>
        /// The texts of the localisation tables in some languages, by token: for each its texts in the order of the
        /// languages (null: the table has none); the first row of a token wins.
        /// </summary>
        /// <param name="bundlesDir">The game's bundles folder.</param>
        /// <param name="languages">The languages, as the tables' first row names them.</param>
        public static Dictionary<string, string?[]> In(string bundlesDir, IReadOnlyList<string> languages)
        {
            var texts = new Dictionary<string, string?[]>();
            foreach (var table in Tables(bundlesDir))
            {
                int[]? columns = null;
                foreach (var row in table)
                {
                    if (columns == null)
                    {
                        columns = [.. languages.Select(l => row.FindIndex(c => Strip(c) == l))];
                    }
                    else if (row.Count > 1 && row[0].Length > 0)
                    {
                        texts.TryAdd(Strip(row[0]), [.. columns.Select(c => c > 0 && c < row.Count && Strip(row[c]) is { Length: > 0 } t ? t : null)]);
                    }
                }
            }
            return texts;
        }

        /// <summary>The rows of each localisation table in resources.assets, the first naming its languages.</summary>
        private static IEnumerable<IEnumerable<List<string>>> Tables(string bundlesDir)
        {
            string data = Path.GetFullPath(Path.Combine(bundlesDir, "..", "..", ".."));
            var am = new AssetsManager();
            try
            {
                var a = ResourcesAssets(am, data);
                foreach (var info in a.file.AssetInfos.Where(i => i.TypeId == TextAssetType))
                {
                    var (name, script) = TextAsset(am, a, info);
                    if (name.StartsWith("localization", StringComparison.Ordinal))
                    {
                        yield return Csv(script.TrimStart('\ufeff'));
                    }
                }
            }
            finally
            {
                am.UnloadAll();
            }
        }

        /// <summary>
        /// The game's resources.assets: the loose file in its data folder, else the one packed in data.unity3d there
        /// (a Unity build with compressed player data, like the Microsoft Store one).
        /// </summary>
        private static AssetsFileInstance ResourcesAssets(AssetsManager am, string data)
        {
            string loose = Path.Combine(data, "resources.assets"), packed = Path.Combine(data, "data.unity3d");
            if (File.Exists(loose) || !File.Exists(packed))
            {
                if (!File.Exists(loose))
                {
                    throw new FileNotFoundException($"The game's texts are in neither {loose} nor {packed}.", loose);
                }
                return am.LoadAssetsFile(loose, false);
            }
            // Read in place, its LZ4 blocks unpacked as they are read (the store build's player data is LZ4); only
            // an LZMA bundle, which cannot be read in place, is unpacked whole.
            var bundle = LoadBundle(am, packed, false);
            if (bundle.file.GetCompressionType() == AssetBundleCompressionType.LZMA)
            {
                am.UnloadBundleFile(bundle);
                bundle = LoadBundle(am, packed, true);
            }
            var dirs = bundle.file.BlockAndDirInfo.DirectoryInfos;
            for (int i = 0; i < dirs.Count; i++)
            {
                if (dirs[i].Name.Equals("resources.assets", StringComparison.OrdinalIgnoreCase))
                {
                    return am.LoadAssetsFileFromBundle(bundle, i, false);
                }
            }
            throw new FileNotFoundException($"{packed} holds no resources.assets.", packed);
        }

        /// <summary>
        /// Loads a bundle file. One that fails to load has its stream closed before the error goes on: AssetsTools
        /// leaves it open, and Windows then refuses to delete or replace the folder (as GameBundles does). Unpacked,
        /// the bundle reads from memory and the file is let go of at once.
        /// </summary>
        private static BundleFileInstance LoadBundle(AssetsManager am, string path, bool unpack)
        {
            var stream = File.OpenRead(path);
            try
            {
                var bundle = am.LoadBundleFile(stream, Path.GetFullPath(path), unpack);
                if (bundle.file.Reader.BaseStream != stream)
                {
                    stream.Dispose();
                }
                return bundle;
            }
            catch
            {
                // Not a bundle, or a broken one (said by the caller): the file is let go of.
                stream.Dispose();
                throw;
            }
        }

        /// <summary>
        /// A TextAsset's name and text: by its fields when the file describes them, else read as laid out
        /// (a name, then the text, each a length and UTF-8 bytes, 4-byte aligned).
        /// </summary>
        private static (string Name, string Script) TextAsset(AssetsManager am, AssetsFileInstance a, AssetFileInfo info)
        {
            if (a.file.Metadata.TypeTreeEnabled)
            {
                var f = am.GetBaseField(a, info);
                return (f["m_Name"].AsString, f["m_Script"].AsString);
            }
            var r = a.file.Reader;
            long start = info.GetAbsoluteByteOffset(a.file);
            r.Position = start;
            string Next()
            {
                int n = r.ReadInt32();
                string s = System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));
                r.Position = start + ((r.Position - start + 3) & ~3L);
                return s;
            }
            string name = Next();
            return (name, Next());
        }

        /// <summary>
        /// Whitespace off both ends, as Python's str.strip (which also takes the separators \x1c-\x1f).
        /// </summary>
        public static string Strip(string s)
        {
            static bool Space(char c) => char.IsWhiteSpace(c) || c is >= '\x1c' and <= '\x1f';
            int a = 0, b = s.Length;
            while (a < b && Space(s[a]))
            {
                a++;
            }
            while (b > a && Space(s[b - 1]))
            {
                b--;
            }
            return s[a..b];
        }
    }
}
