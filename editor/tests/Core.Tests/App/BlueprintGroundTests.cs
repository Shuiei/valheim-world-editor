using System.Text.Json.Nodes;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The ground a blueprint keeps in its #EditorGround line (BlueprintGround): the clipboard's own values come back as they
/// were, and a damaged, newer or oversized line is refused with a reason.
/// </summary>
public class BlueprintGroundTests
{
    /// <summary>A copy's ground of 3 × 2 points: a cellar, a point without ground, a painted one, a soft edge.</summary>
    internal static JsonObject Clip() => new()
    {
        ["w"] = 3,
        ["h"] = 2,
        ["rel"] = new JsonArray(0, -250, -32768, 5, 1200, 0),
        ["wt"] = new JsonArray(0, 255, 0, 85, 170, 255),
        ["pnt"] = new JsonArray(
            -255, -255, -255, -255, 255, 0, 0, 128, -255, -255, -255, -255,
            -255, 0, -255, 77, -255, -255, -255, -255, 0, 0, 255, 0),
        ["objects"] = new JsonArray(),
    };

    /// <summary>A list of a copy, as whole numbers.</summary>
    internal static int[] Values(JsonObject clip, string list) => [.. clip[list]!.AsArray().Select(v => (int)v!)];

    /// <summary>The bytes of a ground of one point: its flags, its height's difference (as packed), weight and paint.</summary>
    private static byte[] Point(byte flags, uint difference) =>
        [flags, (byte)difference, (byte)(difference >> 8), (byte)(difference >> 16), (byte)(difference >> 24), 255, 0, 0, 0, 0];

    /// <summary>Why a line is refused.</summary>
    private static string Refused(string line) => Assert.Throws<InvalidDataException>(() => BlueprintGround.Read(line)).Message;

    [Fact]
    public void TheClipboardsGroundComesBackAsItWas()
    {
        var clip = Clip();
        string line = BlueprintGround.FromClip(clip)!.Line();
        Assert.StartsWith("#EditorGround:1;3;2;", line, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', line);

        var back = new JsonObject { ["w"] = 1, ["h"] = 1, ["rel"] = new JsonArray(-32768) };
        BlueprintGround.Read(line).IntoClip(back);

        Assert.Equal((3, 2), ((int)back["w"]!, (int)back["h"]!));
        foreach (string list in new[] { "rel", "wt", "pnt" })
        {
            Assert.Equal(Values(clip, list), Values(back, list));
        }
    }

    [Fact]
    public void ABuildingSiteOf100MetresTakesAFewTensOfKilobytes()
    {
        const int Side = 101;
        var clip = new JsonObject
        {
            ["w"] = Side,
            ["h"] = Side,
            ["rel"] = new JsonArray([.. Enumerable.Range(0, Side * Side).Select(i => (JsonNode)(int)(300 * Math.Sin(i % Side / 9.0) * Math.Cos(i / Side / 7.0)))]),
            ["wt"] = new JsonArray([.. Enumerable.Repeat(255, Side * Side).Select(v => (JsonNode)v)]),
            ["pnt"] = new JsonArray([.. Enumerable.Repeat(-255, Side * Side * 4).Select(v => (JsonNode)v)]),
        };
        string line = BlueprintGround.FromClip(clip)!.Line();
        Assert.InRange(line.Length, 100, 40_000);
        Assert.Equal(Values(clip, "rel"), BlueprintGround.Read(line).Rel);
    }

    [Fact]
    public void ACopyWithoutGroundOrThatABlueprintCannotHoldHasNone()
    {
        static void None(string key, JsonNode? value)
        {
            var clip = Clip();
            clip[key] = value;
            Assert.Null(BlueprintGround.FromClip(clip));
        }
        None("rel", new JsonArray(-32768, -32768, -32768, -32768, -32768, null));
        None("rel", new JsonArray(0, 0, 0, 0, 0, 1_000_001));
        None("rel", new JsonArray(0, 0));
        None("rel", null);
        None("wt", new JsonArray(0));
        None("wt", null);
        None("pnt", new JsonArray(0));
        None("pnt", null);
        None("w", 0);
        None("w", BlueprintGround.MaxSide + 1);
        None("h", 0);
        None("h", BlueprintGround.MaxSide + 1);
        Assert.NotNull(BlueprintGround.FromClip(Clip()));
    }

    [Theory]
    [InlineData("#Name:Hut", "it is no ground")]
    [InlineData("#EditorGround:", "its size is not readable")]
    [InlineData("#EditorGround:1;3", "its size is not readable")]
    [InlineData("#EditorGround:1;-3;2;AAAA", "its size is not readable")]
    [InlineData("#EditorGround:1;NaN;2;AAAA", "its size is not readable")]
    [InlineData("#EditorGround:1;99999999999;2;AAAA", "its size is not readable")]
    [InlineData("#EditorGround:2;3;2;AAAA", "it is of version 2, and this editor reads version 1")]
    [InlineData("#EditorGround:1;0;2;AAAA", "its size (0 × 2) is not one a blueprint can have")]
    [InlineData("#EditorGround:1;2;1202;AAAA", "its size (2 × 1202) is not one a blueprint can have")]
    [InlineData("#EditorGround:1;60000;60000;AAAA", "its size (60000 × 60000) is not one a blueprint can have")]
    [InlineData("#EditorGround:1;3;2;not base64!", "its data is damaged (not base64)")]
    [InlineData("#EditorGround:1;3;2;", "its data is damaged (not 3 × 2 points)")]
    [InlineData("#EditorGround:1;3;2;AAAAAAAA", "its data is damaged")]
    public void ALineThatIsNotAGroundsIsRefused(string line, string why) => Assert.Equal(why, Refused(line));

    [Fact]
    public void DataOfAnotherLengthIsRefused()
    {
        byte[] raw = [.. Point(16, 0), .. Point(16, 0)];
        Assert.Equal("its data is damaged (not 3 × 1 points)", Refused(BlueprintGround.LineOf(3, 1, raw)));
        Assert.Equal("its data is damaged (not 1 × 1 points)", Refused(BlueprintGround.LineOf(1, 1, raw)));
        // What unpacks to a thousand times its size stops at the size said.
        string bomb = BlueprintGround.LineOf(2, 2, new byte[50_000_000]);
        Assert.InRange(bomb.Length, 0, 100_000);
        Assert.Equal("its data is damaged (not 2 × 2 points)", Refused(bomb));
    }

    [Fact]
    public void ACutOrChangedLineIsRefused()
    {
        string line = BlueprintGround.FromClip(Clip())!.Line();
        int data = "#EditorGround:1;3;2;".Length;
        Assert.StartsWith("its data is damaged", Refused(line[..(data + (line.Length - data) / 8 * 4)]), StringComparison.Ordinal);
        byte[] packed = Convert.FromBase64String(line[data..]);
        // The checksum at the end.
        packed[^1] ^= 1;
        Assert.Equal("its data is damaged", Refused(line[..data] + Convert.ToBase64String(packed)));
    }

    [Fact]
    public void PointsTheEditorDoesNotWriteAreRefused()
    {
        Assert.Equal(1, BlueprintGround.Read(BlueprintGround.LineOf(1, 1, Point(16, 2))).Rel[0]);
        Assert.Equal(-1, BlueprintGround.Read(BlueprintGround.LineOf(1, 1, Point(16, 1))).Rel[0]);
        Assert.Equal("its data is damaged (a point is not one)", Refused(BlueprintGround.LineOf(1, 1, Point(32, 0))));
        Assert.Equal("its data is damaged (a height is out of range)", Refused(BlueprintGround.LineOf(1, 1, Point(16, uint.MaxValue))));
        // The height that means "no ground" is not one a point can have.
        Assert.Equal("its data is damaged (a height is out of range)", Refused(BlueprintGround.LineOf(1, 1, Point(16, 65535))));
        Assert.Equal("it holds no ground", Refused(BlueprintGround.LineOf(1, 1, Point(0, 0))));
    }

    [Fact]
    public void AListOfBlueprintsTellsAGroundByItsStart()
    {
        Assert.True(BlueprintGround.IsGround("#EditorGround:1;3;2;not looked at"));
        Assert.False(BlueprintGround.IsGround("#EditorGround:2;3;2;AAAA"));
        Assert.False(BlueprintGround.IsGround("#EditorGround:1;0;2;AAAA"));
        Assert.False(BlueprintGround.IsGround("#Pieces"));
    }
}
