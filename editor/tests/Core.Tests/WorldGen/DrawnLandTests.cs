using DrawnWorlds;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// DrawnLand on its own: the land of a map's cells at points, cells and world points turned into each other, and the
/// kept maps it refuses to read (made here byte by byte, as only a damaged file has them).
/// </summary>
public class DrawnLandTests
{
    private const int Cells = DrawnLand.Size * DrawnLand.Size;

    /// <summary>A map's cells, all of one kind.</summary>
    private static byte[] All(byte kind)
    {
        byte[] cells = new byte[Cells];
        Array.Fill(cells, kind);
        return cells;
    }

    [Fact]
    public void TheDeepNorthLiesJustOverTheWaterline()
    {
        var land = new DrawnLand(All(DrawnLand.DeepNorth), (_, _) => 0.5f);

        // The game raises it by 0.1 itself.
        Assert.Equal(0.16f, land.Continent(0f, 0f), 4);
        Assert.Equal(DrawnLand.DeepNorth, land.BiomeKind(0f, 0f));
    }

    [Fact]
    public void APointWanderingOffThePictureIsInItsEdgesCell()
    {
        byte[] cells = All(DrawnLand.Meadows);
        cells[(DrawnLand.Size - 1) * DrawnLand.Size] = DrawnLand.Swamp;
        cells[DrawnLand.Size - 1] = DrawnLand.Plains;

        // The noise reads a point up to 12 m off: from the south-west corner further south-west, from the north-east
        // corner further north-east.
        Assert.Equal(DrawnLand.Swamp, new DrawnLand(cells, (_, _) => 0f).BiomeKind(-9999f, -9999f));
        Assert.Equal(DrawnLand.Plains, new DrawnLand(cells, (_, _) => 1f).BiomeKind(9999f, 9999f));
    }

    [Fact]
    public void CellsOrHeightsOfAnotherSizeAreRefused()
    {
        Assert.Equal("cells", Assert.Throws<ArgumentException>(() => new DrawnLand(new byte[4], (_, _) => 0f)).ParamName);
        Assert.Equal("heights", Assert.Throws<ArgumentException>(() => new DrawnLand(All(0), new ushort[4], (_, _) => 0f)).ParamName);
    }

    [Fact]
    public void AWorldPointIsInItsCellAndOneOffTheMapInNone()
    {
        DrawnLand.CenterOf(3, 2000, out float x, out float z);

        Assert.True(DrawnLand.CellAt(x, z, out int column, out int row));
        Assert.Equal((3, 2000), (column, row));
        // The first cell is the north-west corner's, its middle half a cell in (a cell is 9.765625 m).
        DrawnLand.CenterOf(0, 0, out x, out z);
        Assert.Equal((-9995.1171875f, 9995.1171875f), (x, z));
        Assert.False(DrawnLand.CellAt(-10001, 0, out _, out _));
        Assert.False(DrawnLand.CellAt(0, -10001, out _, out _));
    }

    [Fact]
    public void ATextWithAControlCharacterIsNoName()
    {
        Assert.False(DrawnLand.IsName("Ravens\tholm"));
        Assert.True(DrawnLand.IsName("Ravensholm"));
    }

    [Theory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(0, 0, -1, 1)]
    [InlineData(0, 0, 1, DrawnLand.Size)]
    public void AZoneOfNoIconOrColourOrOffTheMapIsNotKept(int icon, int colour, int column, int row) =>
        Assert.Equal("zones", Assert.Throws<ArgumentException>(() => DrawnLand.Encode(All(0), -1, -1, null, null, [(icon, colour, column, row, "Zone")], new byte[Cells])).ParamName);

    [Fact]
    public void AMapWithACellOfNoKindIsRefused()
    {
        byte[] cells = All(DrawnLand.Sea);
        cells[77] = DrawnLand.Kinds;

        Assert.Contains("no kind", Refused(Kept(1, _ => { }, cells)));
    }

    [Fact]
    public void AMapOfAnotherSizeOrOfNoHeaderIsRefused()
    {
        Assert.Contains("not 2048 cells across", Refused(Kept(1, _ => { }, size: 1024)));
        Assert.Contains("cut short", Refused([1, 0, 0]));
    }

    [Fact]
    public void AHeightsFlagThatIsNeitherIsRefused() => Assert.Contains("damaged", Refused(Kept(3, w => w.Write(2))));

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void ACountOfMarkersNoMapHasIsRefused(int count) => Assert.Contains("damaged", Refused(Kept(3, w => Write(w, 0, count))));

    [Theory]
    [InlineData(0)]
    [InlineData(DrawnLand.MaxZones + 1)]
    public void ACountOfZonesNoMapHasIsRefused(int count) => Assert.Contains("damaged", Refused(Kept(4, w => Write(w, 0, 0, count))));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(6, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 0x1000000)]
    public void AKeptZoneOfNoIconOrColourIsRefused(int icon, int colour) =>
        Assert.Contains("no icon or colour", Refused(Kept(4, w => Write(w, 0, 0, 1, icon, colour, 1, 1))));

    [Fact]
    public void AKeptZoneNamedOffTheMapIsRefused() =>
        Assert.Contains("names a zone at 5, 2048", Refused(Kept(4, w => Write(w, 0, 0, 1, 0, 0, 5, DrawnLand.Size))));

    [Theory]
    [InlineData(0)]
    [InlineData(DrawnLand.MaxNameLength * 4 + 1)]
    [InlineData(20)]
    public void AKeptZonesNameOfNoLengthIsRefused(int length) =>
        // 8 bytes follow the length: none of these names fits what is left, or what a name may be.
        Assert.Contains("damaged", Refused(Kept(4, w => Write(w, 0, 0, 1, 0, 0, 1, 1, length, 0, 0))));

    [Fact]
    public void AKeptZoneWhoseNameIsNoneIsRefused() =>
        Assert.Contains("name is none", Refused(Kept(4, w =>
        {
            Write(w, 0, 0, 1, 0, 0, 1, 1, 2);
            w.Write(" a"u8);
        })));

    [Fact]
    public void ACellOfAZonePastTheCountIsRefused()
    {
        byte[] zoneCells = new byte[Cells];
        zoneCells[9] = 2;

        Assert.Contains("a zone it does not have", Refused(Kept(4, w =>
        {
            Write(w, 0, 0, 1, 0, 0, 1, 1, 1);
            w.Write("a"u8);
            byte[] packed = DrawnLand.Pack(zoneCells);
            w.Write(packed.Length);
            w.Write(packed);
        })));
    }

    /// <summary>Why a kept map is not read.</summary>
    private static string Refused(byte[] kept) => Assert.Throws<InvalidDataException>(() => DrawnLand.Decode(kept, out _, out _)).Message;

    /// <summary>
    /// A kept map of a format: its header (no start) and its cells (all Meadows unless given), then what
    /// <paramref name="rest"/> writes (from format 3 the heights' flag and the markers, from format 4 the zones).
    /// </summary>
    private static byte[] Kept(int version, Action<BinaryWriter> rest, byte[]? cells = null, int size = DrawnLand.Size)
    {
        using MemoryStream o = new();
        using BinaryWriter w = new(o);
        byte[] packed = DrawnLand.Pack(cells ?? new byte[Cells]);
        Write(w, version, size, -1, -1, packed.Length);
        w.Write(packed);
        rest(w);
        w.Flush();
        return o.ToArray();
    }

    private static void Write(BinaryWriter w, params int[] values)
    {
        foreach (int v in values)
        {
            w.Write(v);
        }
    }
}
