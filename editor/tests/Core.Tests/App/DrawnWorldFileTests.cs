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
    public void NamesComeBackWithTheirIconsAndAMapWithoutNamesKeepsItsOlderFormat()
    {
        var map = Map();
        (int, int, int)[] markers = [(7, 900, 1100)];
        (int, int, int, string)[] names = [(1000, 1000, 0, "Ravensholm"), (5, 2040, 2, "Ő Bàng — ท่าเรือ 🐺")];

        byte[] named = DrawnLand.Encode(map.Cells, 1030, 1020, null, markers, names);
        byte[] onlyNames = DrawnLand.Encode(map.Cells, -1, -1, null, null, names);
        DrawnLand.Decode(named, out _, out _, out ushort[]? heights, out var readMarkers, out var readNames);
        DrawnLand.Decode(onlyNames, out _, out _, out _, out var noMarkers, out var namesAlone);

        Assert.Equal(4, BitConverter.ToInt32(named, 0));
        Assert.Null(heights);
        Assert.Equal(markers, readMarkers);
        Assert.Equal(names, readNames);
        Assert.Empty(noMarkers);
        Assert.Equal(names, namesAlone);
        // Without names, the format a mod of before them reads.
        Assert.Equal(3, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, null, markers, []), 0));
        Assert.Equal(1, BitConverter.ToInt32(DrawnLand.Encode(map.Cells, -1, -1, null, null, []), 0));
    }

    [Fact]
    public void ANameThatIsNoneOffTheMapOfNoIconOrTooManyIsRefused()
    {
        byte[] cells = new MasterMap().Cells;

        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(1, 1, 0, "")]));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(1, 1, 0, " padded")]));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(1, 1, 0, new string('a', DrawnLand.MaxNameLength + 1))]));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(DrawnLand.Size, 1, 0, "Off")]));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [(1, 1, DrawnLand.NameIconPins.Length, "No icon")]));
        Assert.Throws<ArgumentException>(() => DrawnLand.Encode(cells, -1, -1, null, null, [.. Enumerable.Range(0, DrawnLand.MaxNames + 1).Select(i => (i, 1, 0, "N"))]));
        Assert.Contains("cut short", Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(DrawnLand.Encode(cells, -1, -1, null, null, [(1, 1, 0, "Cut")])[..^5], out _, out _)).Message);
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
            map.Names = [new MasterMap.PlaceName(1000, 1000, "Ravensholm", MasterMap.NameIcon.House)];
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
            Assert.Equal(map.Names, read.Names);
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
