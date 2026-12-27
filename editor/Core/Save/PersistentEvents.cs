using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>An active persistent event, as the world's save holds it.</summary>
/// <param name="Source">Which event: its place in the game's list of events.</param>
/// <param name="Id">Its own id, counted up by the game.</param>
/// <param name="Position">Its middle.</param>
/// <param name="Radius">Its radius, in metres.</param>
/// <param name="StartTime">The game's time when it started, in seconds (0 for one that does not end).</param>
/// <param name="Duration">How long it lasts, in seconds (-1: until it is stopped).</param>
public sealed record ActiveEvent(int Source, int Id, Vector3 Position, float Radius, double StartTime, double Duration);

/// <summary>A field a mod keeps beside the active events, written back as it was.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Json">Its value, as the file's JSON has it.</param>
public sealed record EventField(string Name, string Json);

/// <summary>
/// The active persistent events at the end of _main.&lt;n&gt;.db2: after the random events' state (a timer, the running
/// event's name, its time and its place), a length and brotli-compressed JSON, {"list":[{"sourceEventId":0,"eventId":3,
/// "position":{"x":1,"y":2,"z":3},"radius":150,"startTime":0,"duration":-1}]} (read from worlds the game saved). A mod may
/// keep fields of its own beside the list (Expand World Data 1.87 its running events, "ewdEvents"): they are written back
/// as they were.
/// </summary>
public static class PersistentEvents
{
    /// <summary>The field of the game's own list.</summary>
    private const string List = "list";

    /// <summary>The largest list read, uncompressed.</summary>
    private const int MaxJson = 16 << 20;

    /// <summary>
    /// The events of a .db2 file's tail, the bytes before their block and the fields beside their list; null when the tail is not laid out as
    /// above (an older game's save, which has no events) or its list cannot be read (logged).
    /// </summary>
    /// <param name="tail">The file's bytes after the ZoneSystem package.</param>
    public static (byte[] Head, List<ActiveEvent> Events, IReadOnlyList<EventField> Others)? Read(byte[] tail)
    {
        try
        {
            using BinaryReader r = new(new MemoryStream(tail));
            r.ReadSingle();
            r.ReadCheckedString();
            r.ReadSingle();
            r.ReadSingle(); r.ReadSingle(); r.ReadSingle();
            int head = (int)r.BaseStream.Position;
            if (r.Remaining() < 4)
            {
                return null;
            }
            int length = r.ReadInt32();
            if (length <= 0 || length != r.Remaining())
            {
                return null;
            }
            byte[] json = CheckedReads.Unbrotli(r.ReadExactBytes(length), MaxJson);
            var (events, others) = Parse(json);
            return (tail[..head], events, others);
        }
        catch (Exception ex) when (CheckedReads.Damaged(ex) || ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            Log.Caught(ex, "reading the world's persistent events (they cannot be edited)");
            return null;
        }
    }

    /// <summary>A .db2 file's tail with these events: the bytes before their block, then the block.</summary>
    /// <param name="head">The tail's bytes before the block, as <see cref="Read"/> gave them.</param>
    /// <param name="events">The events.</param>
    /// <param name="others">The fields beside their list, as <see cref="Read"/> gave them; none by default.</param>
    public static byte[] Write(byte[] head, IReadOnlyList<ActiveEvent> events, IReadOnlyList<EventField>? others = null)
    {
        using MemoryStream packed = new();
        using (BrotliStream b = new(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            b.Write(Json(events, others ?? []));
        }
        using MemoryStream ms = new();
        using (BinaryWriter w = new(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(head);
            w.Write((int)packed.Length);
            w.Write(packed.ToArray());
        }
        return ms.ToArray();
    }

    private static (List<ActiveEvent> Events, List<EventField> Others) Parse(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        List<ActiveEvent> events = [];
        foreach (JsonElement e in doc.RootElement.GetProperty(List).EnumerateArray())
        {
            JsonElement p = e.GetProperty("position");
            events.Add(new ActiveEvent(e.GetProperty("sourceEventId").GetInt32(), e.GetProperty("eventId").GetInt32(),
                new Vector3(p.GetProperty("x").GetSingle(), p.GetProperty("y").GetSingle(), p.GetProperty("z").GetSingle()),
                e.GetProperty("radius").GetSingle(), e.GetProperty("startTime").GetDouble(), e.GetProperty("duration").GetDouble()));
        }
        return (events, [.. doc.RootElement.EnumerateObject().Where(p => p.Name != List).Select(p => new EventField(p.Name, p.Value.GetRawText()))]);
    }

    private static byte[] Json(IReadOnlyList<ActiveEvent> events, IReadOnlyList<EventField> others)
    {
        using MemoryStream ms = new();
        using (Utf8JsonWriter w = new(ms))
        {
            w.WriteStartObject();
            w.WriteStartArray(List);
            foreach (ActiveEvent e in events)
            {
                w.WriteStartObject();
                w.WriteNumber("sourceEventId", e.Source);
                w.WriteNumber("eventId", e.Id);
                w.WriteStartObject("position");
                w.WriteNumber("x", e.Position.X);
                w.WriteNumber("y", e.Position.Y);
                w.WriteNumber("z", e.Position.Z);
                w.WriteEndObject();
                w.WriteNumber("radius", e.Radius);
                w.WriteNumber("startTime", e.StartTime);
                w.WriteNumber("duration", e.Duration);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            foreach (EventField f in others)
            {
                // As it was, character for character: a mod may look its field up as text.
                w.WritePropertyName(f.Name);
                w.WriteRawValue(f.Json);
            }
            w.WriteEndObject();
        }
        return ms.ToArray();
    }
}
