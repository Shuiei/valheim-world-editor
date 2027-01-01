using System.Diagnostics;
using System.Text.Json.Nodes;
using TerrainEditor.Export;

namespace TerrainEditor.Desktop;

/// <summary>The command that writes the Workshop's building as a 3D model.</summary>
public static partial class Driver
{
    /// <summary>The 'export' command (see the class summary).</summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdExport(Call call)
    {
        if (call.Args is [var file])
        {
            ExportDialog.AskPath = (_, _, _) => Task.FromResult(call.Args.FirstOrDefault());
            return new JsonObject { ["asked"] = file }.ToJsonString();
        }
        float longest = call.F(0);
        bool rooms = call.Args[1] == "rooms";
        string path = string.Join(' ', call.Args.Skip(rooms ? 2 : 1));
        var format = Enum.GetValues<ModelFormat>().First(f => path.EndsWith("." + BuildingExport.Extension(f), StringComparison.OrdinalIgnoreCase));
        var shown = call.W.View.ShownNow() ?? throw new InvalidOperationException("no building, or no Valheim");
        var clock = Stopwatch.StartNew();
        return await Task.Run(() =>
        {
            var read = BuildingReader.Read(shown, Path.GetFileNameWithoutExtension(path), CancellationToken.None);
            double readIn = clock.Elapsed.TotalSeconds;
            var settings = new PrintSettings(1) { EmptyRooms = rooms };
            var made = BuildingExport.Write(read.Scene, format, read.Scene.Bounds() is { } bounds ? settings with { Scale = PrintModel.ScaleFor(bounds, longest * 10, settings) } : settings,
                path, null, CancellationToken.None);
            return new JsonObject
            {
                ["objects"] = read.Scene.Objects.Count,
                ["missing"] = new JsonArray([.. read.Missing.Select(m => JsonValue.Create(m))]),
                ["hidden"] = read.Hidden,
                ["triangles"] = made?.Mesh.Triangles.Length / 3,
                ["size"] = made?.Size.ToString(),
                ["thickened"] = made?.Thickened,
                ["loose"] = made?.Loose,
                ["largestLoose"] = made?.LargestLoose,
                ["readSeconds"] = readIn,
                ["seconds"] = clock.Elapsed.TotalSeconds,
            }.ToJsonString();
        });
    }
}
