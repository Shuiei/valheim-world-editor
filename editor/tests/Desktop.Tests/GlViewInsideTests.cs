using System.Numerics;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The 3D view in a dungeon: F walks from its entrance, or on the floor under the view, with the eyes over the walker's
/// feet; and a click on a dungeon's entrance outside, which only counts where the ruins are shown.
/// </summary>
[Collection("World files")]
public class GlViewInsideTests
{
    /// <summary>A view into the made crypt, looking at a place in it, given from its entrance's.</summary>
    private static (BareGlView R, Vector3 At) Look(Vector3 target)
    {
        var (s, at) = MadeCrypt.Flat();
        var r = new BareGlView(s);
        r.V.Show(s.Scene, MadeCrypt.Models());
        r.V.ArriveAt(at + MadeCrypt.Arrival, Vector3.UnitZ);
        r.V.Orbit(at.X + target.X, at.Z + target.Z, 90, 55, 30, at.Y + target.Y);
        return (r, at);
    }

    /// <summary>F, and the walker put down.</summary>
    private static async Task Walk(GlView v)
    {
        v.CycleEye();
        Assert.Equal(GlView.EyeMode.Walk, v.Eye);
        v.Step(0.02f);
        await v.DungeonWalk.Pending;
        v.Step(0.02f);
    }

    /// <summary>Holds a key while so many frames pass.</summary>
    private static void Hold(BareGlView r, Key key, PhysicalKey physical, int frames)
    {
        r.W.KeyPress(key, RawInputModifiers.None, physical, null);
        for (int i = 0; i < frames; i++)
        {
            r.V.Step(1 / 60f);
        }
        r.W.KeyRelease(key, RawInputModifiers.None, physical, null);
    }

    [AvaloniaFact]
    public async Task WhereTheViewWasTakenToTheWalkStartsAtTheEntrance()
    {
        var (r, at) = Look(new(0, 4996, 12));
        // Taken there now: the walk starts where a player arrives.
        r.V.ArriveAt(at + MadeCrypt.Arrival, Vector3.UnitZ);
        await Walk(r.V);
        var (inside, eyes) = r.V.InDungeon;
        Assert.True(inside);
        Assert.True(Vector3.Distance(at + new Vector3(0, MadeCrypt.Floor + DungeonWalk.Eyes, 1), eyes) < 0.05f, eyes.ToString());
        // Looking the way a player faces: forward goes north, along the passage.
        Hold(r, Key.W, PhysicalKey.W, 60);
        var on = r.V.InDungeon.At;
        Assert.Equal(at.Z + 5, on.Z, 0.3f);
        Assert.Equal(at.X, on.X, 0.05f);
        // Space jumps.
        Hold(r, Key.Space, PhysicalKey.Space, 6);
        Assert.True(r.V.InDungeon.At.Y > on.Y + 0.1f, r.V.InDungeon.At.ToString());
        // F flies, F again looks from outside at the place walked to.
        r.V.StopWalking();
        Assert.Equal(GlView.EyeMode.Orbit, r.V.Eye);
        Assert.Equal(on.Z, r.V.InDungeon.At.Z, 0.1f);
    }

    [AvaloniaFact]
    public async Task ElsewhereItStartsUnderTheMiddleOfTheView()
    {
        var (r, at) = Look(new(0, 4996, 12));
        r.V.Orbit(at.X + 3, at.Z + 5, 90, 55, 30, at.Y + 5000);
        await Walk(r.V);
        Assert.Equal((at.X + 3, at.Z + 5), (r.V.InDungeon.At.X, r.V.InDungeon.At.Z));
    }

    [AvaloniaFact]
    public async Task OverNoFloorItStartsAtTheEntranceAfterAll()
    {
        var (r, at) = Look(new(0, 4996, 12));
        r.V.Orbit(at.X - 20, at.Z + 2, 90, 55, 30, at.Y + 5000);
        await Walk(r.V);
        Assert.Equal(at.Z + 1, r.V.InDungeon.At.Z, 0.05f);
        Assert.Equal(at.X, r.V.InDungeon.At.X, 0.05f);
    }

    [AvaloniaFact]
    public void WithNoAreaNothingIsInside()
    {
        var v = new GlView();
        Assert.Equal((false, Vector3.Zero), v.InDungeon);
        v.StopWalking();
        Assert.Equal(GlView.EyeMode.Orbit, v.Eye);
        Assert.Null(v.EntranceAt(new Point(1, 1), new Size(10, 10)));
    }

    /// <summary>
    /// A view on the first zone of a copy of the test world, with a crypt's entrance over its middle, seen from the
    /// front; what is clicked is gathered.
    /// </summary>
    private static (BareGlView R, List<LocationParts.Shown?> Clicked) AtEntrance(string dir)
    {
        var s = WorldSessionRun.Zone(WorldSession.Open(dir));
        // Over the ground and all that stands on it.
        var at = new Vector3(0, s.Scene.Heights.Max() + 60, 0);
        s.Commit("Entrance", null, [], [MadeCrypt.Location("Crypt2", at)]);
        var r = new BareGlView(s);
        // From the world's south, 20 m before it.
        r.V.SetCamera(new Vector3(0, at.Y + 1, 20), new Vector3(0, at.Y + 1, 0), (float)(BareGlView.ViewSize.Width / BareGlView.ViewSize.Height));
        List<LocationParts.Shown?> clicked = [];
        r.V.EntranceClicked += e => clicked.Add(e?.Entrance);
        return (r, clicked);
    }

    [AvaloniaFact]
    public void AClickOnAnEntranceTellsWhichWhileTheRuinsAreShown()
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            var (r, clicked) = AtEntrance(dir);
            var middle = new Point(BareGlView.ViewSize.Width / 2, BareGlView.ViewSize.Height / 2);
            r.V.SetShown(ObjectKind.Ruins, false);
            r.Click(middle);
            Assert.Null(Assert.Single(clicked));
            r.V.SetShown(ObjectKind.Ruins, true);
            r.Click(middle);
            Assert.Equal(MadeCrypt.Entrance, clicked[^1]?.Location);
            // Beside it: told too, to put away what an entrance offered.
            r.Click(new Point(20, 20));
            Assert.Null(clicked[^1]);
            Assert.Equal(3, clicked.Count);
            // Not with a key held, nor in another tool.
            r.Click(middle, RawInputModifiers.Shift);
            r.V.Mode = ToolMode.Measure;
            r.Click(middle);
            Assert.Equal(3, clicked.Count);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true);
        }
    }
}
