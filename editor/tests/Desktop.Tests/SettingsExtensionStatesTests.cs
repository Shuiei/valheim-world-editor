using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SettingsDialogRun;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What the Settings window says under each mod's extension and each add-on: running (the SDK sample's DLL, loaded as a
/// mod's would be), not running with why, a file that cannot be read, and an add-on waiting for the mod it serves. Runs
/// alone (the manifests and extensions are shared).
/// </summary>
[Collection("DataDir")]
public sealed class SettingsExtensionStatesTests : IDisposable
{
    private const string Sample = "ExampleVehicles.WorldEditor.dll";

    private readonly bool _defaults = LocalGame.SearchDefaultPlaces;

    public SettingsExtensionStatesTests() => LocalGame.SearchDefaultPlaces = false;

    /// <summary>Puts no manifest or extension back in use, the program's folder and the default places back.</summary>
    public void Dispose()
    {
        ModExtensions.Forget();
        ModManifests.Forget();
        AddOns.FolderForTests = null;
        LocalGame.SearchDefaultPlaces = _defaults;
    }

    /// <summary>The line under the switch with this label.</summary>
    private static string? Under(Window d, string label)
    {
        var box = d.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Content as string == label);
        var list = (Panel)box.Parent!;
        return ((TextBlock)list.Children[list.Children.IndexOf(box) + 1]).Text;
    }

    [AvaloniaFact]
    public async Task EachExtensionAndAddOnSaysItsState()
    {
        using var t = new Temp();
        AddOns.FolderForTests = t.Dir("program");
        // A folder with a manifest naming its extension; the path of that extension's file.
        string Offer(string folder, string dll, string more = "")
        {
            File.WriteAllText(Path.Combine(t.Dir(folder), ModManifests.FileName), $$"""{ "version": 1, "extension": "{{dll}}"{{more}} }""");
            return Path.Combine(t.Root, folder, dll);
        }
        string addOns = Path.Combine("program", AddOns.FolderName), plugins = Path.Combine("BepInEx", "plugins");
        string sample = Path.Combine(AppContext.BaseDirectory, Sample);
        File.Copy(sample, Offer(Path.Combine(addOns, "Running"), Sample));
        File.WriteAllText(Offer(Path.Combine(addOns, "Broken"), "Broken.dll"), "not a DLL");
        Offer(Path.Combine(addOns, "Missing"), "Missing.dll");
        Offer(Path.Combine(addOns, "Waiting"), "Waiting.dll", """, "serves": "Absent.dll" """);
        string mod = Offer(Path.Combine(plugins, "GoodMod"), Sample);
        File.Copy(sample, mod);
        Offer(Path.Combine(plugins, "GoneMod"), "Gone.dll");
        var settings = new AppSettings { BepInExFolders = { Path.Combine(t.Root, "BepInEx") } };
        settings.Extensions[mod] = ModExtensions.Sha256Of(mod);

        var owner = Owner();
        var shown = SettingsDialog.Show(owner, settings);
        var d = TestWindows.Shown(owner);

        string running = Lang.T("settings.extensionRunning"), unread = Lang.T("settings.extensionOff", "the file cannot be read");
        Assert.Equal(running, Under(d, "GoodMod · " + Sample));
        Assert.Equal(unread, Under(d, "GoneMod · Gone.dll"));
        Assert.Equal(running, Under(d, "Running"));
        Assert.Equal(Lang.T("settings.extensionFailed", ModExtensions.Offered.Single(x => x.Mod == "Broken").Error), Under(d, "Broken"));
        Assert.Equal(unread, Under(d, "Missing"));
        Assert.Equal(Lang.T("settings.addOnWaiting", "Absent.dll"), Under(d, Lang.T("settings.addOnFor", "Waiting", "Absent.dll")));
        Click(Buttons(d, "Cancel").Single());
        Assert.False(await shown);
    }
}
