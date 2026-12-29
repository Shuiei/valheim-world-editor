using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What a bulk change is about to do, in words: how many objects, of which kinds, in how many zones, and what it leaves.</summary>
internal static class BulkSummary
{
    /// <summary>How many kinds are named; the rest are counted.</summary>
    private const int MaxKinds = 12;

    /// <summary>The whole summary, for the question asked before the change.</summary>
    /// <param name="plan">The change.</param>
    /// <param name="question">Its first line: what is done to how many objects in how many zones.</param>
    /// <param name="live">A live world: applied, not saved.</param>
    internal static string Of(BulkPlan plan, string question, bool live)
    {
        List<string> lines = [question, "", .. Kinds(plan)];
        if (plan.Linked > 0)
        {
            lines.Add(Lang.T("bulk.sum.linked", plan.Linked));
        }
        if (plan.Cut > 0)
        {
            lines.Add(Lang.T("bulk.sum.cut", plan.Cut));
        }
        var left = Left(plan);
        if (left.Count > 0)
        {
            lines.Add("");
            lines.AddRange(left);
        }
        lines.Add("");
        lines.Add(live ? Lang.T("bulk.sum.undoLive") : Lang.T("bulk.sum.undo"));
        return string.Join("\n", lines);
    }

    /// <summary>The kinds that change with how many of each, the most first.</summary>
    private static IEnumerable<string> Kinds(BulkPlan plan)
    {
        var kinds = plan.Kinds.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();
        var shown = kinds.Take(MaxKinds).Select(k => "• " + Lang.T("map.msg.count", k.Value, k.Key));
        return kinds.Count > MaxKinds ? shown.Append("• " + Lang.T("map.msg.more", kinds.Count - MaxKinds)) : shown;
    }

    /// <summary>The objects left as they are, a line for each reason under a heading; none when all change.</summary>
    /// <param name="plan">The change.</param>
    internal static List<string> Left(BulkPlan plan) =>
        plan.Skipped.Count == 0 ? [] : [Lang.T("bulk.sum.left"), .. plan.Skipped.OrderBy(s => s.Key).Select(s => "• " + Why(s.Key, s.Value).Shown)];

    /// <summary>Why some objects are left.</summary>
    /// <param name="why">The reason.</param>
    /// <param name="n">How many.</param>
    internal static Said Why(BulkSkip why, int n) => why switch
    {
        BulkSkip.Tombstone => Said.Of("bulk.skip.tombstone", n),
        BulkSkip.Kept => Said.Of("bulk.skip.kept", n),
        BulkSkip.Linked => Said.Of("bulk.skip.linked", n),
        BulkSkip.Unread => Said.Of("bulk.skip.unread", n),
        BulkSkip.Missing => Said.Of("bulk.skip.missing", n),
        BulkSkip.NoMaximum => Said.Of("bulk.skip.noMaximum", n),
        _ => Said.Of("bulk.skip.same", n),
    };
}
