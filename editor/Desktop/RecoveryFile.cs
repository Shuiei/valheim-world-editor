using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// The changes not saved yet, kept on disk while they wait (recovery/ of the data folder), so a crash, a power cut or a
/// killed editor does not lose them: when the world is opened again, the editor offers to bring them back. A file holds
/// everything that is pending and the history with it; its zones, the ground they had, and the objects the changes touch
/// with their data, so the changes can be made again on a save the game wrote since (<see cref="EditReplay"/>), or on
/// the running game. The history file (<see cref="HistoryFile"/>) is another thing: it is written once the world has
/// the steps, and this one only while it does not.
/// </summary>
internal static partial class RecoveryFile
{
    /// <summary>The first four bytes of the (gzipped) contents ("VWER").</summary>
    private const int Magic = 0x52455756;

    /// <summary>The layout's version; a file of a newer one is left as it is.</summary>
    internal const int Version = 3;

    /// <summary>The last four bytes of the contents: a file cut short does not have them.</summary>
    private const int End = 0x444E4556;

    /// <summary>What a recovery file's name ends with.</summary>
    internal const string Extension = ".recovery";

    /// <summary>The key of the Workshop's plot, which is no world.</summary>
    internal const string PlotKey = "workshop";

    /// <summary>Where the recovery files are: recovery/ of the data folder.</summary>
    public static string Folder => Path.Combine(AppSettings.DataDir, "recovery");

    /// <summary>The start of the file names of a world's recovery files: a short hash of its key (<see cref="HistoryFile.KeyOf"/>).</summary>
    internal static string NameOf(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16].ToLowerInvariant();

    /// <summary>What a recovery file says of itself, first in it: read alone to offer it.</summary>
    /// <param name="Key">The world's key (<see cref="HistoryFile.KeyOf"/>), or <see cref="PlotKey"/>.</param>
    /// <param name="Name">The world's name, or the building's.</param>
    /// <param name="Stamp">The save the changes were made on (<see cref="WorldSession.SaveStamp"/>); null for a live world and the plot.</param>
    /// <param name="KeptAt">When it was written (local time).</param>
    /// <param name="LastChange">When the last change was made (local time).</param>
    /// <param name="Steps">How many steps of the history were not saved.</param>
    /// <param name="Pending">What was waiting, as <see cref="WorldSession.Pending"/> counts it.</param>
    /// <param name="MayDiffer">The history has steps from before the world changed, asked about before they are undone.</param>
    internal sealed record Header(string Key, string Name, string? Stamp, DateTime KeptAt, DateTime LastChange, int Steps,
        PendingChanges Pending, bool MayDiffer);

    /// <summary>A changed zone.</summary>
    /// <param name="Mine">Its ground as edited.</param>
    /// <param name="Last">Its ground as last saved or applied; null: it had no terrain data.</param>
    /// <param name="Bases">The generated ground under it, when it has No limit ground or the world holds it as ground discs; else null.</param>
    /// <param name="Holds">The game's window shift there, likewise.</param>
    /// <param name="Disc">What the world holds there as ground discs (<see cref="HistoryFile.Written"/>); null: none.</param>
    internal sealed record KeptZone(ZoneEdit Mine, ZoneEdit? Last, float[]? Bases, float[]? Holds, long? Disc);

    /// <summary>What the Workshop knows of the building on its plot, beside the pieces.</summary>
    /// <param name="Name">Its name; null: not named yet.</param>
    /// <param name="Details">The details of the blueprint it was opened from or saved as; null: none.</param>
    /// <param name="Lift">How far that blueprint was lifted.</param>
    /// <param name="File">The file it is saved back to; null: none.</param>
    /// <param name="Ruin">It is a ruin (no builder).</param>
    /// <param name="Terrain">The ground it stood on in game, per metre.</param>
    internal sealed record Plot(string? Name, Homestead.Details? Details, float Lift, string? File, bool Ruin, Dictionary<(int, int), float> Terrain)
    {
        /// <summary>The ground that blueprint keeps; null: none.</summary>
        public Workshop.HeldGround? Ground { get; init; }
    }

    /// <summary>Writes a file's contents.</summary>
    /// <param name="s">What it holds; its hold on the world is let go once the objects are read.</param>
    /// <param name="to">Where it goes; left open.</param>
    public static void Write(Snapshot s, Stream to)
    {
        using var gz = new GZipStream(to, CompressionLevel.Fastest, leaveOpen: true);
        using var o = new BinaryWriter(gz, Encoding.UTF8);
        WriteHeader(o, s.Header);
        var objects = s.ReadObjects();
        s.Dispose();
        WriteObjects(o, s, objects);
        WriteZones(o, s.Zones);
        WriteRequests(o, s);
        WriteSteps(o, s, objects.Index);
        WritePlot(o, s.Plot);
        WriteSettings(o, s.Settings);
        o.Write(End);
    }

    /// <summary>A time as it is written: its ticks.</summary>
    private static DateTime ReadTime(BinaryReader i) => new(i.ReadInt64(), DateTimeKind.Local);

    private static void WriteHeader(BinaryWriter o, Header h)
    {
        o.Write(Magic);
        o.Write(Version);
        o.Write(h.Key);
        o.Write(h.Name);
        WriteText(o, h.Stamp);
        o.Write(h.KeptAt.Ticks);
        o.Write(h.LastChange.Ticks);
        o.Write(h.Steps);
        o.Write(h.Pending.Zones);
        o.Write(h.Pending.Deleted);
        o.Write(h.Pending.Added);
        o.Write(h.Pending.Resets);
        o.Write(h.Pending.Settings);
        o.Write(h.MayDiffer);
    }

    /// <summary>What a file says of itself.</summary>
    /// <param name="from">The file, at its start.</param>
    /// <exception cref="InvalidDataException">It is no recovery file.</exception>
    /// <exception cref="NewerException">A newer editor wrote it.</exception>
    public static Header ReadHeader(Stream from)
    {
        using var gz = new GZipStream(from, CompressionMode.Decompress, leaveOpen: true);
        using var i = new BinaryReader(gz, Encoding.UTF8);
        return ReadHeader(i, out _);
    }

    /// <summary>What a file says of itself.</summary>
    /// <param name="i">The file's contents, at their start.</param>
    /// <param name="version">Its layout's version: before 2 it has no world settings, before 3 no ground of a blueprint.</param>
    private static Header ReadHeader(BinaryReader i, out int version)
    {
        if (i.ReadInt32() != Magic)
        {
            throw new InvalidDataException("not a recovery file");
        }
        version = i.ReadInt32();
        if (version > Version)
        {
            throw new NewerException(version);
        }
        if (version < 1)
        {
            throw new InvalidDataException($"a recovery file of version {version}");
        }
        return new Header(i.ReadCheckedString(), i.ReadCheckedString(), ReadText(i), ReadTime(i), ReadTime(i), i.ReadInt32(),
            new PendingChanges(i.ReadInt32(), i.ReadInt32(), i.ReadInt32(), i.ReadInt32(), version >= 2 ? i.ReadInt32() : 0), i.ReadBoolean());
    }

    /// <summary>Writes a text that may be missing.</summary>
    private static void WriteText(BinaryWriter o, string? text)
    {
        o.Write(text != null);
        o.Write(text ?? "");
    }

    /// <summary>Reads a text written by <see cref="WriteText"/>.</summary>
    private static string? ReadText(BinaryReader i)
    {
        bool there = i.ReadBoolean();
        string text = i.ReadCheckedString();
        return there ? text : null;
    }

    /// <summary>Whether an error reading a file means that its contents are damaged, or that it cannot be read.</summary>
    internal static bool Unreadable(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException or OverflowException or ArgumentException
        or IndexOutOfRangeException or OutOfMemoryException or KeyNotFoundException or FormatException;

    /// <summary>The file was written by a newer editor: it is left for that one.</summary>
    /// <param name="version">Its layout's version.</param>
    public sealed class NewerException(int version) : Exception($"a recovery file of version {version} (this editor reads up to {Version})");
}
