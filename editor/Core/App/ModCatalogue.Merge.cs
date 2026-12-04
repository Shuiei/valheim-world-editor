using System.Text.Json.Nodes;

namespace TerrainEditor.App;

/// <summary>
/// Laying the mods' entries over a kind's game data: each entry the game does not have yet is added.
/// </summary>
public static partial class ModCatalogue
{
    /// <summary>
    /// A kind's game data (JSON) with the mods' entries laid over it: those the game's data does not have. A kind
    /// the mods add nothing to is returned as it is.
    /// </summary>
    /// <param name="kind">The GameData kind (prefabs, pieces, piece-cost).</param>
    /// <param name="json">The game's own data of that kind.</param>
    public static string Merge(string kind, string json)
    {
        var d = _data;
        if (!Kinds.ContainsKey(kind) || d.Prefabs.Count == 0)
        {
            return json;
        }
        var root = JsonNode.Parse(json)!.AsObject();
        if (kind == "piece-cost")
        {
            Over(root["pieces"]!.AsObject(), d.Costs);
            Over(root["items"]!.AsObject(), d.Items.ToDictionary(kv => kv.Key, kv => (JsonNode)JsonValue.Create(kv.Value)));
        }
        else
        {
            Over(root, kind == "prefabs" ? d.Prefabs : d.Pieces, kind == "prefabs");
        }
        return root.ToJsonString();
    }

    /// <summary>Adds the entries an object does not have yet (copies: a node has one parent).</summary>
    /// <param name="o">The game's own entries.</param>
    /// <param name="entries">The mods' entries.</param>
    /// <param name="prefabs">The entries are prefabs: an item's unknown largest stack is filled in (<see cref="UnknownStack"/>).</param>
    private static void Over(JsonObject o, Dictionary<string, JsonNode> entries, bool prefabs = false)
    {
        foreach (var (name, entry) in entries)
        {
            if (!o.ContainsKey(name))
            {
                var copy = entry.DeepClone();
                if (prefabs)
                {
                    UnknownStack(copy);
                }
                o[name] = copy;
            }
        }
    }

    /// <summary>
    /// The largest stack of a mod item whose report did not say it (a WorldEditorBridge before 1.127.1, and the
    /// catalogue kept from one): the editor's own data leaves it out for items that do not stack, but here it is not
    /// known, and taking it as 1 cut every stack of a mod's item to 1 (issue #664). Such an item takes any stack
    /// until a newer bridge reports it.
    /// </summary>
    internal const int UnknownMaxStack = 65535;

    /// <summary>Gives a mod item entry without a largest stack ("ms") <see cref="UnknownMaxStack"/>.</summary>
    private static void UnknownStack(JsonNode entry)
    {
        if (entry is JsonObject e && e["i"]?.GetValue<int>() == 1 && !e.ContainsKey("ms"))
        {
            e["ms"] = UnknownMaxStack;
        }
    }

    /// <summary>Sets an entry; whether it differs from the one there was.</summary>
    private static bool Put(Dictionary<string, JsonNode> to, string name, JsonNode entry)
    {
        if (to.TryGetValue(name, out var old) && JsonNode.DeepEquals(old, entry))
        {
            return false;
        }
        to[name] = entry;
        return true;
    }
}
