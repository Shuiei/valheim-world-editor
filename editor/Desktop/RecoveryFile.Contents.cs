using System.IO.Compression;
using System.Text;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

internal static partial class RecoveryFile
{
    /// <summary>Everything a file holds, read back.</summary>
    /// <param name="Header">What it says of itself.</param>
    /// <param name="World">The objects and the ground of the world the changes were made on, those they touch only.</param>
    /// <param name="Unread">The objects there whose data could not be kept.</param>
    /// <param name="Zones">The changed zones.</param>
    /// <param name="Edits">The objects (by their ids in <paramref name="World"/>), resets and events asked for.</param>
    /// <param name="History">The history, its steps on the generated ground as it is now.</param>
    /// <param name="Plot">What the Workshop knew of its building; null for a world.</param>
    internal sealed record Contents(Header Header, WorldSave World, IReadOnlySet<int> Unread, List<KeptZone> Zones, Asked Edits, EditSession.Kept History, Plot? Plot)
    {
        /// <summary>The world's settings changed; null: none were.</summary>
        public KeptSettings? Settings { get; init; }
    }

    /// <summary>Reads a whole file.</summary>
    /// <param name="from">The file, at its start; left open.</param>
    /// <param name="fit">The generated ground its steps go onto.</param>
    /// <exception cref="InvalidDataException">It is no recovery file, or a damaged one.</exception>
    public static Contents Read(Stream from, HistoryFile.Fitting fit)
    {
        using var gz = new GZipStream(from, CompressionMode.Decompress, leaveOpen: true);
        using var i = new BinaryReader(gz, Encoding.UTF8);
        var header = ReadHeader(i, out int version);
        var (world, own, unread) = ReadObjects(i);
        List<NewObject> Own() => [.. ReadPlaces(i, own.Count).Select(p => own[p])];
        List<NewObject> added = Own(), gone = Own(), savedAdded = Own();
        HashSet<int> deleted = [.. ReadPlaces(i, world.ObjectRefs.Count)], savedDeleted = [.. ReadPlaces(i, world.ObjectRefs.Count)];
        var zones = ReadZones(i);
        var resets = ReadResets(i);
        List<EventEdit> events = ReadEvents(i), savedEvents = ReadEvents(i);
        var history = ReadSteps(i, [.. Enumerable.Range(0, world.ObjectRefs.Count), .. own.Select(n => n.Id)], fit);
        var plot = ReadPlot(i, version);
        var settings = version >= 2 ? ReadSettings(i) : null;
        if (i.ReadInt32() != End)
        {
            throw new InvalidDataException("the recovery file does not end as it should");
        }
        return new Contents(header, world, unread, zones, new Asked(deleted, added, gone, savedDeleted, savedAdded, resets, events, savedEvents), history, plot) { Settings = settings };
    }

    private static void WriteZones(BinaryWriter o, List<KeptZone> zones)
    {
        o.Write(zones.Count);
        foreach (var z in zones)
        {
            o.Write(z.Mine.ZoneX);
            o.Write(z.Mine.ZoneZ);
            HistoryFile.WriteGround(o, z.Mine);
            o.Write(z.Last != null);
            if (z.Last != null)
            {
                HistoryFile.WriteGround(o, z.Last);
            }
            o.Write(z.Bases != null);
            if (z.Bases != null)
            {
                HistoryFile.WriteFloats(o, z.Bases);
            }
            o.Write(z.Holds != null);
            if (z.Holds != null)
            {
                HistoryFile.WriteFloats(o, z.Holds);
            }
            o.Write(z.Disc != null);
            o.Write(z.Disc ?? 0);
        }
    }

    private static List<KeptZone> ReadZones(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var zones = new List<KeptZone>(HistoryFile.Capacity(count));
        for (int n = 0; n < count; n++)
        {
            int x = i.ReadInt32(), z = i.ReadInt32();
            var mine = HistoryFile.ReadGround(i, x, z);
            var last = i.ReadBoolean() ? HistoryFile.ReadGround(i, x, z) : null;
            float[]? bases = i.ReadBoolean() ? HistoryFile.ReadFloats(i, EditStore.Cells) : null;
            float[]? holds = i.ReadBoolean() ? HistoryFile.ReadFloats(i, EditStore.Cells) : null;
            bool disc = i.ReadBoolean();
            long written = i.ReadInt64();
            zones.Add(new KeptZone(mine, last, bases, holds, disc ? written : null));
        }
        return zones;
    }

    /// <summary>Writes the zone resets and the events asked for.</summary>
    private static void WriteRequests(BinaryWriter o, Snapshot s)
    {
        o.Write(s.Edits.Resets.Count);
        foreach (var r in s.Edits.Resets)
        {
            o.Write(r.X);
            o.Write(r.Z);
            o.Write(r.KeepBuildings);
            o.Write(r.Ground);
        }
        WriteEvents(o, s.Edits.Events);
        WriteEvents(o, s.Edits.SavedEvents);
    }

    private static List<ZoneReset> ReadResets(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var resets = new List<ZoneReset>(HistoryFile.Capacity(count));
        for (int n = 0; n < count; n++)
        {
            resets.Add(new ZoneReset(i.ReadInt32(), i.ReadInt32(), i.ReadBoolean(), i.ReadBoolean()));
        }
        return resets;
    }

    private static void WriteEvents(BinaryWriter o, IReadOnlyCollection<EventEdit> events)
    {
        o.Write(events.Count);
        foreach (var e in events)
        {
            WriteEvent(o, e);
        }
    }

    private static List<EventEdit> ReadEvents(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var events = new List<EventEdit>(HistoryFile.Capacity(count));
        for (int n = 0; n < count; n++)
        {
            events.Add(ReadEvent(i));
        }
        return events;
    }

    private static void WriteEvent(BinaryWriter o, EventEdit e)
    {
        o.Write(e.Id);
        o.Write(e.Stop);
        o.Write(e.Source);
        HistoryFile.WriteVector(o, e.Position);
        o.Write(e.Radius);
        o.Write(e.Duration);
    }

    private static EventEdit ReadEvent(BinaryReader i) =>
        new(i.ReadInt32(), i.ReadBoolean(), i.ReadInt32(), HistoryFile.ReadVector(i), i.ReadSingle(), i.ReadDouble());

    /// <summary>Writes the history: its steps as the history file does, then the persistent events of each, which that has not.</summary>
    private static void WriteSteps(BinaryWriter o, Snapshot s, Dictionary<int, int> index)
    {
        o.Write(s.UndoCount);
        o.Write(s.Steps.Count - s.UndoCount);
        foreach (var (step, _) in s.Steps)
        {
            HistoryFile.WriteStep(o, step, index);
        }
        foreach (var (_, events) in s.Steps)
        {
            o.Write(events.Length);
            foreach (var (edit, before, after) in events)
            {
                WriteEvent(o, edit);
                o.Write(before);
                o.Write(after);
            }
        }
    }

    /// <summary>Reads the history.</summary>
    /// <param name="i">Where it is.</param>
    /// <param name="ids">The id of each object, by its place in the file.</param>
    /// <param name="fit">The generated ground its steps go onto.</param>
    private static EditSession.Kept ReadSteps(BinaryReader i, List<int> ids, HistoryFile.Fitting fit)
    {
        int undo = HistoryFile.ReadCount(i), redo = HistoryFile.ReadCount(i);
        var (read, points, things) = HistoryFile.ReadChanges(i, undo, redo, ids, fit: fit);
        for (int n = 0; n < read.Count; n++)
        {
            int count = HistoryFile.ReadCount(i);
            var events = new List<(EventEdit, bool, bool)>(HistoryFile.Capacity(count));
            for (int k = 0; k < count; k++)
            {
                events.Add((ReadEvent(i), i.ReadBoolean(), i.ReadBoolean()));
            }
            read[n] = (read[n].C with { Events = [.. events] }, read[n].RevertOf);
        }
        return HistoryFile.OnOneGrid(read, points, things, [.. Enumerable.Range(0, read.Count)], undo);
    }

    private static void WritePlot(BinaryWriter o, Plot? p)
    {
        o.Write(p != null);
        if (p == null)
        {
            return;
        }
        WriteText(o, p.Name);
        o.Write(p.Details != null);
        if (p.Details is { } d)
        {
            o.Write(d.Name);
            o.Write(d.Description);
            o.Write(d.Tags.Count);
            d.Tags.ForEach(o.Write);
        }
        o.Write(p.Lift);
        WriteText(o, p.File);
        o.Write(p.Ruin);
        o.Write(p.Terrain.Count);
        foreach (var ((x, z), height) in p.Terrain)
        {
            o.Write(x);
            o.Write(z);
            o.Write(height);
        }
        WriteHeldGround(o, p.Ground);
    }

    /// <summary>Writes the ground held for the building's blueprint, as its file has it, and what stood on it.</summary>
    private static void WriteHeldGround(BinaryWriter o, Workshop.HeldGround? held)
    {
        o.Write(held != null);
        if (held == null)
        {
            return;
        }
        o.Write(held.Ground.Line());
        o.Write(held.Spots.Count);
        foreach (var spot in held.Spots)
        {
            o.Write(spot.Name);
            HistoryFile.WriteVector(o, spot.At);
            o.Write(spot.Follow);
        }
    }

    private static Workshop.HeldGround? ReadHeldGround(BinaryReader i)
    {
        if (!i.ReadBoolean())
        {
            return null;
        }
        var ground = BlueprintGround.Read(i.ReadCheckedString());
        int count = HistoryFile.ReadCount(i);
        var spots = new List<Workshop.HeldGround.Spot>(HistoryFile.Capacity(count));
        for (int n = 0; n < count; n++)
        {
            spots.Add(new(i.ReadCheckedString(), HistoryFile.ReadVector(i), i.ReadBoolean()));
        }
        return new Workshop.HeldGround(ground, spots);
    }

    private static Plot? ReadPlot(BinaryReader i, int version)
    {
        if (!i.ReadBoolean())
        {
            return null;
        }
        string? name = ReadText(i);
        Homestead.Details? details = null;
        if (i.ReadBoolean())
        {
            string title = i.ReadCheckedString(), description = i.ReadCheckedString();
            int count = HistoryFile.ReadCount(i);
            var tags = new List<string>(HistoryFile.Capacity(count));
            for (int n = 0; n < count; n++)
            {
                tags.Add(i.ReadCheckedString());
            }
            details = new Homestead.Details(title, description, tags);
        }
        float lift = i.ReadSingle();
        string? file = ReadText(i);
        bool ruin = i.ReadBoolean();
        int points = HistoryFile.ReadCount(i);
        var terrain = new Dictionary<(int, int), float>(HistoryFile.Capacity(points));
        for (int n = 0; n < points; n++)
        {
            terrain[(i.ReadInt32(), i.ReadInt32())] = i.ReadSingle();
        }
        return new Plot(name, details, lift, file, ruin, terrain) { Ground = version >= 3 ? ReadHeldGround(i) : null };
    }
}
