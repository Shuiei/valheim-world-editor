using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A mod's plugin DLL looked for in the BepInEx folders the editor knows (LocalGame.FindPlugin): in any folder under
/// plugins, the first BepInEx folder that has it, and none when no folder does.
/// </summary>
[Collection("DataDir")]
public sealed class LocalGamePluginTests : PretendHomeTestBase
{
    [Fact]
    public void APluginIsFoundInTheFirstFolderThatHasIt()
    {
        string first = Plugins("first"), second = Plugins("second"), third = Plugins("third");
        foreach (string plugins in new[] { second, third })
        {
            Directory.CreateDirectory(Path.Combine(plugins, "Trains"));
            File.WriteAllBytes(Path.Combine(plugins, "Trains", "Trains.dll"), [1]);
        }
        // Turned off in the first by a mod manager.
        File.WriteAllBytes(Path.Combine(first, "Trains.dll.old"), [1]);
        var settings = Settings("first", "second", "third");

        Assert.Equal((Path.Combine(second, "Trains", "Trains.dll"), Path.Combine(Home, "second", "BepInEx")), LocalGame.FindPlugin(settings, "Trains.dll"));
        Assert.Null(LocalGame.FindPlugin(settings, "Boats.dll"));
    }
}
