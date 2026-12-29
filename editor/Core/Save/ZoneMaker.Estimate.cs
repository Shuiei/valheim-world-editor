using TerrainEditor.Editing;

namespace TerrainEditor.Save;

// How much the zones will add to the save, told before they are made.
public static partial class ZoneMaker
{
    /// <summary>The most zones made to work out how many objects the others will hold.</summary>
    private const int Sample = 24;

    /// <summary>What the zones of a plan will add to the save, about.</summary>
    /// <param name="Objects">How many objects.</param>
    /// <param name="Bytes">How large they are on disk.</param>
    public sealed record Size(int Objects, long Bytes);

    /// <summary>The size of a plan's zones, from a few of them spread over the plan, made and measured.</summary>
    /// <param name="world">The world.</param>
    /// <param name="terrain">Its terrain.</param>
    /// <param name="edits">The session's edits.</param>
    /// <param name="plan">The plan.</param>
    public static Size Estimate(WorldSave world, ValheimGen.TerrainService terrain, EditStore edits, Plan plan)
    {
        if (plan.Zones.Count == 0)
        {
            return new Size(0, 0);
        }
        int taken = Math.Min(Sample, plan.Zones.Count);
        var some = Make(world, terrain, edits, plan with { Zones = [.. Enumerable.Range(0, taken).Select(i => plan.Zones[(int)((long)i * plan.Zones.Count / taken)])] });
        double times = (double)plan.Zones.Count / taken;
        return new Size((int)Math.Round(some.Objects * times), (long)(some.Batch.Chunks.Sum(c => c.Objects.Sum(o => (long)o.Length)) * times));
    }
}
