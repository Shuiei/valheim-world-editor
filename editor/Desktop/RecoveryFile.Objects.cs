using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

internal static partial class RecoveryFile
{
    /// <summary>
    /// The objects a file holds: those of the world the changes touch, with their data (they become a small world of
    /// their own, <see cref="WorldSave.OfObjects"/>, each known by its place in the list), and the editor's own.
    /// </summary>
    /// <param name="World">The world's, with the save format of their data; null data: it could not be read.</param>
    /// <param name="Places">The place of each of the world's objects in that list, by id.</param>
    /// <param name="Own">The editor's own objects, each once.</param>
    /// <param name="Index">Each object's place in both lists, one after the other, by id: what the steps refer to.</param>
    internal sealed record ObjectTable(List<(int Prefab, System.Numerics.Vector3 Position, int WorldVersion, byte[]? Bytes)> World, Dictionary<int, int> Places, List<NewObject> Own, Dictionary<int, int> Index)
    {
        /// <summary>
        /// Reads them: the models of the editor's new objects first (the first of a kind stays its model), then every
        /// object deleted, moved, copied or in a step, then the ground data of the changed zones.
        /// </summary>
        public static ObjectTable Read(Snapshot s)
        {
            var w = s.World;
            // Each once: two lists hold the very same object where the editor has not changed it since its save.
            List<NewObject> own = [.. s.Edits.Added.Concat(s.Edits.Gone).Concat(s.Edits.SavedAdded).Distinct()];
            var ids = own.Where(n => n is { Raw: null, SourceId: null }).Select(n => n.Prefab).Distinct()
                .Select(p => w.Templates.TryGetValue(p, out int t) ? t : -1).Where(id => id >= 0)
                .Concat(s.Edits.Deleted).Concat(s.Edits.SavedDeleted)
                .Concat(own.Select(n => n.SourceId ?? -1))
                .Concat(s.Steps.SelectMany(c => c.Step.Things.Select(t => t.Id).Concat(c.Step.Hidden.Select(t => t.Id))))
                .Where(id => id >= 0 && id < w.ObjectRefs.Count).Distinct().ToList();
            var places = new Dictionary<int, int>(ids.Count);
            var index = new Dictionary<int, int>(ids.Count + own.Count);
            var read = Reader(s, ids.Count);
            var world = new List<(int, System.Numerics.Vector3, int, byte[]?)>(ids.Count + s.Zones.Count);
            foreach (int id in ids)
            {
                index[id] = places[id] = world.Count;
                var o = w.ObjectRefs[id];
                var (version, bytes) = read(id);
                world.Add((o.Prefab, o.Position, version, bytes));
            }
            AddGround(s, world);
            for (int n = 0; n < own.Count; n++)
            {
                // Of two under one id (saved, then given other data by the game), the one the editor has now is first.
                index.TryAdd(own[n].Id, world.Count + n);
            }
            return new ObjectTable(world, places, own, index);
        }

        /// <summary>
        /// Reads the world's objects' data by id. A save's are kept for the next write; null when a chunk file is gone
        /// (the game removed that save), said once in the log.
        /// </summary>
        private static Func<int, (int WorldVersion, byte[]? Bytes)> Reader(Snapshot s, int count)
        {
            var w = s.World;
            bool live = w.LiveBytes != null, said = false;
            // Many: each chunk file read whole, once; a few: only their bytes.
            var whole = live || count > 64 ? w.SourceReader() : null;
            return id =>
            {
                if (!live && s.Kept.Objects.TryGetValue(id, out var had))
                {
                    return had;
                }
                int version = w.ObjectRefs[id].File.WorldVersion;
                try
                {
                    byte[] bytes = whole != null ? w.ObjectBytes(id, whole) : w.ObjectBytes(id);
                    if (!live)
                    {
                        s.Kept.Objects[id] = (version, bytes);
                    }
                    return (version, bytes);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (!said)
                    {
                        said = true;
                        Log.CaughtBrief(ex, "reading an object's data to keep it against a crash (its kind and place are kept)");
                    }
                    return (version, null);
                }
            };
        }

        /// <summary>The changed zones' ground as the world has it: their terrain objects, read again as they were.</summary>
        private static void AddGround(Snapshot s, List<(int, System.Numerics.Vector3, int, byte[]?)> world)
        {
            if (s.Zones.Count == 0)
            {
                return;
            }
            var ground = s.World.GroundZones();
            var source = s.World.SourceReader();
            foreach (var z in s.Zones)
            {
                if (ground.TryGetValue((z.Mine.ZoneX, z.Mine.ZoneZ), out var t) && t.Source is { } at)
                {
                    world.Add((t.Prefab, t.Center, at.File.WorldVersion, Data(at)));
                }
            }
            byte[]? Data(ZdoLocation at)
            {
                try
                {
                    return source(new ObjectRef { File = at.File, Start = at.Start, End = at.End })[(int)at.Start..(int)at.End];
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.CaughtBrief(ex, "reading a zone's saved ground to keep it against a crash (taken as none)");
                    return null;
                }
            }
        }
    }

    /// <summary>Writes the objects, the world's then the editor's, and which of them each list names.</summary>
    private static void WriteObjects(BinaryWriter o, Snapshot s, ObjectTable t)
    {
        o.Write(t.World.Count);
        foreach (var (prefab, position, version, bytes) in t.World)
        {
            o.Write(prefab);
            HistoryFile.WriteVector(o, position);
            o.Write(version);
            WriteBytes(o, bytes);
        }
        o.Write(t.Own.Count);
        foreach (var n in t.Own)
        {
            o.Write(n.Id);
            o.Write(n.Prefab);
            HistoryFile.WriteVector(o, n.Position);
            HistoryFile.WriteVector(o, n.Rotation);
            o.Write(n.Scale);
            // What it was copied from, by its place in this file.
            o.Write(n.SourceId is int from && t.Places.TryGetValue(from, out int at) ? at : -1);
            o.Write(n.Fresh);
            WriteBytes(o, n.Raw);
            o.Write(n.Data?.Count ?? -1);
            foreach (var f in n.Data ?? [])
            {
                o.Write(f.Section);
                o.Write(f.Key);
                WriteText(o, f.Value);
            }
        }
        var own = t.Own.Select((n, i) => (n, i)).ToDictionary(p => p.n, p => p.i);
        WritePlaces(o, s.Edits.Added.Select(n => own[n]));
        WritePlaces(o, s.Edits.Gone.Select(n => own[n]));
        WritePlaces(o, s.Edits.SavedAdded.Select(n => own[n]));
        WritePlaces(o, s.Edits.Deleted.Where(t.Places.ContainsKey).Select(id => t.Places[id]));
        WritePlaces(o, s.Edits.SavedDeleted.Where(t.Places.ContainsKey).Select(id => t.Places[id]));
    }

    private static void WritePlaces(BinaryWriter o, IEnumerable<int> places)
    {
        int[] all = [.. places];
        o.Write(all.Length);
        foreach (int p in all)
        {
            o.Write(p);
        }
    }

    /// <summary>Reads a list written by <see cref="WritePlaces"/>; every place must be one of the <paramref name="count"/> there are.</summary>
    private static List<int> ReadPlaces(BinaryReader i, int count)
    {
        int n = HistoryFile.ReadCount(i);
        var places = new List<int>(HistoryFile.Capacity(n));
        for (int k = 0; k < n; k++)
        {
            int p = i.ReadInt32();
            places.Add(p >= 0 && p < count ? p : throw new InvalidDataException($"object {p} of {count}"));
        }
        return places;
    }

    private static void WriteBytes(BinaryWriter o, byte[]? bytes)
    {
        o.Write(bytes?.Length ?? -1);
        o.Write(bytes ?? []);
    }

    private static byte[]? ReadBytes(BinaryReader i) => i.ReadInt32() is var length and >= 0 ? i.ReadExactBytes(length) : null;

    /// <summary>
    /// Reads the objects: the small world of the world's own, the editor's, and the places of those whose data could not
    /// be kept (they are in that world as new objects of their kind).
    /// </summary>
    private static (WorldSave World, List<NewObject> Own, HashSet<int> Unread) ReadObjects(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var objects = new List<(int, byte[])>(HistoryFile.Capacity(count));
        var unread = new HashSet<int>();
        for (int n = 0; n < count; n++)
        {
            int prefab = i.ReadInt32();
            var position = HistoryFile.ReadVector(i);
            int version = i.ReadInt32();
            if (ReadBytes(i) is { } bytes)
            {
                objects.Add((version, bytes));
            }
            else
            {
                unread.Add(n);
                objects.Add((version, ZdoBuilder.Blank(prefab, PrefabCatalog.Details(prefab)?.Flags ?? 0, position, System.Numerics.Vector3.Zero, 0f)));
            }
        }
        int ownCount = HistoryFile.ReadCount(i);
        var own = new List<NewObject>(HistoryFile.Capacity(ownCount));
        for (int n = 0; n < ownCount; n++)
        {
            own.Add(ReadOwn(i, count));
        }
        return (WorldSave.OfObjects(objects), own, unread);
    }

    private static NewObject ReadOwn(BinaryReader i, int worldCount)
    {
        int id = i.ReadInt32(), prefab = i.ReadInt32();
        var position = HistoryFile.ReadVector(i);
        var rotation = HistoryFile.ReadVector(i);
        float scale = i.ReadSingle();
        int source = i.ReadInt32();
        bool fresh = i.ReadBoolean();
        byte[]? raw = ReadBytes(i);
        int fields = i.ReadInt32();
        List<ObjectField>? data = fields < 0 ? null : new List<ObjectField>(HistoryFile.Capacity(fields));
        for (int n = 0; n < fields; n++)
        {
            data!.Add(new ObjectField(i.ReadCheckedString(), i.ReadInt32(), ReadText(i)));
        }
        if (id >= 0 || source >= worldCount)
        {
            throw new InvalidDataException($"a new object {id} copied from object {source} of {worldCount}");
        }
        return new NewObject(id, prefab, position, rotation, scale, source >= 0 ? source : null, fresh, raw, data);
    }
}
