using System.Numerics;
using System.Text.Json.Nodes;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A blueprint file with the ground its building stood on: written by Homestead.Write, listed, its details changed, and
/// read back as the copy it was made from.
/// </summary>
public class BlueprintWithGroundTests
{
    private static JsonObject Object(string name, float x, float y, float z, bool follow = false)
    {
        var o = new JsonObject { ["name"] = name, ["dx"] = x, ["dy"] = y, ["dz"] = z, ["rx"] = 0, ["ry"] = 90, ["rz"] = 0, ["scale"] = 0 };
        if (follow)
        {
            o["follow"] = true;
        }
        return o;
    }

    /// <summary>A copy off centre and above its anchor, with a tree, on the ground of <see cref="BlueprintGroundTests"/>.</summary>
    private static JsonObject Clip()
    {
        var clip = BlueprintGroundTests.Clip();
        clip["objects"] = new JsonArray(Object("woodwall", 5, 3, -2), Object("Beech1", 1, 0.25f, 0, follow: true), Object("wood_floor", 6, 2, -2));
        return clip;
    }

    /// <summary>The copy as a file, with its ground or not.</summary>
    private static string File(bool ground = true) =>
        Homestead.Write(Clip(), "Hut", "Tester", null, new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Local), "On a slope", ["house"], ground ? BlueprintGround.FromClip(Clip()) : null);

    private static JsonObject Read(string text, out BlueprintFormats.Parsed parsed)
    {
        parsed = BlueprintFormats.Parse("hut.blueprint", text);
        return BlueprintFormats.ToClip(parsed, _ => true, out _);
    }

    [Fact]
    public void TheBuildingAndItsGroundComeBackAsCopied()
    {
        var clip = Read(File(), out var parsed);
        Assert.Null(parsed.GroundProblem);
        Assert.Equal(0, parsed.SkippedLines);
        Assert.Equal("Hut", (string)clip["name"]!);
        foreach (string list in new[] { "rel", "wt", "pnt" })
        {
            Assert.Equal(BlueprintGroundTests.Values(Clip(), list), BlueprintGroundTests.Values(clip, list));
        }
        // Where they were from the anchor: not centred again, nor put down on the lowest piece.
        var objects = clip["objects"]!.AsArray().ToDictionary(o => (string)o!["name"]!, o => o!);
        Assert.Equal(new Vector3(5, 3, -2), At(objects["woodwall"]));
        Assert.Equal(new Vector3(6, 2, -2), At(objects["wood_floor"]));
        Assert.Equal(new Vector3(1, 0.25f, 0), At(objects["Beech1"]));
        // The tree still follows the ground, the pieces do not.
        Assert.True((bool)objects["Beech1"]["follow"]!);
        Assert.False((bool?)objects["woodwall"]["follow"] ?? false);
        // The outline goes round both.
        var poly = clip["poly"]!.AsArray().Select(p => ((float)p!["gx"]!, (float)p["gz"]!)).ToList();
        Assert.Equal([(-1f, -3f), (7f, -3f), (7f, 1f), (-1f, 1f)], poly);
        static Vector3 At(JsonNode o) => new((float)o["dx"]!, (float)o["dy"]!, (float)o["dz"]!);
    }

    [Fact]
    public void WithoutItsGroundNothingOfItIsWritten()
    {
        string text = File(ground: false);
        Assert.DoesNotContain("#EditorGround", text, StringComparison.Ordinal);
        Assert.DoesNotContain("follow", text, StringComparison.Ordinal);
        Assert.False(Homestead.Read("hut.blueprint", text.Split('\n')).Ground);
        var clip = Read(text, out var parsed);
        Assert.Null(parsed.Ground);
        Assert.All(BlueprintGroundTests.Values(clip, "rel"), v => Assert.Equal(BlueprintGround.None, v));
    }

    [Fact]
    public void ADamagedGroundIsLeftOutAndTheBuildingIsRead()
    {
        string text = File();
        int at = text.IndexOf("#EditorGround", StringComparison.Ordinal);
        string damaged = text[..(at + 30)] + text[text.IndexOf('\n', at)..];
        var clip = Read(damaged, out var parsed);
        Assert.Null(parsed.Ground);
        Assert.StartsWith("its data is damaged", parsed.GroundProblem, StringComparison.Ordinal);
        Assert.Equal(3, clip["objects"]!.AsArray().Count);
        // Without the ground, nothing follows it and the lowest piece is at the anchor, as any blueprint's.
        Assert.All(clip["objects"]!.AsArray(), o => Assert.False((bool?)o!["follow"] ?? false));
        Assert.Equal(0, clip["objects"]!.AsArray().Min(o => (float)o!["dy"]!));
        Assert.All(BlueprintGroundTests.Values(clip, "rel"), v => Assert.Equal(BlueprintGround.None, v));
    }

    [Fact]
    public void TheListSaysItAndNewDetailsKeepIt()
    {
        string text = File();
        var entry = Homestead.Read("hut.blueprint", text.Split('\n'));
        Assert.True(entry.Ground);
        Assert.Equal(3, entry.Pieces);
        string renamed = Homestead.WithDetails(text, new("Longhouse", "Moved in", ["wood"]));
        Assert.Contains(BlueprintGround.FromClip(Clip())!.Line(), renamed.Split('\n'));
        Assert.Equal("Longhouse", Homestead.Read("x.blueprint", renamed.Split('\n')).Name);
        Read(renamed, out var parsed);
        Assert.NotNull(parsed.Ground);
        Assert.Contains(parsed.Pieces, p => p is { Name: "Beech1", Follow: true });
    }

    // Homestead and PlanBuild skip a header they do not know up to the next one they do: a line after "#Pieces" would
    // take the pieces under it with it.
    [Fact]
    public void TheEditorsLinesComeBeforeThePieces()
    {
        var lines = File().Split('\n').ToList();
        int pieces = lines.IndexOf("#Pieces");
        Assert.True(pieces > 0);
        Assert.All(lines.Skip(pieces + 1), l => Assert.DoesNotContain('#', l));
        Assert.Contains(lines.Take(pieces), l => l.EndsWith(";editor;follow;1", StringComparison.Ordinal));
    }
}
