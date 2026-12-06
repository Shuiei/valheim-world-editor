using DrawnWorlds;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using K = TerrainEditor.App.MasterMap.Kind;

namespace WorldEditor.Tests;

/// <summary>
/// A drawn world's file: the map kept in it (DrawnLand.Encode, as the game's DrawnWorlds mod reads it) comes back the
/// same, a world made from a map is marked with the editor's own generator and opens as that map, and a map kept by a
/// newer format or damaged is refused with why.
/// </summary>
public class DrawnWorldFileTests
{
    private static MasterMap Map()
    {
        var map = new MasterMap();
        map.Disc(1024, 1024, 300, K.Meadows);
        map.Disc(1200, 900, 60, K.Mountain);
        map.Start = (1030, 1020);
        map.Marked[MasterMap.Marker.Haldor] = (900, 1100);
        return map;
    }

    [Fact]
    public void AKeptMapComesBackTheSame()
    {
        var map = Map();

        byte[] kept = DrawnLand.Encode(map.Cells, 1030, 1020);
        byte[] cells = DrawnLand.Decode(kept, out int column, out int row);

        Assert.Equal(map.Cells, cells);
        Assert.Equal((1030, 1020), (column, row));
        // Large areas of one kind shrink a lot.
        Assert.True(kept.Length < 64 * 1024, $"{kept.Length} bytes");
    }

    [Fact]
    public void MarkersAndHeightsComeBackAndAMapWithoutMarkersKeepsItsOlderFormat()
    {
        var map = Map();
        ushort[] heights = new ushort[DrawnLand.Size * DrawnLand.Size];
        heights[5] = 777;
        (int, int, int)[] markers = [(0, 1000, 1000), (7, 900, 1100)];

        byte[] marked = DrawnLand.Encode(map.Cells, 1030, 1020, heights, markers);
        byte[] cells = DrawnLand.Decode(marked, out int column, out int row, out ushort[]? readHeights, out var readMarkers);
        byte[] flat = DrawnLand.Decode(DrawnLand.Encode(map.Cells, -1, -1, null, markers), out _, out _, out ushort[]? none, out var flatMarkers);

        Assert.Equal(3, BitConverter.ToInt32(marked, 0));
        Assert.Equal(map.Cells, cells);
        Assert.Equal((1030, 1020), (column, row));
        Assert.Equal(777, readHeights![5]);
        Assert.Equal(markers, readMarkers);
        Assert.Null(none);
        Assert.Equal(markers, flatMarkers);
        Assert.Equal(map.Cells, flat);
        // Without markers, the format a mod of before them reads.
        Assert.Equal(1, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, null, []), 0));
        Assert.Equal(2, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, heights), 0));
    }

    [Fact]
    public void AMarkerOfNoPlaceTwiceOrOffTheMapIsRefused()
    {
        byte[] cells = new MasterMap().Cells;

        Assert.Contains("no kind", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, [(DrawnLand.MarkerPrefabs.Length, 1, 1)]), out _, out _)).Message);
        Assert.Contains("twice", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, [(2, 1, 1), (2, 5, 5)]), out _, out _)).Message);
        Assert.Contains("off the map", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, [(2, DrawnLand.Size, 1)]), out _, out _)).Message);
        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, [(2, 1, 1)])[..^4], out _, out _)).Message);
    }

    [Fact]
    public void ZonesComeBackWithTheirCellsAndAMapWithoutZonesKeepsItsOlderFormat()
    {
        var map = Map();
        (int, int, int)[] markers = [(7, 900, 1100)];
        (int, int, int, int, string)[] zones = [(2, 0xE53935, 1000, 1000, "Ravensholm"), (0, 0x1E88E5, 5, 2040, "Ő Bàng — ท่าเรือ 🐺")];
        byte[] zoneCells = new byte[DrawnLand.Size * DrawnLand.Size];
        zoneCells[1000 * DrawnLand.Size + 1000] = 1;
        zoneCells[2040 * DrawnLand.Size + 5] = 2;

        byte[] zoned = DrawnLand.Encode(map.Cells, 1030, 1020, null, markers, zones, zoneCells);
        DrawnLand.Decode(zoned, out _, out _, out ushort[]? heights, out var readMarkers, out var readZones, out byte[]? readCells);

        Assert.Equal(4, BitConverter.ToInt32(zoned, 0));
        Assert.Null(heights);
        Assert.Equal(markers, readMarkers);
        Assert.Equal(zones, readZones);
        Assert.Equal(zoneCells, readCells);
        // Without zones, the format a mod of before them reads.
        Assert.Equal(3, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, null, markers, []), 0));
        Assert.Equal(1, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, null, null, []), 0));
        DrawnLand.Decode(DrawnLand.Encode(map.Cells, -1, -1), out _, out _, out _, out _, out var none, out byte[]? noCells);
        Assert.Empty(none);
        Assert.Null(noCells);
    }

    [Fact]
    public void AZoneOfNoNameIconOrColourOffTheMapOrCellsOfNoZoneIsRefused()
    {
        byte[] cells = new MasterMap().Cells;
        byte[] one = new byte[DrawnLand.Size * DrawnLand.Size];
        one[5] = 1;

        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, "")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, " padded")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, new string('a', DrawnLand.MaxNameLength + 1))], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, DrawnLand.Size, 1, "Off")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(DrawnLand.NameIconPins.Length, 0, 1, 1, "No icon")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0x1000000, 1, 1, "No colour")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, "No cells")]));
        one[6] = 2;
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, "Zone 2 is none")], one));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [.. Enumerable.Range(0, DrawnLand.MaxZones + 1).Select(i => (0, 0, 1, 1, "N"))], one));
        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, null, [(0, 0, 1, 1, "Cut")], [.. one.Select(c => c == 2 ? (byte)1 : c)])[..^5], out _, out _)).Message);
    }

    [Fact]
    public void AMapOfAnotherFormatOrDamagedIsRefused()
    {
        byte[] kept = DrawnLand.Encode(new MasterMap().Cells, -1, -1);
        byte[] newer = (byte[])kept.Clone();
        newer[0] = 99;
        byte[] cut = kept[..^8];

        Assert.Contains("format 99", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(newer, out _, out _)).Message);
        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(cut, out _, out _)).Message);
    }

    [Fact]
    public void AMapOfTooFewOrTooManyCellsOrAStartOffItIsRefused()
    {
        int cells = DrawnLand.Size * DrawnLand.Size;

        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(Kept(new byte[cells - 1], -1, -1), out _, out _)).Message);
        Assert.Contains("more cells", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(Kept(new byte[cells + 1], -1, -1), out _, out _)).Message);
        Assert.Contains("off the map", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(Kept(new byte[cells], DrawnLand.Size, 0), out _, out _)).Message);
        Assert.Contains("off the map", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(Kept(new byte[cells], -1, 0), out _, out _)).Message);
        // A header cut short after its version and size.
        byte[] header = Kept(new byte[cells], -1, -1)[..8];
        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(header, out _, out _)).Message);
    }

    /// <summary>A map as Encode keeps one without heights or markers (format 1), of any number of cells and any start.</summary>
    private static byte[] Kept(byte[] cells, int column, int row)
    {
        using var packed = new MemoryStream();
        using (var z = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
        {
            z.Write(cells, 0, cells.Length);
        }
        using var o = new MemoryStream();
        using var w = new BinaryWriter(o);
        w.Write(1);
        w.Write(DrawnLand.Size);
        w.Write(column);
        w.Write(row);
        w.Write((int)packed.Length);
        w.Write(packed.ToArray());
        w.Flush();
        return o.ToArray();
    }

    [Fact]
    public void AWorldMadeFromAMapOpensAsThatMap()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-drawn-" + Guid.NewGuid().ToString("N"));
        try
        {
            var map = Map();
            map.Zones = [new MasterMap.Zone("Ravensholm", MasterMap.NameIcon.House, 0xE53935)];
            map.ZoneDisc(1000, 1000, 20, 1);
            WorldCreator.Create(dir, "Drawn", "Seed1", rules: MasterMapWorlds.Rules(map));

            var save = WorldSave.Load(dir);

            var header = Assert.IsType<GeneratorHeader>(save.Generator);
            Assert.Equal(MasterMapWorlds.Id, header.Generator.Id);
            var read = Assert.IsType<MasterMap>(header.Settings.Value);
            Assert.Equal(map.Stamp(), read.Stamp());
            Assert.Equal(map.Start, read.Start);
            var rules = header.Generator.Rules(header.Settings, null);
            Assert.NotNull(rules.Land);
            Assert.Equal(map.StartPoint, rules.Start);
            Assert.Equal(map.Marked, read.Marked);
            Assert.Equal(map.Zones, read.Zones);
            Assert.Equal(map.ZoneCells, read.ZoneCells);
            Assert.Equal(MasterMap.CenterOf(900, 1100), rules.Markers["Vendor_BlackForest"]);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
