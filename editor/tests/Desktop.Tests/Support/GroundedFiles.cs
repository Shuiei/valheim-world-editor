using System.Text.Json.Nodes;
using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A blueprint that keeps the ground it stood on, written for tests: a hut of a floor and three walls with a birch beside it,
/// over a cellar 2 m deep with a paved edge.
/// </summary>
internal static class GroundedFiles
{
    /// <summary>The hut and its ground, as the clipboard has them: 7 × 5 points, none at the corners.</summary>
    internal static JsonObject Clip()
    {
        const int W = 7, H = 5;
        JsonArray rel = [], wt = [], pnt = [];
        for (int i = 0; i < W * H; i++)
        {
            int x = i % W, z = i / W;
            bool corner = x is 0 or W - 1 && z is 0 or H - 1, cellar = x is > 1 and < 5 && z is > 0 and < 4;
            rel.Add(corner ? BlueprintGround.None : cellar ? -200 : x * 5);
            wt.Add(corner ? 0 : 255);
            foreach (int channel in new[] { 0, 0, 255, 0 })
            {
                pnt.Add(x == 1 ? channel : -255);
            }
        }
        return new JsonObject
        {
            ["w"] = W,
            ["h"] = H,
            ["rel"] = rel,
            ["wt"] = wt,
            ["pnt"] = pnt,
            ["objects"] = new JsonArray(Object("wood_floor", 0, 0, 0), Object("woodwall", 0, 1, 1), Object("woodwall", 0, 1, -1), Object("woodwall", 1, 1, 0, 90), Object("Beech1", -2, 0, 1, follow: true)),
            ["poly"] = new JsonArray(Point(-3, -2), Point(3, -2), Point(3, 2), Point(-3, 2)),
            ["name"] = "Cellar",
        };
        static JsonObject Point(int x, int z) => new() { ["gx"] = x, ["gz"] = z };
    }

    /// <summary>The ground alone.</summary>
    internal static BlueprintGround Ground() => BlueprintGround.FromClip(Clip())!;

    /// <summary>The line of the ground in a blueprint's file; null when it has none.</summary>
    internal static string? LineOf(string path) => File.ReadLines(path).SingleOrDefault(l => l.StartsWith(BlueprintGround.Header, StringComparison.Ordinal));

    /// <summary>Writes the blueprint into the folder; returns its path.</summary>
    /// <param name="dir">The folder, made when missing.</param>
    /// <param name="damaged">Whether its ground's data is cut short.</param>
    /// <param name="name">Its name.</param>
    internal static string Cellar(string dir, bool damaged = false, string name = "Cellar")
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, Homestead.FileName(name));
        string text = Homestead.Write(Clip(), name, "test", null, DateTime.Now, ground: Ground());
        string line = Ground().Line();
        File.WriteAllText(path, damaged ? text.Replace(line, line[..(line.LastIndexOf(';') + 9)], StringComparison.Ordinal) : text); // nosemgrep
        return path;
    }

    /// <summary>Deletes the blueprint's walls and birch from the plot it is open on: its floor stays.</summary>
    /// <param name="s">The plot's session.</param>
    internal static void TakeMostAway(EditSession s)
    {
        var things = s.Scene.Things;
        int floor = StableHash.Of("wood_floor");
        s.Commit("Delete", null, [.. Enumerable.Range(0, things.Count).Where(i => !things[i].Gone && things[i].Prefab != floor)], []);
    }

    /// <summary>An object of a copy.</summary>
    private static JsonObject Object(string name, float x, float y, float z, float turn = 0, bool follow = false) => new()
    {
        ["name"] = name,
        ["dx"] = x,
        ["dy"] = y,
        ["dz"] = z,
        ["rx"] = 0,
        ["ry"] = turn,
        ["rz"] = 0,
        ["scale"] = 0,
        ["follow"] = follow,
    };
}
