using System.Text.Json.Nodes;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The fronts read from a made-up game (GameCatalogues.FrontScan, the "piece-fronts" kind): the way a seat's point
/// faces, the side a machine's or a sign's point is on; and the prefabs that tell none.
/// </summary>
public class GameCataloguesFrontScanTests
{
    /// <summary>Half a turn and an eighth of a turn round the vertical, and a quarter turn forward (facing down).</summary>
    private static readonly (double X, double Y, double Z, double W)
        Half = (0, 1, 0, 0), Eighth = (0, Math.Sin(Math.PI / 8), 0, Math.Cos(Math.PI / 8)), Down = (Math.Sqrt(0.5), 0, 0, Math.Sqrt(0.5));

    /// <summary>The fronts read from one bundle that <paramref name="build"/> fills, by name.</summary>
    private static string Scan(Action<TestBundle> build)
    {
        using var game = new TestGame();
        build(game.Bundle("pieces"));
        game.Save();
        var fronts = JsonNode.Parse(GameCatalogues.ReadAtStart(game.Bundles(), ["piece-fronts"])["piece-fronts"])!.AsObject();
        return string.Join(", ", fronts.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key} {f.Value}"));
    }

    /// <summary>Adds a script with its point's Transform.</summary>
    private static void Script(PrefabNode on, string script, string field, long point, bool enabled = true) =>
        on.Mono(script, new Fields { [field] = Fields.Ref(point) }, enabled, [UnityField.Ref(field)]);

    /// <summary>A build piece.</summary>
    private static void Piece(TestBundle b, string name, Action<PrefabNode> build, string script = "Piece") => b.Prefab(name, r =>
    {
        r.Mono(script);
        build(r);
    });

    /// <summary>Adds a seat to a piece, looking this way; 1 m to its right, which must not matter.</summary>
    private static void Seat(PrefabNode r, (double X, double Y, double Z, double W) turn, bool enabled = true, bool active = true) =>
        r.Child("seat", s =>
        {
            s.Position = (1, 0.5, 0);
            s.Rotation = turn;
            s.Active = active;
            Script(s, "Chair", "m_attachPoint", s.Child("point").Tr, enabled);
        });

    [Fact]
    public void ASeatsFrontIsTheWayItLooks()
    {
        string fronts = Scan(b =>
        {
            Piece(b, "chair", r => Seat(r, (0, 0, 0, 1)));
            Piece(b, "logbench", r =>
            {
                Seat(r, Half);
                Seat(r, Half);
            });
            // Two seats that look different ways, one between two sides, one straight down.
            Piece(b, "corner_bench", r =>
            {
                Seat(r, Half);
                Seat(r, CatalogueGame.Quarter);
            });
            Piece(b, "slanted", r => Seat(r, Eighth));
            Piece(b, "bed", r => Seat(r, Down));
            // Switched off, by the script or its object: not a seat one can take.
            Piece(b, "old_chair", r => Seat(r, Half, enabled: false));
            Piece(b, "hidden_chair", r => Seat(r, Half, active: false));
        });

        Assert.Equal("chair 0, logbench 180", fronts);
    }

    [Fact]
    public void AMachinesFrontIsTheSideItPutsThingsOut()
    {
        string fronts = Scan(b =>
        {
            // Off the middle of its side, on +x; and on -z, networked but no build piece.
            Piece(b, "smelter", r => Script(r, "Smelter", "m_outputPoint", r.Child("out", c => c.Position = (1.5, 1, 0.5)).Tr));
            Piece(b, "oven", r => Script(r, "CookingStation", "m_spawnPoint", r.Child("out", c => c.Position = (0, 1, -1)).Tr), "ZNetView");
            // Straight above it, at a corner, no point at all, and a point of another prefab.
            Piece(b, "beehive", r => Script(r, "Fermenter", "m_outputPoint", r.Child("out", c => c.Position = (0, 1, 0)).Tr));
            Piece(b, "corner", r => Script(r, "SapCollector", "m_spawnPoint", r.Child("out", c => c.Position = (1, 0, 1)).Tr));
            Piece(b, "bare", r => Script(r, "Smelter", "m_outputPoint", 0));
            long other = 0;
            Piece(b, "elsewhere", r => other = r.Child("out", c => c.Position = (1, 0, 0)).Tr);
            Piece(b, "borrower", r => Script(r, "Smelter", "m_outputPoint", other));
            // Not a thing one places.
            Piece(b, "decor", r => Script(r, "Smelter", "m_outputPoint", r.Child("out", c => c.Position = (1, 0, 0)).Tr), "WearNTear");
        });

        Assert.Equal("oven 180, smelter 90", fronts);
    }

    // (On its own: a bundle has one layout for each script.)
    [Fact]
    public void AScriptWithoutTheFieldOfThisGamesVersionTellsNoFront() =>
        Assert.Equal("", Scan(b => Piece(b, "changed", r => Script(r, "Smelter", "m_output", r.Child("out", c => c.Position = (1, 0, 0)).Tr))));

    [Fact]
    public void ASignsFrontIsTheSideOfItsText()
    {
        // The text's place is a RectTransform under another one.
        string fronts = Scan(b => Piece(b, "sign", r =>
        {
            long text = 0;
            r.Child("canvas", c =>
            {
                c.Rect = true;
                c.Position = (0, 0, 0.1);
                c.Child("text", t =>
                {
                    t.Rect = true;
                    text = t.Tr;
                });
            });
            Script(r, "Sign", "m_textWidget", text);
        }));

        Assert.Equal("sign 0", fronts);
    }

    [Fact]
    public void ASeatOnAMachineTellsItsFront()
    {
        Assert.Equal(180, GameCatalogues.FrontScan.Front([(false, 90), (true, 178)]));
        Assert.Equal(270, GameCatalogues.FrontScan.Front([(false, -110)]));
        Assert.Equal(180, GameCatalogues.FrontScan.Front([(true, -179), (true, 179)]));
        Assert.Null(GameCatalogues.FrontScan.Front([(true, 20)]));
        Assert.Null(GameCatalogues.FrontScan.Front([(false, 0), (false, 90)]));
    }
}
