using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What a bulk change says before it is made (BulkSummary): the kinds that change, the most first and the rest counted,
/// what comes along, what gets less than asked, and why some objects are left.
/// </summary>
public class BulkSummaryTests
{
    /// <summary>A plan that changes nothing yet.</summary>
    private static BulkPlan Plan() => new(new WorldSave { Directory = "none", SaveNumber = 1 }, 0);

    [Fact]
    public void KindsAreListedTheMostFirstAndTheRestCounted()
    {
        var plan = Plan();
        // Kinds the game does not have go by their number: 14 of them, the last twice.
        for (int kind = 1; kind <= 14; kind++)
        {
            plan.Take(kind, kind, Vector3.Zero);
        }
        plan.Take(15, 14, Vector3.Zero);

        string[] lines = BulkSummary.Of(plan, "Delete 15 objects?", live: false).Split('\n');

        Assert.Equal("Delete 15 objects?", lines[0]);
        Assert.Equal("", lines[1]);
        Assert.Equal("• " + Lang.T("map.msg.count", 2, "14"), lines[2]);
        // 12 kinds named, 2 counted.
        Assert.Equal("• " + Lang.T("map.msg.more", 2), lines[14]);
        Assert.Equal(["", Lang.T("bulk.sum.undo")], lines[15..]);
    }

    [Fact]
    public void WhatComesAlongIsCutOrIsLeftIsSaid()
    {
        var plan = Plan();
        plan.Take(1, 1, Vector3.Zero);
        plan.Take(2, 1, Vector3.Zero, linked: true);
        plan.Count(5, 3);
        plan.Skip(BulkSkip.Same);
        plan.Skip(BulkSkip.Tombstone);
        plan.Skip(BulkSkip.Same);

        Assert.Equal(
            [
                "Question", "", "• " + Lang.T("map.msg.count", 2, "1"),
                Lang.T("bulk.sum.linked", 1), Lang.T("bulk.sum.cut", 3),
                "", Lang.T("bulk.sum.left"), "• " + Lang.T("bulk.skip.tombstone", 1), "• " + Lang.T("bulk.skip.same", 2),
                "", Lang.T("bulk.sum.undoLive"),
            ],
            BulkSummary.Of(plan, "Question", live: true).Split('\n'));
    }

    [Theory]
    [InlineData(BulkSkip.Tombstone, "bulk.skip.tombstone")]
    [InlineData(BulkSkip.Kept, "bulk.skip.kept")]
    [InlineData(BulkSkip.Linked, "bulk.skip.linked")]
    [InlineData(BulkSkip.Unread, "bulk.skip.unread")]
    [InlineData(BulkSkip.Missing, "bulk.skip.missing")]
    [InlineData(BulkSkip.NoMaximum, "bulk.skip.noMaximum")]
    [InlineData(BulkSkip.Same, "bulk.skip.same")]
    public void EachReasonHasItsWords(BulkSkip why, string key) =>
        Assert.Equal(Lang.T(key, 4), BulkSummary.Why(why, 4).Shown);
}
