using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;

namespace ValheimRAFT.WorldEditor.Tests;

/// <summary>
/// The editor as the add-on sees it: the player's Valheim and the mod's plugin where the test puts them (none by
/// default), each look for the plugin counted.
/// </summary>
internal sealed class FakeHost : IEditorHost, IGameData
{
    /// <summary>The mod's plugin file the editor finds; null: none.</summary>
    public string? Plugin { get; set; }

    /// <summary>How often the add-on looked for the mod's plugin.</summary>
    public int Looks { get; private set; }

    public string? GameManagedFolder { get; set; }

    public ILiveGame? Live => null;

    public IGameData Game => this;

    public IReadOnlyList<BepInExFolder> BepInExFolders => [];

    public string DataFolder => "";

    public IWorldGameData World { get; } = new NoWorldGameData();

    public string? Setting(string file, string section, string key) => null;

    public PluginFile? FindPlugin(string dllName)
    {
        Looks++;
        return dllName == WorldEditor.Looks.Plugin && Plugin != null ? new PluginFile(Plugin, Path.GetDirectoryName(Plugin)!) : null;
    }

    public void Redraw()
    {
    }

    public IReadOnlyList<GameComponent> Components(string scriptClass) => [];
}
