using System.Text;
using DrawnWorlds;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using K = TerrainEditor.App.MasterMap.Kind;

namespace WorldEditor.Tests;

/// <summary>
/// What a master map's picture keeps in its notes (the zones and their cells) when a picture's notes are damaged or
/// made elsewhere: the map is read all the same, without zones; and the ground under a start or a marker no note names.
/// </summary>
public class MasterMapNotesTests
{
    private const int Side = MasterMap.SmallestPicture;

    /// <summary>A zone's note as the editor writes one: a House icon, red, "Ravensholm".</summary>
    private static readonly string Zone = "2:E53935:" + Base64("Ravensholm");

    private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    /// <summary>The cells' note of a map whose first cell is in this zone.</summary>
    private static string ZoneCells(byte zone)
    {
        byte[] cells = new byte[MasterMap.Size * MasterMap.Size];
        cells[0] = zone;
        return Convert.ToBase64String(DrawnLand.Pack(cells));
    }

    /// <summary>A picture all Meadows with these notes, read.</summary>
    private static MasterMap Read(string zones, string zoneCells)
    {
        var meadows = MasterMap.Legend[(int)K.Meadows];
        byte[] rgba = Filled(meadows.R, meadows.G, meadows.B);
        return MasterMap.Read(Png.WriteRgba8(Side, Side, rgba, new Dictionary<string, string> { [MasterMap.ZonesNote] = zones, [MasterMap.ZoneCellsNote] = zoneCells })).Map;
    }

    [Fact]
    public void ZonesAreReadFromTheirNotes()
    {
        var map = Read(Zone, ZoneCells(1));

        Assert.Equal([new MasterMap.Zone("Ravensholm", MasterMap.NameIcon.House, 0xE53935)], map.Zones);
        Assert.Equal(1, map.ZoneAt(0, 0));
        Assert.Equal(0, map.ZoneAt(1, 0));
    }

    [Theory]
    [InlineData("2:E53935")]
    [InlineData("house:E53935:QQ==")]
    [InlineData("6:E53935:QQ==")]
    [InlineData("2:red:QQ==")]
    [InlineData("2:1000000:QQ==")]
    [InlineData("2:FFFFFFFF:QQ==")]
    [InlineData("2:E53935:not base64")]
    [InlineData("2:E53935:IEE=")]
    public void OneZoneThatCannotBeReadLeavesTheMapWithoutZones(string damaged)
    {
        var map = Read(Zone + "," + damaged, ZoneCells(1));

        Assert.Empty(map.Zones);
        Assert.Equal(0, map.ZoneAt(0, 0));
        Assert.Equal(K.Meadows, map.At(0, 0));
    }

    [Fact]
    public void MoreZonesThanAMapKeepsLeaveItWithoutZones() =>
        Assert.Empty(Read(string.Join(",", Enumerable.Repeat(Zone, DrawnLand.MaxZones + 1)), ZoneCells(1)).Zones);

    [Fact]
    public void ZoneCellsThatCannotBeReadLeaveTheMapWithoutZones()
    {
        // Not base64, cells of another map's size, and a cell of a zone there is not.
        Assert.Empty(Read(Zone, "not base64").Zones);
        Assert.Empty(Read(Zone, Convert.ToBase64String(DrawnLand.Pack(new byte[5]))).Zones);
        Assert.Empty(Read(Zone, ZoneCells(2)).Zones);
    }

    [Fact]
    public void AZoneWithNoCellYetIsSavedWithItsName()
    {
        var map = new MasterMap(K.Meadows) { Zones = [new("Ravensholm", MasterMap.NameIcon.House, 0xE53935)] };

        var read = MasterMap.Read(map.ToPng()).Map;

        Assert.Equal(map.Zones, read.Zones);
        Assert.Equal(0, read.ZoneAt(1024, 1024));
    }

    [Fact]
    public void AMapWithNothingMarkedIsSavedWithoutNotesAndReadsBackTheSame()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 50, K.Swamp);

        byte[] png = map.ToPng();

        Assert.Empty(Png.ReadRgb(png).Text!);
        Assert.Equal(map.Stamp(), MasterMap.Read(png).Map.Stamp());
    }

    [Fact]
    public void AMarksGroundIsTheKindMostOfThePixelsRoundItAre()
    {
        // A start on the Swamp's edge with the Meadows (the left half): three Meadows pixels touch it, and five Swamp
        // ones. A marker on the Meadows' side of that edge: five Meadows pixels, and three Swamp ones.
        var (meadows, swamp) = (MasterMap.Legend[(int)K.Meadows], MasterMap.Legend[(int)K.Swamp]);
        byte[] rgba = Filled(swamp.R, swamp.G, swamp.B);
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < 100; x++)
            {
                Set(rgba, x, y, meadows.R, meadows.G, meadows.B);
            }
        }
        Set(rgba, 100, 50, MasterMap.StartColour.R, MasterMap.StartColour.G, MasterMap.StartColour.B);
        var yagluth = MasterMap.Markers[(int)MasterMap.Marker.Yagluth];
        Set(rgba, 99, 150, yagluth.R, yagluth.G, yagluth.B);

        var map = MasterMap.Read(Png.WriteRgba8(Side, Side, rgba)).Map;

        Assert.Equal((804, 404), map.Start);
        Assert.Equal(K.Swamp, map.At(804, 404));
        Assert.Equal((796, 1204), map.Marked[MasterMap.Marker.Yagluth]);
        Assert.Equal(K.Meadows, map.At(796, 1204));
    }

    [Fact]
    public void APictureAllOfTheStartsColourIsMeadows()
    {
        var read = MasterMap.Read(Png.WriteRgba8(Side, Side, Filled(MasterMap.StartColour.R, MasterMap.StartColour.G, MasterMap.StartColour.B)));

        Assert.Equal(MasterMap.Size * MasterMap.Size, read.Map.Counts()[(int)K.Meadows]);
        Assert.Equal((1024, 1024), read.Map.Start);
    }

    [Fact]
    public void AStartAndEveryMarkerOnOneCellAreAllSavedApart()
    {
        var map = new MasterMap(K.Meadows) { Start = (1000, 1000) };
        foreach (var m in MasterMap.Markers)
        {
            map.Marked[m.Marker] = (1000, 1000);
        }

        var read = MasterMap.Read(map.ToPng()).Map;

        Assert.Equal((1000, 1000), read.Start);
        Assert.Equal(MasterMap.Markers.Count, read.Marked.Count);
        Assert.Equal(MasterMap.Markers.Count + 1, read.Marked.Values.Append((1000, 1000)).Distinct().Count());
        // Eight fit in the cells touching it, the others a cell further.
        var away = read.Marked.Values.Select(c => Math.Max(Math.Abs(c.Column - 1000), Math.Abs(c.Row - 1000))).ToList();
        Assert.Equal(8, away.Count(d => d == 1));
        Assert.Equal(2, away.Count(d => d == 2));
    }

    private static byte[] Filled(byte r, byte g, byte b)
    {
        byte[] rgba = new byte[Side * Side * 4];
        for (int i = 0; i < Side * Side; i++)
        {
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (r, g, b, 255);
        }
        return rgba;
    }

    private static void Set(byte[] rgba, int x, int y, byte r, byte g, byte b)
    {
        int i = (y * Side + x) * 4;
        (rgba[i], rgba[i + 1], rgba[i + 2]) = (r, g, b);
    }
}
