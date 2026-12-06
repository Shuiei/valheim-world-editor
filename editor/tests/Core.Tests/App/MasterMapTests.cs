using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using K = TerrainEditor.App.MasterMap.Kind;

namespace WorldEditor.Tests;

/// <summary>
/// MasterMap: the legend's kinds painted, filled and counted; a map saved as a PNG reads back the same; a picture drawn
/// elsewhere is snapped to the legend (colours far from it counted), scaled to the map's size, and its start colour
/// taken as the start point (the ground under it the kind round it).
/// </summary>
public class MasterMapTests
{
    [Fact]
    public void ANewMapIsAllDeepSeaWithItsStartInTheMiddle()
    {
        var map = new MasterMap();

        Assert.Equal(MasterMap.Size * MasterMap.Size, map.Counts()[(int)K.DeepSea]);
        Assert.Null(map.Start);
        Assert.Equal((0f, 0f), map.StartPoint);
    }

    [Fact]
    public void ADiscPaintsCellsWithinItsRadiusAndSaysWhichChanged()
    {
        var map = new MasterMap();

        var box = map.Disc(100, 200, 3, K.Meadows);

        Assert.Equal((97, 197, 7, 7), box);
        Assert.Equal(K.Meadows, map.At(100, 200));
        Assert.Equal(K.Meadows, map.At(103, 200));
        Assert.Equal(K.DeepSea, map.At(103, 203));
        Assert.Null(map.Disc(100, 200, 3, K.Meadows));
    }

    [Fact]
    public void AFillTakesTheTouchingCellsOfOneKindOnly()
    {
        var map = new MasterMap();
        map.Disc(500, 500, 20, K.Meadows);
        map.Disc(900, 900, 20, K.Meadows);

        var box = map.Fill(500, 500, K.Plains);

        Assert.Equal((480, 480, 41, 41), box);
        Assert.Equal(K.Plains, map.At(500, 500));
        Assert.Equal(K.Meadows, map.At(900, 900));
        Assert.Null(map.Fill(500, 500, K.Plains));
    }

    [Fact]
    public void ASavedMapReadsBackTheSame()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 300, K.Meadows);
        map.Disc(1100, 900, 80, K.Mountain);
        map.Disc(950, 1050, 2, K.River);
        map.Start = (1000, 1010);

        var read = MasterMap.Read(map.ToPng());

        Assert.Equal(map.Stamp(), read.Map.Stamp());
        Assert.Equal((1000, 1010), read.Map.Start);
        Assert.Equal(K.Meadows, read.Map.At(1000, 1010));
        Assert.Equal(0, read.Unknown);
        Assert.Equal(0, read.Starts);
    }

    [Fact]
    public void MarkersAreSavedAndReadBackWithTheGroundUnderThem()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 300, K.Meadows);
        map.Disc(1200, 1000, 0, K.Swamp);
        map.Marked[MasterMap.Marker.Eikthyr] = (950, 1000);
        map.Marked[MasterMap.Marker.BogWitch] = (1200, 1000);

        var read = MasterMap.Read(map.ToPng());

        Assert.Equal(map.Stamp(), read.Map.Stamp());
        Assert.Equal(map.Marked, read.Map.Marked);
        Assert.Equal(K.Meadows, read.Map.At(950, 1000));
        // A marker on a cell unlike its neighbours keeps that cell's kind (a note in the picture).
        Assert.Equal(K.Swamp, read.Map.At(1200, 1000));
        Assert.Empty(read.Twice!);
    }

    [Fact]
    public void ZonesAreSavedAndReadBackAndChangeNoLand()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 300, K.Meadows);
        map.Disc(1400, 1000, 40, K.Swamp);
        string land = map.Stamp(), none = map.ZonesStamp();
        map.Zones = [new("Ravensholm", MasterMap.NameIcon.House, 0xE53935), new("Ő Bàng — ท่าเรือ 🐺", MasterMap.NameIcon.None, 0x1E88E5)];
        map.ZoneDisc(950, 1000, 30, 1);
        map.ZoneFill(1400, 1000, 2);

        var read = MasterMap.Read(map.ToPng());
        var copy = map.Copy();
        map.ZoneDisc(950, 1000, 5, 0);

        Assert.Equal(map.Zones, read.Map.Zones);
        Assert.Equal(2, read.Map.ZoneAt(1400, 1000));
        Assert.Equal(1, copy.ZoneAt(950, 1000));
        // The copy has its own cells: a later stroke on the map leaves it as it was.
        Assert.Equal(0, map.ZoneAt(950, 1000));
        // The fill took the Swamp patch, not the Meadows round it.
        Assert.Equal(0, read.Map.ZoneAt(1350, 1000));
        Assert.Equal(land, map.Stamp());
        Assert.NotEqual(none, copy.ZonesStamp());
        Assert.Equal(copy.ZonesStamp(), read.Map.ZonesStamp());
    }

    [Fact]
    public void AZonesNameIsInItAndAZoneTakenAwayFreesItsCells()
    {
        var map = new MasterMap(K.Meadows) { Zones = [new("Ring", MasterMap.NameIcon.None, 0xE53935), new("Middle", MasterMap.NameIcon.Dot, 0x43A047)] };
        // A ring: its middle is not in it, so its name goes on the ring.
        map.ZoneDisc(1000, 1000, 100, 1);
        map.ZoneDisc(1000, 1000, 60, 2);

        var labels = map.ZoneLabels();
        Assert.Equal(1, map.ZoneAt(labels[0]!.Value.Column, labels[0]!.Value.Row));
        Assert.Equal((1000, 1000), labels[1]);

        map.RemoveZone(0);
        Assert.Single(map.Zones);
        Assert.Equal(0, map.ZoneAt(1000, 1095));
        Assert.Equal(1, map.ZoneAt(1000, 1000));
    }

    [Fact]
    public void ATextIsMadeANameOrNone()
    {
        Assert.Equal("Ravensholm", MasterMap.AsName("  Ravens\tholm \n"));
        Assert.Null(MasterMap.AsName("   "));
        Assert.Null(MasterMap.AsName(null));
        Assert.Equal(DrawnWorlds.DrawnLand.MaxNameLength, MasterMap.AsName(new string('a', 60))!.Length);
        // An emoji cut in half at the limit is left out whole.
        string cut = MasterMap.AsName(new string('a', DrawnWorlds.DrawnLand.MaxNameLength - 1) + "🐺")!;
        Assert.True(DrawnWorlds.DrawnLand.IsName(cut));
    }

    [Fact]
    public void AMarkersColourIsItsMarkerAndOneDrawnTwiceIsSaid()
    {
        var plains = MasterMap.Legend[(int)K.Plains];
        var yagluth = MasterMap.Markers[(int)MasterMap.Marker.Yagluth];
        byte[] rgba = Filled(256, plains.R, plains.G, plains.B);
        // A little off its colour, as a blurred dot is.
        Set(rgba, 256, 10, 20, (byte)(yagluth.R - 10), (byte)(yagluth.G + 12), yagluth.B);
        Set(rgba, 256, 40, 40, yagluth.R, yagluth.G, yagluth.B);

        var read = MasterMap.Read(Png.WriteRgba8(256, 256, rgba));

        Assert.Equal((84, 164), read.Map.Marked[MasterMap.Marker.Yagluth]);
        Assert.Equal(K.Plains, read.Map.At(84, 164));
        Assert.Equal([MasterMap.Marker.Yagluth], read.Twice);
        Assert.Equal([MasterMap.Marker.Yagluth], read.Map.Copy().MarkedTwice);
        Assert.Equal(0, read.Unknown);
    }

    [Fact]
    public void AMarkerDrawnBigTakesTheGroundRoundAllOfIt()
    {
        var swamp = MasterMap.Legend[(int)K.Swamp];
        var bonemass = MasterMap.Markers[(int)MasterMap.Marker.Bonemass];
        const int Side = MasterMap.SmallestPicture;
        byte[] rgba = Filled(Side, swamp.R, swamp.G, swamp.B);
        // An 11 × 11 dot: its middle pixel has no ground within 5 pixels.
        for (int y = 20; y <= 30; y++)
        {
            for (int x = 20; x <= 30; x++)
            {
                Set(rgba, Side, x, y, bonemass.R, bonemass.G, bonemass.B);
            }
        }

        var read = MasterMap.Read(Png.WriteRgba8(Side, Side, rgba));

        var (column, row) = read.Map.Marked[MasterMap.Marker.Bonemass];
        Assert.Equal(K.Swamp, read.Map.At(column, row));
        Assert.Equal(K.Swamp, read.Map.At(20 * MasterMap.Size / Side, 20 * MasterMap.Size / Side));
        Assert.Empty(read.Twice!);
    }

    [Fact]
    public void MarksOnOneCellAreSavedApartAndAllReadBack()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 300, K.Meadows);
        map.Start = (1000, 1000);
        map.Marked[MasterMap.Marker.Eikthyr] = (1000, 1000);
        map.Marked[MasterMap.Marker.Hildir] = (1000, 1000);

        var read = MasterMap.Read(map.ToPng());

        Assert.Equal((1000, 1000), read.Map.Start);
        var eikthyr = read.Map.Marked[MasterMap.Marker.Eikthyr];
        var hildir = read.Map.Marked[MasterMap.Marker.Hildir];
        Assert.NotEqual(eikthyr, hildir);
        Assert.NotEqual((1000, 1000), eikthyr);
        Assert.NotEqual((1000, 1000), hildir);
        // Each a cell away at most from where it was.
        Assert.InRange(Math.Max(Math.Abs(eikthyr.Column - 1000), Math.Abs(eikthyr.Row - 1000)), 1, 1);
        Assert.InRange(Math.Max(Math.Abs(hildir.Column - 1000), Math.Abs(hildir.Row - 1000)), 1, 1);
        Assert.Equal(K.Meadows, read.Map.At(1000, 1000));
        Assert.Equal(K.Meadows, read.Map.At(eikthyr.Column, eikthyr.Row));
        Assert.Equal(K.Meadows, read.Map.At(hildir.Column, hildir.Row));
    }

    [Fact]
    public void TheMarkersColoursAreFarFromEveryOtherColour()
    {
        var colours = MasterMap.Legend.Select(e => (e.R, e.G, e.B)).Append(MasterMap.StartColour).ToList();
        foreach (var m in MasterMap.Markers)
        {
            foreach (var (r, g, b) in colours)
            {
                Assert.True(Distance(m.R, m.G, m.B, r, g, b) > 2 * MasterMap.Tolerance, $"{m.Marker} is near {r:X2}{g:X2}{b:X2}");
            }
            colours.Add((m.R, m.G, m.B));
            Assert.Equal(DrawnWorlds.DrawnLand.MarkerPrefabs[(int)m.Marker], m.Prefab);
        }
    }

    private static double Distance(int r, int g, int b, int r2, int g2, int b2) => Math.Sqrt((r - r2) * (r - r2) + (g - g2) * (g - g2) + (b - b2) * (b - b2));

    [Fact]
    public void AStartOnACellUnlikeItsNeighboursKeepsThatCellsKind()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 300, K.Meadows);
        map.Disc(1000, 1010, 0, K.River);
        map.Start = (1000, 1010);

        var read = MasterMap.Read(map.ToPng());

        Assert.Equal(K.River, read.Map.At(1000, 1010));
        Assert.Equal(map.Stamp(), read.Map.Stamp());
    }

    [Fact]
    public void APictureOfAnotherSizeIsScaledAndItsColoursSnappedToTheLegend()
    {
        // A 256 × 256 picture: the top half Meadows a little off its colour, the bottom half a mauve far from the legend and
        // the markers.
        var meadows = MasterMap.Legend[(int)K.Meadows];
        const int Side = MasterMap.SmallestPicture;
        byte[] rgba = new byte[Side * Side * 4];
        for (int i = 0; i < Side * Side; i++)
        {
            (byte r, byte g, byte b) = i < Side * Side / 2 ? ((byte)(meadows.R + 6), (byte)(meadows.G - 5), meadows.B) : ((byte)200, (byte)100, (byte)200);
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (r, g, b, 255);
        }

        var read = MasterMap.Read(Png.WriteRgba8(Side, Side, rgba));

        Assert.Equal(K.Meadows, read.Map.At(0, 0));
        Assert.Equal(K.Meadows, read.Map.At(MasterMap.Size - 1, MasterMap.Size / 2 - 1));
        Assert.Equal(Side * Side / 2, read.Unknown);
        Assert.Equal((0, Side / 2), read.FirstUnknown);
        // The mauve is taken as the nearest colour of the legend all the same.
        Assert.Equal(MasterMap.Nearest(200, 100, 200).Kind, read.Map.At(0, MasterMap.Size - 1));
    }

    [Fact]
    public void TheStartColourIsTheStartAndTheGroundUnderItIsTheKindRoundIt()
    {
        var mountain = MasterMap.Legend[(int)K.Mountain];
        byte[] rgba = Filled(256, mountain.R, mountain.G, mountain.B);
        Set(rgba, 256, 10, 20, MasterMap.StartColour.R, MasterMap.StartColour.G, MasterMap.StartColour.B);

        var read = MasterMap.Read(Png.WriteRgba8(256, 256, rgba));

        // The picture is 8 times smaller than the map: its pixel (10, 20) covers cells 80..87 and 160..167, one start at
        // their middle.
        Assert.Equal((84, 164), read.Map.Start);
        Assert.Equal(K.Mountain, read.Map.At(84, 164));
        Assert.Equal(0, read.Starts);
    }

    [Fact]
    public void StartsDrawnFarApartAreCountedAndTheFirstKept()
    {
        byte[] rgba = Filled(2048, 0x92, 0xA7, 0x5C);
        foreach (var (x, y) in new[] { (100, 100), (101, 100), (900, 900), (1500, 200) })
        {
            Set(rgba, 2048, x, y, 255, 0, 255);
        }

        var read = MasterMap.Read(Png.WriteRgba8(2048, 2048, rgba));

        // The two touching pixels are one start, at their middle.
        Assert.Equal((101, 100), read.Map.Start);
        Assert.Equal(3, read.Starts);
        // Kept with the map (and its copies), for the Checks to say until the start is put again.
        Assert.Equal(3, read.Map.StartsDrawn);
        Assert.Equal(3, read.Map.Copy().StartsDrawn);
    }

    [Fact]
    public void APictureThatIsNotSquareIsRefused()
    {
        Assert.Contains("must be square", Assert.Throws<InvalidDataException>(() => MasterMap.Read(Png.WriteRgba8(4, 2, new byte[4 * 2 * 4]))).Message);
    }

    [Fact]
    public void APictureTooSmallIsRefusedWithTheSmallestSize()
    {
        const int Side = MasterMap.SmallestPicture - 1;

        var refused = Assert.Throws<InvalidDataException>(() => MasterMap.Read(Png.WriteRgba8(Side, Side, Filled(Side, 0x92, 0xA7, 0x5C))));
        var heightmap = Assert.Throws<InvalidDataException>(() => MasterMap.FromHeightmap(Png.WriteGray16(Side, Side, new ushort[Side * Side]), 0.1f, "Seed1"));

        Assert.Contains("255 × 255 pixels", refused.Message);
        Assert.Contains("at least 256 × 256", refused.Message);
        Assert.Contains("at least 256 × 256", heightmap.Message);
    }

    [Fact]
    public void CellsAndWorldPointsMeetAtTheCellsMiddles()
    {
        var (x, z) = MasterMap.CenterOf(0, 0);

        Assert.Equal((-MasterMap.Half + MasterMap.CellMetres / 2, MasterMap.Half - MasterMap.CellMetres / 2), (x, z));
        Assert.Equal((0, 0), MasterMap.CellOf(x, z));
        Assert.Equal((MasterMap.Size / 2, MasterMap.Size / 2), MasterMap.CellOf(1f, -1f));
        Assert.Equal((MasterMap.Size - 1, MasterMap.Size - 1), MasterMap.CellOf(20000f, -20000f));
    }

    private static byte[] Filled(int n, byte r, byte g, byte b)
    {
        byte[] rgba = new byte[n * n * 4];
        for (int i = 0; i < n * n; i++)
        {
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (r, g, b, 255);
        }
        return rgba;
    }

    private static void Set(byte[] rgba, int n, int x, int y, byte r, byte g, byte b)
    {
        int i = (y * n + x) * 4;
        (rgba[i], rgba[i + 1], rgba[i + 2]) = (r, g, b);
    }
}
