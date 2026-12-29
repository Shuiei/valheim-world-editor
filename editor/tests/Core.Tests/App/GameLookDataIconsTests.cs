using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;
using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// The minimap's location icons (GameLookData.ReadLocationIcons) from a made-up game: each icon's part of its sprite's
/// texture, or of the sprite atlas's packing it, rows top first; one that cannot be read is left out.
/// </summary>
public class GameLookDataIconsTests
{
    /// <summary>Unity's class ids of a sprite and of a sprite atlas.</summary>
    private const int SpriteClass = 213, SpriteAtlasClass = 687078895;

    /// <summary>The scene's bundle, and the one it needs, which has the minimap.</summary>
    private const string Main = "scene_main", Shared = "scene_shared";

    private static UnityField Key(string name) => Struct("pair", name,
        Struct("GUID", "first", Of("unsigned int", "data[0]"), Of("unsigned int", "data[1]"), Of("unsigned int", "data[2]"), Of("unsigned int", "data[3]")),
        Of("SInt64", "second"));

    private static UnityField[] RenderData() =>
    [
        Ref("texture"),
        Struct("Rectf", "textureRect", Of("float", "x"), Of("float", "y"), Of("float", "width"), Of("float", "height")),
        Of("unsigned int", "settingsRaw"),
    ];

    private static readonly UnityField Sprite = Struct("Sprite", "Base", Text("m_Name"), Key("m_RenderDataKey"), Ref("m_SpriteAtlas"), Struct("SpriteRenderData", "m_RD", RenderData()));

    private static readonly UnityField SpriteAtlas = Struct("SpriteAtlas", "Base", Text("m_Name"),
        List("m_RenderDataMap", Struct("pair", "data", Key("first"), Struct("SpriteAtlasData", "second", RenderData()))));

    private static readonly UnityField Icons = List("m_locationIcons", Struct("LocationSpriteData", "data", Text("m_name"), Ref("m_icon")));

    /// <summary>A sprite's key: a GUID of this first word, and a number.</summary>
    private static Fields KeyOf(uint word, long number) => new() { ["first"] = new Fields { ["data[0]"] = word, ["data[1]"] = 2u, ["data[2]"] = 3u, ["data[3]"] = 4u }, ["second"] = number };

    /// <summary>What is drawn: a rectangle of a texture, and the packing's settings.</summary>
    private static Fields Drawn(long texture, double x, double y, double width, double height, uint settings = 0) => new()
    {
        ["texture"] = Fields.Ref(texture),
        ["textureRect"] = new Fields { ["x"] = x, ["y"] = y, ["width"] = width, ["height"] = height },
        ["settingsRaw"] = settings,
    };

    private static long AddSprite(TestBundle b, Fields drawn, long atlas = 0, Fields? key = null) => b.Assets.Add(SpriteClass, Sprite, new Fields
    {
        ["m_Name"] = "icon",
        ["m_RenderDataKey"] = key ?? KeyOf(1, 1),
        ["m_SpriteAtlas"] = Fields.Ref(atlas),
        ["m_RD"] = drawn,
    });

    /// <summary>
    /// A texture 2 wide and 3 high of a Unity format (RGBA32 unless given): its pixels, bottom row first, each of its
    /// number in red, green, blue and alpha.
    /// </summary>
    private static long AddTexture(TestBundle b, int format = 4) =>
        TestAssets.Texture(b, "icons", 2, 3, format, 1, [.. Enumerable.Range(0, 6).SelectMany(i => Enumerable.Repeat((byte)i, 4))]);

    /// <summary>A game whose main scene has a minimap with these icons (name, path id), in the bundle the scene needs.</summary>
    private static TestGame Game(Func<TestBundle, List<(string Name, long Icon)>> icons)
    {
        var game = new TestGame();
        var main = game.Bundle(Main);
        main.WithContents = false;
        main.Assets.Add(UnityClass.GameObject, UnityTypes.GameObject, new Fields { ["m_Name"] = "_Scene", ["m_IsActive"] = true });
        var shared = game.Bundle(Shared);
        shared.WithContents = false;
        long go = shared.Assets.Add(UnityClass.GameObject, UnityTypes.GameObject, new Fields { ["m_Name"] = "Minimap", ["m_IsActive"] = true });
        var listed = icons(shared).Select(i => new Fields { ["m_name"] = i.Name, ["m_icon"] = Fields.Ref(i.Icon) }).ToList();
        shared.Mono(go, "Minimap", new Fields { ["m_locationIcons"] = listed }, fields: [Icons]);
        game.Manifest("aaaabbbbccccddddeeeeffff00001111", Main, "Assets/Scenes/main.unity");
        game.Needs(Main, Shared);
        game.Save();
        return game;
    }

    /// <summary>The bytes of pixels of these numbers.</summary>
    private static byte[] Pixels(params int[] numbers) => [.. numbers.SelectMany(i => Enumerable.Repeat((byte)i, 4))];

    [Fact]
    public void AnIconIsItsPartOfTheTextureTopRowFirst()
    {
        using var game = Game(b =>
        {
            long texture = AddTexture(b);
            return
            [
                ("Start", AddSprite(b, Drawn(texture, 1, 1, 1, 2))),
                ("Trader", AddSprite(b, Drawn(texture, 0, 0, 2, 1))),
                // The same name again: the first is kept.
                ("Start", AddSprite(b, Drawn(texture, 0, 0, 1, 1))),
            ];
        });

        var icons = GameLookData.ReadLocationIcons(game.Bundles());

        Assert.Equal(["Start", "Trader"], icons.Keys.Order(StringComparer.Ordinal));
        // The right column's upper two pixels, 3 below 5.
        Assert.Equal((1, 2), (icons["Start"].Width, icons["Start"].Height));
        Assert.Equal(Pixels(5, 3), icons["Start"].Rgba);
        Assert.Equal((2, 1), (icons["Trader"].Width, icons["Trader"].Height));
        Assert.Equal(Pixels(0, 1), icons["Trader"].Rgba);
    }

    [Fact]
    public void AnIconInAnAtlasIsFoundByItsSpritesKey()
    {
        using var game = Game(b =>
        {
            long texture = AddTexture(b);
            long atlas = b.Assets.Add(SpriteAtlasClass, SpriteAtlas, new Fields
            {
                ["m_Name"] = "atlas",
                ["m_RenderDataMap"] = new List<Fields>
                {
                    new() { ["first"] = KeyOf(9, 7), ["second"] = Drawn(texture, 0, 0, 1, 1) },
                    new() { ["first"] = KeyOf(5, 8), ["second"] = Drawn(texture, 1, 0, 1, 1) },
                    new() { ["first"] = KeyOf(5, 7), ["second"] = Drawn(texture, 0, 2, 1, 1) },
                    // Turned in the atlas.
                    new() { ["first"] = KeyOf(6, 7), ["second"] = Drawn(texture, 0, 2, 1, 1, settings: 1 << 2) },
                },
            });
            var none = Drawn(0, 0, 0, 1, 1);
            return
            [
                ("Packed", AddSprite(b, none, atlas, KeyOf(5, 7))),
                ("Turned", AddSprite(b, none, atlas, KeyOf(6, 7))),
                ("NotInIt", AddSprite(b, none, atlas, KeyOf(4, 4))),
            ];
        });

        var icon = Assert.Single(GameLookData.ReadLocationIcons(game.Bundles()));

        Assert.Equal("Packed", icon.Key);
        Assert.Equal(Pixels(4), icon.Value.Rgba);
    }

    [Fact]
    public void AnIconThatCannotBeReadIsLeftOut()
    {
        using var game = Game(b =>
        {
            long texture = AddTexture(b);
            return
            [
                ("NoSprite", 0),
                ("NotASprite", texture),
                ("NoTexture", AddSprite(b, Drawn(0, 0, 0, 1, 1))),
                ("UnknownFormat", AddSprite(b, Drawn(AddTexture(b, format: 99), 0, 0, 1, 1))),
                ("NoWidth", AddSprite(b, Drawn(texture, 0, 0, 0, 1))),
                ("NoHeight", AddSprite(b, Drawn(texture, 0, 0, 1, 0))),
                ("LeftOfIt", AddSprite(b, Drawn(texture, -1, 0, 1, 1))),
                ("BelowIt", AddSprite(b, Drawn(texture, 0, -1, 1, 1))),
                ("RightOfIt", AddSprite(b, Drawn(texture, 1, 0, 2, 1))),
                ("AboveIt", AddSprite(b, Drawn(texture, 0, 2, 1, 2))),
                ("Good", AddSprite(b, Drawn(texture, 0, 0, 1, 1))),
            ];
        });

        Assert.Equal(["Good"], GameLookData.ReadLocationIcons(game.Bundles()).Keys);
    }

    [Fact]
    public void AGameWithoutAMinimapHasNoIcons()
    {
        using var game = new TestGame();
        var main = game.Bundle(Main);
        main.WithContents = false;
        main.Assets.Add(UnityClass.GameObject, UnityTypes.GameObject, new Fields { ["m_Name"] = "_Scene", ["m_IsActive"] = true });
        game.Manifest("aaaabbbbccccddddeeeeffff00001111", Main, "Assets/Scenes/main.unity");
        game.Save();

        Assert.Empty(GameLookData.ReadLocationIcons(game.Bundles()));
    }
}
