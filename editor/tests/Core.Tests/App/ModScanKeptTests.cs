using System.Text.Json.Nodes;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The installed mods' pieces read from a made-up mod's bundle and kept in the data folder (ModScan): with the mod's
/// texts and the game's, those without a Piece too; kept until the mods change, a kept reading of another format or of
/// other mods read again. Runs alone, without the player's own Valheim and profiles.
/// </summary>
[Collection("DataDir")]
public sealed class ModScanKeptTests : PretendHomeTestBase
{
    /// <summary>The reader made last holds its copies open: closed before the pretend home is deleted.</summary>
    protected override void ForgetMods()
    {
        ModBundles.Forget();
        ModManifests.Forget();
    }

    /// <summary>
    /// The mod's bundle: a stone (an item), a wall with its Piece that costs three of them and a seat on it, a dome and a post with
    /// snap points and no Piece, a second dome of the same name, and two prefabs that are no pieces: a rock without snap
    /// points and a club (an item).
    /// </summary>
    private static byte[] Bundle()
    {
        var b = new TestBundle("zetabundle");
        long stone = 0;
        b.Prefab("Stone", r =>
        {
            r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
            stone = r.Mono("ItemDrop", new Fields { ["m_itemData"] = new Fields { ["m_shared"] = new Fields { ["m_name"] = "$item_stone", ["m_itemType"] = 1 } } });
        });
        b.Prefab("zz_wall", r =>
        {
            r.Mono("ZNetView", new Fields { ["m_persistent"] = true });
            r.Mono("Piece", new Fields
            {
                ["m_name"] = "$piece_zz_wall",
                ["m_category"] = 3,
                ["m_resources"] = new List<Fields> { new() { ["m_resItem"] = Fields.Ref(stone), ["m_amount"] = 3, ["m_recover"] = true } },
            });
            r.Box((0, 1, 0), (2, 2, 0.5));
            // A seat on it, looking to its right.
            var seat = r.Child("seat", c => c.Rotation = CatalogueGame.Quarter);
            r.Mono("Chair", new Fields { ["m_attachPoint"] = Fields.Ref(seat.Tr) }, fields: [UnityField.Ref("m_attachPoint")]);
        });
        b.Prefab("zz_dome", r =>
        {
            r.Mono("WearNTear", new Fields { ["m_health"] = 100.0 });
            r.Box((0, 1, 0), (4, 2, 6));
            r.Child("snappoint_a", c => c.Position = (-2, 0, 0));
            r.Child("snappoint_b", c => c.Position = (2, 0, 0));
        });
        b.Prefab("zz_dome", r => r.Child("snappoint", c => c.Position = (0, 9, 0)));
        b.Prefab("zz_post", r =>
        {
            r.Child("snappoint_bottom");
            r.Child("snappoint_top", c => c.Position = (0, 2, 0));
        });
        b.Prefab("zz_rock", r => r.Box((0, 0, 0), (1, 1, 1)));
        b.Prefab("zz_club", r =>
        {
            r.Mono("ItemDrop");
            r.Child("snappoint");
        });
        return b.ToBytes();
    }

    /// <summary>The mod's DLL with the bundle in it and its English texts, in a profile's plugins; the profile's settings.</summary>
    private AppSettings Installed()
    {
        string mod = Path.Combine(Plugins("Default"), "Author-Zeta");
        Directory.CreateDirectory(mod);
        TestDll.Write(Path.Combine(mod, "Zeta.dll"), [("Zeta.Assets.zetabundle", Bundle())]);
        File.WriteAllText(Path.Combine(mod, "Zeta.English.json"), """{"piece_zz_wall":"Zeta wall","item_stone":"Not the game's"}""");
        return Settings("Default");
    }

    private static double[] Numbers(JsonNode? list) => [.. list!.AsArray().Select(v => v!.GetValue<double>())];

    [Fact]
    public void AModsPiecesAreReadFromItsBundleAndKept()
    {
        var settings = Installed();
        using var game = new TestGame();
        game.Resources([("localization_english", "English,Name\nitem_stone,Stone\n")]);
        var progress = new List<(int, int)>();

        var data = ModScan.Scan(settings, game.BundlesDir, new HashSet<string>(), again: true, (d, n) => progress.Add((d, n)));

        Assert.Equal([(0, 1)], progress);
        Assert.Equal(["zz_dome", "zz_post", "zz_wall"], data.Mods.Keys.Order(StringComparer.Ordinal));
        Assert.All(data.Mods.Values, m => Assert.Equal("Zeta", m), throwIfEmpty: true);
        // Named from the mod's texts, its item from the game's.
        Assert.Equal("Zeta wall", data.Entries["piece-cost"]["zz_wall"]["n"]!.GetValue<string>());
        Assert.Equal("Stone", data.Items["Stone"]);
        Assert.Equal(3, data.Entries["pieces"]["zz_wall"]["cat"]!.GetValue<int>());
        // Its front: the way its seat looks. None for the others.
        Assert.Equal(90, Assert.Single(data.Entries["piece-fronts"]).Value.GetValue<int>());
        Assert.True(data.Entries["piece-fronts"].ContainsKey("zz_wall"));
        // The first dome found, round its box; the post round its snap points.
        var dome = data.Entries["pieces"]["zz_dome"];
        Assert.Equal(2, dome["snap"]!.AsArray().Count);
        Assert.Equal([-2, 2, -3, 3, 0, 2], Numbers(dome["box"]));
        var post = data.Entries["pieces"]["zz_post"];
        Assert.Null(post["box"]);
        Assert.Equal("hammer", post["tool"]!.GetValue<string>());
        Assert.Equal([0, 1, 0, 0.05, 1, 0.05], Numbers(new JsonArray([.. data.Entries["piece-place"]["zz_post"]["c"]![0]!.AsArray().Skip(1).Take(6).Select(v => v!.DeepClone())])));

        // The same mods: the kept reading (no game's texts there to read the bundle with again).
        var kept = ModScan.Scan(settings, Path.Combine(Home, "no", "game", "at", "all"), new HashSet<string> { "zz_wall" });

        // A game update made the wall the game's own.
        Assert.Equal(["zz_dome", "zz_post"], kept.Mods.Keys.Order(StringComparer.Ordinal));
        Assert.All(kept.Entries.Values, e => Assert.DoesNotContain("zz_wall", e.Keys), throwIfEmpty: true);
        Assert.Equal(dome.ToJsonString(), kept.Entries["pieces"]["zz_dome"].ToJsonString());
        Assert.Equal("Stone", kept.Items["Stone"]);
    }

    [Fact]
    public void AKeptReadingsGapsAreLeftOut()
    {
        File.WriteAllText(ModScan.FilePath, """
            {"version":2,"stamp":"[]","kinds":{"pieces":{"zz_a":{"cat":2},"zz_none":null}},
             "items":{"Stone":"Stone","Odd":null},"mods":{"zz_a":"Mod A","zz_none":null}}
            """);

        var data = ModScan.Scan(Settings(), Home, new HashSet<string>());

        Assert.Equal(["zz_a"], data.Mods.Keys);
        Assert.Equal(["zz_a"], data.Entries["pieces"].Keys);
        Assert.Empty(data.Entries["prefabs"]);
        Assert.Equal(["Stone"], data.Items.Keys);

        // Nothing but the format and the stamp: a reading of no pieces.
        File.WriteAllText(ModScan.FilePath, """{"version":2,"stamp":"[]"}""");
        Assert.Equal(0, ModScan.Scan(Settings(), Home, new HashSet<string>()).Count);
    }

    [Theory]
    [InlineData("""{"version":1,"stamp":"[]","mods":{"zz_a":"Mod A"}}""")]
    [InlineData("""{"version":2,"stamp":"other mods","mods":{"zz_a":"Mod A"}}""")]
    [InlineData("""{"version":2,"mods":{"zz_a":"Mod A"}}""")]
    [InlineData("""{"stamp":"[]","mods":{"zz_a":"Mod A"}}""")]
    [InlineData("null")]
    public void AKeptReadingOfAnotherFormatOrOtherModsIsReadAgain(string kept)
    {
        File.WriteAllText(ModScan.FilePath, kept);

        Assert.Equal(0, ModScan.Scan(Settings(), Home, new HashSet<string>()).Count);

        // Kept anew, as this version writes it.
        var root = JsonNode.Parse(File.ReadAllText(ModScan.FilePath))!;
        Assert.Equal((2, "[]"), (root["version"]!.GetValue<int>(), root["stamp"]!.GetValue<string>()));
        Assert.Empty(root["mods"]!.AsObject());
    }

    [Fact]
    public void AReadingThatCannotBeKeptIsStillUsed()
    {
        // A folder where the file goes (another test may have left the file).
        File.Delete(ModScan.FilePath);
        Directory.CreateDirectory(ModScan.FilePath);
        try
        {
            using var log = Log.Listen();

            Assert.Equal(0, ModScan.Scan(Settings(), Home, new HashSet<string>()).Count);

            Assert.Contains(log.Lines, l => l.Contains("keeping the reading of the mods' pieces", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(ModScan.FilePath);
        }
    }

    [Fact]
    public void ABundlesReadingWithGapsGivesWhatItHas()
    {
        var data = ModScan.Data.Empty;
        ModScan.Take(data, new Dictionary<string, string>(), "Nothing");
        ModScan.Take(data, new Dictionary<string, string> { ["pieces"] = "null", ["piece-cost"] = "{}" }, "Nothing");
        Assert.Equal(0, data.Count);

        ModScan.Take(data, new Dictionary<string, string>
        {
            ["prefabs"] = """{"zz_none":{"p":1},"zz_plain":{"p":1},"zz_free":{"p":1}}""",
            ["pieces"] = """{"zz_none":null,"zz_plain":{"cat":1},"zz_free":{"cat":1}}""",
            ["piece-cost"] = """
                {"pieces":{"zz_plain":{"n":"Plain name","r":[null,[null,1,1],["Unknown",2,1],["Wood",2,1]]},"zz_free":{"st":"Forge"}},
                 "items":{"Wood":"Wood"}}
                """,
        }, "Zeta");

        Assert.Equal(["zz_free", "zz_plain"], data.Mods.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Plain name", data.Entries["piece-cost"]["zz_plain"]["n"]!.GetValue<string>());
        Assert.Equal("Forge", data.Entries["piece-cost"]["zz_free"]["st"]!.GetValue<string>());
        Assert.Equal(["Wood"], data.Items.Keys);
    }

    [Theory]
    [InlineData("Author-Thing", """{"name":""}""", "Thing")]
    [InlineData("Author-Thing", "{}", "Thing")]
    [InlineData("Author-Thing", "null", "Thing")]
    [InlineData("-Thing", null, "-Thing")]
    [InlineData("Thing-", null, "Thing-")]
    [InlineData("Thing", null, "Thing")]
    public void AModWithoutANameInItsManifestIsNamedAfterItsFolder(string folder, string? manifest, string name)
    {
        string mod = Path.Combine(Plugins("Default"), folder);
        Directory.CreateDirectory(mod);
        if (manifest != null)
        {
            File.WriteAllText(Path.Combine(mod, "manifest.json"), manifest); // nosemgrep
        }

        Assert.Equal(name, ModScan.ModName(Path.Combine(mod, "Some.dll")));
    }
}
