using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.App;

/// <summary>The bulk changes of containers' items and of signs' and portals' texts.</summary>
public static partial class BulkEdits
{
    /// <summary>The data keys of the texts found and replaced: a sign's text and a portal's tag.</summary>
    private static readonly int SignKey = StableHash.Of("text"), PortalKey = StableHash.Of("tag");

    /// <summary>
    /// The key of the text a player writes on an object: a sign's text, a portal's tag; null for the others. Creatures
    /// and pieces can have a "text" too, which a server's mod shows over them and writes again itself.
    /// </summary>
    private static int? TextKey(int prefab) =>
        PortalMap.IsPortal(prefab) ? PortalKey : PrefabCatalog.NameOf(prefab)?.Contains("sign", StringComparison.OrdinalIgnoreCase) == true ? SignKey : null;

    /// <summary>Items taken out of containers: every stack of the items named for each. The other items stay as they are.</summary>
    /// <param name="items">The items to take out of each container, by its id: their prefab names.</param>
    public static Change TakeItems(IReadOnlyDictionary<int, HashSet<string>> items) => (plan, id, z) =>
        Contents(z, items.GetValueOrDefault(id), (inv, wanted) =>
        {
            plan.Count(inv.Items.RemoveAll(wanted));
            return null;
        });

    /// <summary>
    /// How many each stack of the items named holds, in each container: the number given, or the item's largest stack
    /// when that is less (the game would cut it). A container holding an item whose largest stack is not known is left.
    /// </summary>
    /// <param name="items">The items to change in each container, by its id: their prefab names.</param>
    /// <param name="stack">How many a stack holds then (1 or more).</param>
    public static Change SetStacks(IReadOnlyDictionary<int, HashSet<string>> items, int stack) => (plan, id, z) =>
        Contents(z, items.GetValueOrDefault(id), (inv, wanted) =>
        {
            var found = inv.Items.FindAll(wanted);
            if (found.Exists(i => PrefabCatalog.ItemKindOf(i.Prefab) == null))
            {
                return BulkSkip.NoMaximum;
            }
            int changed = 0, cut = 0;
            foreach (var i in found)
            {
                int holds = Math.Clamp(stack, 1, PrefabCatalog.ItemKindOf(i.Prefab)!.MaxStack);
                if (i.Stack != holds)
                {
                    i.Stack = holds;
                    changed++;
                    cut += holds < stack ? 1 : 0;
                }
            }
            plan.Count(changed, cut);
            return changed == 0 ? BulkSkip.Same : null;
        });

    /// <summary>A container's items changed, when it holds any of those named; the rest of its data stays.</summary>
    /// <param name="z">The container's data.</param>
    /// <param name="names">The items' prefab names.</param>
    /// <param name="change">Changes the items, given which are meant; null when done, else why they stay.</param>
    private static BulkSkip? Contents(ZdoData z, HashSet<string>? names, Func<InventoryData, Predicate<InventoryData.Item>, BulkSkip?> change)
    {
        if (names == null || z.GetBytes(ObjectData.ItemsKey) is not { } bytes)
        {
            return BulkSkip.Missing;
        }
        InventoryData inv;
        try
        {
            inv = InventoryData.Read(bytes);
        }
        catch (Exception ex) when (CheckedReads.Damaged(ex))
        {
            Log.CaughtBrief(ex, "reading a container's items to change them (damaged: left as it is)");
            return BulkSkip.Unread;
        }
        // An item the game's files do not name (a mod's no longer there) is never meant.
        bool Meant(InventoryData.Item i) => PrefabCatalog.NameOf(i.Prefab) is { } name && names.Contains(name);
        if (!inv.Items.Exists(Meant))
        {
            return BulkSkip.Missing;
        }
        if (change(inv, Meant) is { } why)
        {
            return why;
        }
        ObjectData.SetContents(z, inv);
        return null;
    }

    /// <summary>
    /// A text found and replaced in signs' texts and portals' tags, everywhere it is in them; other texts (names, ids,
    /// what a mod shows over an object) are never touched.
    /// </summary>
    /// <param name="find">The text to find (not empty).</param>
    /// <param name="with">What to put in its place.</param>
    /// <param name="matchCase">Capitals must match too.</param>
    public static Change ReplaceText(string find, string with, bool matchCase) => (plan, _, z) =>
    {
        var how = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int found = 0, changed = 0;
        int? written = TextKey(z.Prefab);
        for (int n = 0; n < z.StringList.Count; n++)
        {
            var (key, text) = z.StringList[n];
            if (key != written || !text.Contains(find, how))
            {
                continue;
            }
            found++;
            string now = text.Replace(find, with, how);
            if (now != text)
            {
                z.StringList[n] = (key, now);
                changed++;
            }
        }
        plan.Count(changed);
        return changed > 0 ? null : found > 0 ? BulkSkip.Same : BulkSkip.Missing;
    };
}
