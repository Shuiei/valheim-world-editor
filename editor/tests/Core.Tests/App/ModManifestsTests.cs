using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The mods' worldeditor.json manifests (ModManifests) in the settings' plugins folders, at any depth: what they say of
/// data keys (label, read-only, help) and prefabs (hidden, group, data holders), the game scripts an extension reads; a file of another version, or not JSON, skipped; entries
/// not in the expected form left out; the newest file winning a name two say something of. Runs alone, without the player's
/// own Valheim and profiles.
/// </summary>
[Collection("DataDir")]
public sealed class ModManifestsTests : ModManifestsTestBase
{
    [Fact]
    public void AManifestNamesDataAndHidesAndGroupsPrefabs()
    {
        Manifest("SomeMod/Assets", """
            {
              // Comments and trailing commas are fine.
              "version": 1,
              "data": {
                "Mod_Parent": { "label": "Parent vehicle", "readOnly": true, "help": "The vehicle this piece is part of." },
                "Mod_Place": { "label": "Place on the vehicle" },
              },
              "prefabs": {
                "BoundaryChunk": { "hidden": true },
                "hull_rib": { "group": "Hulls" },
              },
            }
            """);

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal(new ModManifests.DataNote("Parent vehicle", true, "The vehicle this piece is part of."), ModManifests.DataOf("Mod_Parent"));
        Assert.Equal(new ModManifests.DataNote("Place on the vehicle", false, null), ModManifests.DataOf("Mod_Place"));
        Assert.Null(ModManifests.DataOf("Mod_Turn"));
        Assert.Null(ModManifests.DataOf(null));
        Assert.True(ModManifests.IsHidden("BoundaryChunk"));
        Assert.False(ModManifests.IsHidden("hull_rib"));
        Assert.Equal("Hulls", ModManifests.PrefabOf("hull_rib")?.Group);
        Assert.Null(ModManifests.PrefabOf("woodwall"));
    }

    // A data key whose name a mod's DLL does not hold as text (made while the game runs) is named by the manifest that
    // lists it: the inspector showed it as # and its hash, with the manifest's label lost.
    [Fact]
    public void AManifestsDataKeysNameTheirHashes()
    {
        Manifest("CornerMod", """{ "version": 1, "data": { "CornerMod_Corner3": { "label": "Third corner" } } }""");
        int hash = TerrainEditor.Save.StableHash.Of("CornerMod_Corner3");
        Assert.Null(TerrainEditor.Terrain.ZdoKeys.NameOf(hash));

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal("CornerMod_Corner3", ModManifests.KeyNameOf(hash));
        Assert.Equal("CornerMod_Corner3", TerrainEditor.Terrain.ZdoKeys.NameOf(hash));
        Assert.Null(ModManifests.KeyNameOf(hash + 1));
    }

    [Fact]
    public void AManifestTellsItsDataHoldersAndTheGameScriptsAndSettingsFilesItsExtensionReads()
    {
        string mod = Path.Combine(Dir, "BepInEx", "plugins", "DigMod");
        Directory.CreateDirectory(mod);
        File.WriteAllBytes(Path.Combine(mod, "Dig.dll"), [0]);
        File.WriteAllText(Path.Combine(mod, ModManifests.FileName), """
            {
              "version": 1,
              "extension": "Dig.dll",
              "gameComponents": ["TerrainOp", "TerrainOp", "Ship", "3d", "bad name", 7, ""],
              "settingsFiles": ["sam.dig.cfg", "sam.dig.cfg", "../up.cfg", "sub/in.cfg", "dig.txt", ".cfg", 3],
              "prefabs": { "dig_record": { "data": true }, "dig_tool": { "hidden": true }, "dig_bad": { "data": "yes" } }
            }
            """);

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.True(ModManifests.IsData(TerrainEditor.Save.StableHash.Of("dig_record")));
        Assert.False(ModManifests.IsData(TerrainEditor.Save.StableHash.Of("dig_tool")));
        Assert.Null(ModManifests.PrefabOf("dig_bad"));
        Assert.Contains(TerrainEditor.Save.StableHash.Of("dig_record"), ModManifests.DataPrefabs);
        // The made-up example mod's own data holder, from the manifest every test has.
        Assert.True(ModManifests.IsData(TerrainEditor.Save.StableHash.Of(ExampleMod.Fleet)));
        var offered = Assert.Single(ModManifests.Extensions);
        Assert.Equal(["TerrainOp", "Ship"], offered.GameComponents);
        Assert.Equal(["sam.dig.cfg"], offered.SettingsFiles);
    }

    [Fact]
    public void AManifestLyingInPluginsItselfOffersNoExtension()
    {
        string mod = Path.Combine(Dir, "BepInEx", "plugins", "SomeMod");
        Directory.CreateDirectory(mod);
        File.WriteAllBytes(Path.Combine(mod, "Some.dll"), [0]);
        File.WriteAllText(Path.Combine(Dir, "BepInEx", "plugins", ModManifests.FileName),
            """{ "version": 1, "extension": "SomeMod/Some.dll", "data": { "k": { "label": "x" } } }""");

        Assert.Equal(1, ModManifests.Refresh(Settings));

        // What it says of data is still used; the DLL is not offered under the name "plugins".
        Assert.Equal("x", ModManifests.DataOf("k")?.Label);
        Assert.Empty(ModManifests.Extensions);
    }

    [Theory]
    [InlineData("""{ "data": {} }""")]
    [InlineData("""{ "version": 2, "data": { "k": { "label": "x" } } }""")]
    [InlineData("""{ "version": "1", "data": { "k": { "label": "x" } } }""")]
    [InlineData("""[1, 2]""")]
    [InlineData("""not json""")]
    public void AFileThatIsNotAManifestOfThisVersionIsSkipped(string json)
    {
        Manifest("Mod", json);

        Assert.Equal(0, ModManifests.Refresh(Settings));
        Assert.Null(ModManifests.DataOf("k"));
    }

    [Fact]
    public void EntriesNotInTheExpectedFormAreLeftOut()
    {
        Manifest("Mod", $$"""
            {
              "version": 1,
              "data": {
                "good": { "label": "Good" },
                "number": { "label": 3 },
                "empty": { "label": " " },
                "long": { "label": "{{new string('x', 201)}}" },
                "flag": { "readOnly": "yes" },
                "list": [1]
              },
              "prefabs": { "good": { "group": "G" }, "flag": { "hidden": 1 } }
            }
            """);

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal("Good", ModManifests.DataOf("good")?.Label);
        foreach (string bad in (string[])["number", "empty", "long", "flag", "list"])
        {
            Assert.Null(ModManifests.DataOf(bad));
        }
        Assert.Equal("G", ModManifests.PrefabOf("good")?.Group);
        Assert.Null(ModManifests.PrefabOf("flag"));
    }

    // The side of a prefab that is its front: whole degrees from 0 to 359, else its entry is left out, with a line in the log.
    [Theory]
    [InlineData("0", 0)]
    [InlineData("270", 270)]
    [InlineData("359", 359)]
    [InlineData("360", null)]
    [InlineData("-90", null)]
    [InlineData("12.5", null)]
    [InlineData("\"left\"", null)]
    public void AManifestTellsAPrefabsFront(string told, int? front)
    {
        Manifest("Mod", $$"""{ "version": 1, "prefabs": { "zz_cab": { "group": "G", "front": {{told}} }, "zz_other": { "group": "G" } } }""");

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal(front, ModManifests.PrefabOf("zz_cab")?.Front);
        Assert.Equal(front, TerrainEditor.Editing.PieceFronts.Of("zz_cab"));
        Assert.Equal(front == null, ModManifests.PrefabOf("zz_cab") == null);
        Assert.NotNull(ModManifests.PrefabOf("zz_other"));
        Assert.Null(ModManifests.PrefabOf("zz_other")!.Front);
    }

    // The model an object is drawn with when none is found under its prefab's name: 1 to 200 characters, else its entry is
    // left out, with a line in the log.
    [Theory]
    [InlineData("\"anchor_rope\"", "anchor_rope")]
    [InlineData("\"\"", null)]
    [InlineData("4", null)]
    [InlineData("[\"anchor_rope\"]", null)]
    public void AManifestTellsAPrefabsModel(string told, string? model)
    {
        Manifest("Mod", $$"""{ "version": 1, "prefabs": { "zz_anchor": { "model": {{told}} }, "zz_other": { "group": "G" } } }""");

        Assert.Equal(1, ModManifests.Refresh(Settings));

        Assert.Equal(model, ModManifests.PrefabOf("zz_anchor")?.Model);
        Assert.Equal(model == null, ModManifests.PrefabOf("zz_anchor") == null);
        Assert.Null(ModManifests.PrefabOf("zz_other")!.Model);
    }

    [Fact]
    public void TheNewestFileWinsANameTwoSayAnythingOf()
    {
        string old = Manifest("Old", """{ "version": 1, "data": { "shared": { "label": "Old" }, "own": { "label": "Mine" } } }""");
        string newer = Manifest("New", """{ "version": 1, "data": { "shared": { "label": "New" } } }""");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-1));
        File.SetLastWriteTimeUtc(newer, DateTime.UtcNow);

        Assert.Equal(2, ModManifests.Refresh(Settings));

        Assert.Equal("New", ModManifests.DataOf("shared")?.Label);
        Assert.Equal("Mine", ModManifests.DataOf("own")?.Label);
    }

    [Fact]
    public void WithoutManifestsNothingIsSaidAndTheOldNotesGo()
    {
        string path = Manifest("Mod", """{ "version": 1, "prefabs": { "p": { "hidden": true } } }""");
        ModManifests.Refresh(Settings);
        int before = ModManifests.Generation;
        File.Delete(path);

        Assert.Equal(0, ModManifests.Refresh(Settings));

        Assert.False(ModManifests.IsHidden("p"));
        Assert.NotEqual(before, ModManifests.Generation);
        Assert.Equal(0, ModManifests.Refresh(new AppSettings { BepInExFolders = [Path.Combine(Dir, "missing")] }));
    }
}
