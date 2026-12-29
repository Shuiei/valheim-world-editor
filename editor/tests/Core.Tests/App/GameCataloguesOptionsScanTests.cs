using System.Text.Json.Nodes;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;
using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// What the World page shows, read from a made-up game (GameCatalogues.OptionsScan, the "world-options" kind): the
/// dialog's modifiers, switches and presets, the bosses with their phases, the creatures that set a key, the names in
/// the editor's languages; and what is left out when the game's files are not as expected.
/// </summary>
public class GameCataloguesOptionsScanTests
{
    /// <summary>The fields of a creature the scan reads.</summary>
    private static readonly UnityField[] Creature = [Text("m_name"), Of("bool", "m_boss", align: true), Of("int", "m_bossOrder"), Text("m_bossEvent"), Text("m_defeatSetGlobalKey")];

    /// <summary>The fields of the dialog's parts.</summary>
    private static readonly UnityField[]
        Dialog = [Ref("m_modifiersRoot"), Ref("m_presetsRoot")],
        Slider = [Of("int", "m_modifier"), Text("m_toolTip"), List("m_settings", Struct("SliderSetting", "data", Text("m_name"), Text("m_toolTip"), Of("int", "m_modifierValue"), List("m_keys", Text("data"))))],
        Toggle = [Text("m_enabledKey"), Text("m_toolTip")],
        Preset = [Of("int", "m_preset"), Text("m_toolTip"), List("m_keys", Text("data"))],
        Label = [Text("m_text")];

    /// <summary>A creature that sets a key when it dies.</summary>
    private static void Beast(TestBundle b, string prefab, string name, string key, int order = 0, string fight = "", bool boss = false) =>
        b.Prefab(prefab, r => r.Mono("Humanoid", new Fields { ["m_name"] = name, ["m_boss"] = boss, ["m_bossOrder"] = order, ["m_bossEvent"] = fight, ["m_defeatSetGlobalKey"] = key }, fields: Creature));

    /// <summary>A setting of a slider.</summary>
    private static Fields Setting(string name, int value, params string[] keys) =>
        new() { ["m_name"] = name, ["m_toolTip"] = "", ["m_modifierValue"] = value, ["m_keys"] = keys.Cast<object?>().ToList() };

    /// <summary>The game's dialog: two sliders, a switch, one switched off with an old key, a preset.</summary>
    private static void Options(PrefabNode r)
    {
        var modifiers = r.Child("modifiers", m =>
        {
            m.Child("combat", c => c.Mono("KeySlider", new Fields { ["m_modifier"] = 1, ["m_toolTip"] = "$tip_combat", ["m_settings"] = new List<Fields> { Setting("$normal", 0), Setting("$hard", 3, "PlayerDamage 85", "NoMap") } }, fields: Slider));
            m.Child("raids", c => c.Mono("KeySlider", new Fields { ["m_modifier"] = 4, ["m_toolTip"] = "", ["m_settings"] = new List<Fields> { Setting("$normal", 0) } }, fields: Slider));
            m.Child("nomap", c =>
            {
                c.Mono("KeyToggle", new Fields { ["m_enabledKey"] = "NoMap", ["m_toolTip"] = "" }, fields: Toggle);
                c.Child("label", l => l.Mono("Label", new Fields { ["m_text"] = "<b>$nomap</b>" }, fields: Label));
            });
            m.Child("old", c =>
            {
                c.Active = false;
                c.Mono("KeyToggle", new Fields { ["m_enabledKey"] = "OldKey", ["m_toolTip"] = "" }, fields: Toggle);
            });
        });
        var presets = r.Child("presets", p => p.Child("hammer", c =>
        {
            c.Mono("KeyButton", new Fields { ["m_preset"] = 7, ["m_toolTip"] = "", ["m_keys"] = new List<object?> { "NoMap" } }, fields: Preset);
            c.Child("label", l => l.Mono("Label", new Fields { ["m_text"] = "$hammer" }, fields: Label));
        }));
        r.Mono("ServerOptionsGUI", new Fields { ["m_modifiersRoot"] = Fields.Ref(modifiers.Go), ["m_presetsRoot"] = Fields.Ref(presets.Go) }, fields: Dialog);
    }

    /// <summary>The scan of a game made of one bundle that <paramref name="build"/> fills.</summary>
    private static JsonObject Scan(Action<TestBundle> build, bool code = true, bool texts = true)
    {
        using var game = new TestGame();
        build(game.Bundle("scenes"));
        game.Save();
        if (code)
        {
            game.Code(typeof(GameCataloguesOptionsScanTests).Assembly.Location);
        }
        if (texts)
        {
            game.Resources([("localization", "Token,English,German,French\nstag,Stag,Hirsch,\nking,The King,,Le Roi\ntroll,Troll,,\nold_troll,Summoned Troll,,\nmenu_combat,Combat,Kampf,Combat\nmenu_events,Raids,,\nnormal,Normal,,\nhard,Hard,Schwer,\nnomap,No Map,,\nhammer,Hammer Mode,,\ntip_combat,How hard,,\n")]);
        }
        return JsonNode.Parse(GameCatalogues.ReadAtStart(game.Bundles(), ["world-options"])["world-options"])!.AsObject();
    }

    /// <summary>A part of the JSON as text.</summary>
    private static string Part(JsonObject scan, string name) => scan[name]!.ToJsonString();

    [Fact]
    public void TheDialogsPartsAreReadWithTheirKeysAndNames()
    {
        var scan = Scan(b => b.Prefab("options", Options));

        Assert.Equal("""["playerdamage","nomap"]""", Part(scan, "settingKeys"));
        Assert.Equal("""["defeatedstag","stonecircle"]""", Part(scan, "otherKeys"));
        var modifiers = scan["modifiers"]!.AsArray();
        Assert.Equal(["combat", "raids"], modifiers.Select(m => m!["id"]!.GetValue<string>()));
        Assert.Equal("""{"en":"Combat","de":"Kampf"}""", modifiers[0]!["name"]!.ToJsonString());
        Assert.Equal("""{"en":"How hard"}""", modifiers[0]!["tip"]!.ToJsonString());
        Assert.Equal("""{"en":"Raids"}""", modifiers[1]!["name"]!.ToJsonString());
        var hard = modifiers[0]!["options"]!.AsArray()[1]!;
        Assert.Equal("hard", hard["id"]!.GetValue<string>());
        Assert.Equal("""["playerdamage 85","nomap"]""", hard["keys"]!.ToJsonString());
        // The one switched off is an older game's.
        Assert.Equal("""[{"key":"nomap","name":{"en":"No Map"},"tip":{}}]""", Part(scan, "switches"));
        Assert.Equal("""[{"id":"hammer","name":{"en":"Hammer Mode"},"tip":{},"keys":["nomap"]}]""", Part(scan, "presets"));
    }

    [Fact]
    public void TheBossesAreInTheGamesOrderWithTheirPhasesTogether()
    {
        var scan = Scan(b =>
        {
            Beast(b, "King2", "$king", "defeated_king_2", order: 5, fight: "boss_king", boss: true);
            Beast(b, "King1", "$stag", "Defeated_King", fight: "boss_king", boss: true);
            Beast(b, "Stag", "$stag", "defeated_stag", order: 1, fight: "boss_stag", boss: true);
            // Never given a place: not one a player meets.
            Beast(b, "Unused", "$king", "defeated_unused", fight: "boss_unused", boss: true);
            Beast(b, "TrollOld", "$old_troll", "KilledTroll");
            Beast(b, "Troll", "$troll", "KilledTroll");
            Beast(b, "Boar", "$troll", "");
            b.Prefab("sky", r => r.Mono("EnvMan", new Fields { ["m_dayLengthSec"] = 1500 }, fields: [Of("SInt64", "m_dayLengthSec")]));
        });

        Assert.Equal("""[{"id":"boss_stag","name":{"en":"Stag","de":"Hirsch"},"keys":["defeated_stag"]},{"id":"boss_king","name":{"en":"The King","fr":"Le Roi"},"keys":["defeated_king","defeated_king_2"]}]""", Part(scan, "bosses"));
        Assert.Equal("""{"killedtroll":{"en":"Troll"}}""", Part(scan, "creatures"));
        Assert.Equal(1500, scan["dayLength"]!.GetValue<int>());
        Assert.Equal("[]", Part(scan, "modifiers"));
    }

    // The game's code or texts not there: the rest is read, and without the code no key can be told for a setting.
    [Fact]
    public void WhatCannotBeReadIsLeftOut()
    {
        var bare = Scan(b => b.Prefab("options", Options), code: false, texts: false);

        Assert.False(WorldOptions.Parse(bare.ToJsonString()).Known);
        Assert.Equal("[]", Part(bare, "modifiers"));
        Assert.Equal("""[{"key":"nomap","name":{},"tip":{}}]""", Part(bare, "switches"));
        Assert.Equal(0, bare["dayLength"]!.GetValue<int>());
    }
}
