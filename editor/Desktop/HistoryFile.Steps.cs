namespace TerrainEditor.Desktop;

public static partial class HistoryFile
{
    /// <summary>
    /// A step as it is written, taken cheaply: its fields as they are now, and the generated ground at its points, which
    /// its ground values are on.
    /// </summary>
    /// <param name="k">The history it is in (its frame and its objects' ids).</param>
    /// <param name="c">The step.</param>
    /// <param name="revertOf">The place of the step it takes out among those written; -1 for none.</param>
    /// <param name="baseAt">The generated ground at a ground point (world metres x, z).</param>
    /// <param name="holdAt">The game's window shift there.</param>
    internal static KeptStep TakeStep(EditSession.Kept k, EditSession.Change c, int revertOf, Func<int, int, float> baseAt, Func<int, int, float> holdAt)
    {
        (int, bool, bool)[] things = [.. k.Ids[c].Select((id, n) => (id, c.Things[n].Before, c.Things[n].After))];
        var f = k.FrameOf(c);
        return new KeptStep(c.Label, c.Time.Ticks, c.Removed, c.Applied, c.Earlier, revertOf,
            f, c.Points, [.. c.Points.Select(p => baseAt(p % f.W + f.Ox, p / f.W + f.Oz))],
            [.. c.Points.Select(p => holdAt(p % f.W + f.Ox, p / f.W + f.Oz))], c.Before, c.After, [.. c.Zones], things, c.Resets, c.Hidden);
    }

    /// <summary>Writes a step, as <see cref="ReadChanges"/> reads it.</summary>
    /// <param name="o">Where it goes.</param>
    /// <param name="c">The step.</param>
    /// <param name="index">Each object's place among those written, by id; a step's objects that are not there are left out.</param>
    internal static void WriteStep(BinaryWriter o, KeptStep c, Dictionary<int, int> index)
    {
        o.Write(c.Label);
        o.Write(c.Ticks);
        o.Write(c.Removed);
        o.Write(c.Applied);
        o.Write(c.RevertOf);
        // Version 3: whether the step came from an earlier session.
        o.Write(c.Earlier);
        // Each step's points and zones are in the frame of the area it was made in.
        var f = c.Frame;
        o.Write(c.Points.Length);
        foreach (int p in c.Points)
        {
            o.Write(p % f.W + f.Ox);
            o.Write(p / f.W + f.Oz);
        }
        // Version 3: the generated ground at each point, which the ground values are on.
        foreach (float b in c.Bases)
        {
            o.Write(b);
        }
        // Version 4: the game's window shift at each point, which the ground values are held to.
        foreach (float h in c.Holds)
        {
            o.Write(h);
        }
        WriteState(o, c.Before);
        WriteState(o, c.After);
        o.Write(c.Zones.Length);
        foreach (var (x, z) in c.Zones)
        {
            o.Write(x + f.X0);
            o.Write(z + f.Z0);
        }
        var kept = c.Things.Where(t => index.ContainsKey(t.Id)).ToList();
        o.Write(kept.Count);
        foreach (var (id, before, after) in kept)
        {
            o.Write(index[id]);
            o.Write(before);
            o.Write(after);
        }
        o.Write(c.Resets.Length);
        foreach (var (reset, before, after) in c.Resets)
        {
            o.Write(reset.X);
            o.Write(reset.Z);
            o.Write(reset.KeepBuildings);
            o.Write(reset.Ground);
            o.Write(before);
            o.Write(after);
        }
        // Version 2: the hidden objects (mods' data holders), as the things.
        var hidden = c.Hidden.Where(t => index.ContainsKey(t.Id)).ToList();
        o.Write(hidden.Count);
        foreach (var (id, before, after) in hidden)
        {
            o.Write(index[id]);
            o.Write(before);
            o.Write(after);
        }
    }

    /// <summary>
    /// Steps as read, put on one grid that holds all their points, as a history an area can take.
    /// </summary>
    /// <param name="read">The steps, each with the place of the step it takes out (-1: none).</param>
    /// <param name="points">Their points (world metres).</param>
    /// <param name="thingIds">The ids of their things.</param>
    /// <param name="keep">The places of the steps to take, in order.</param>
    /// <param name="undoCount">How many of the steps read are undo steps; the redo steps follow them.</param>
    internal static EditSession.Kept OnOneGrid(List<(EditSession.Change C, int RevertOf)> read, List<(int X, int Z)[]> points, List<int[]> thingIds, List<int> keep, int undoCount)
    {
        var all = keep.SelectMany(n => points[n]).ToList();
        int ox = all.Count > 0 ? all.Min(p => p.X) : 0, oz = all.Count > 0 ? all.Min(p => p.Z) : 0;
        int width = all.Count > 0 ? all.Max(p => p.X) - ox + 1 : 1;
        var at = new Dictionary<int, EditSession.Change>();
        var ids = new Dictionary<EditSession.Change, int[]>();
        // Oldest first (the undo list, then the redo list from its last), so a removal finds the step it took out.
        foreach (int n in keep.Where(n => n < undoCount).Concat(keep.Where(n => n >= undoCount).Reverse()))
        {
            var (c, revertOf) = read[n];
            var f = c with
            {
                Points = [.. points[n].Select(p => (p.Z - oz) * width + (p.X - ox))],
                RevertOf = revertOf >= 0 && at.TryGetValue(revertOf, out var reverted) ? reverted : null,
            };
            at[n] = f;
            ids[f] = thingIds[n];
        }
        return new EditSession.Kept([.. keep.Where(n => n < undoCount).Select(n => at[n])], [.. keep.Where(n => n >= undoCount).Select(n => at[n])], ox, oz, width, 0, 0, ids);
    }
}
