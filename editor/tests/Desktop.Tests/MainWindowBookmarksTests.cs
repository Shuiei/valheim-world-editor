using System.Numerics;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bookmarks in the 3D editor: the view kept with its camera, gone to again in the area or with the area moved, and
/// the map's places looked at once their area opens.
/// </summary>
[Collection("Bookmarks")]
public sealed class MainWindowBookmarksTests : BookmarksFolder
{
    /// <summary>The camera of the window's view, to compare with a bookmark's.</summary>
    private static void AssertLooksAt(Bookmark b, MainWindow w)
    {
        var (yaw, pitch, distance, at) = w.View.WorldCamera!.Value;
        Assert.Equal(b.X, at.X, 2);
        Assert.Equal(b.Y!.Value, at.Y, 2);
        Assert.Equal(b.Z, at.Z, 2);
        Assert.Equal(b.View!, new Bookmarks.Camera(yaw, pitch, distance));
    }

    [AvaloniaFact]
    public async Task AViewIsKeptAndGoneToAgain()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W;
        w.BookmarkRows.AskName = _ => Task.FromResult<string?>("Camp");
        Click(w.BookmarksButton);
        Assert.True(w.BookmarksCard.IsVisible);
        Assert.False(w.ViewPanelCard.IsVisible);
        Assert.Equal(Lang.T("bookmarks.msg.none"), w.BookmarkRows.Info.Text);
        w.View.WorldCamera = (1.2f, 0.4f, 25, new Vector3(10, 33, -12));

        Click(w.BookmarkRows.KeepButton);

        var camp = Assert.Single(w.BookmarkRows.All);
        AssertLooksAt(camp, w);
        w.View.ResetCamera();
        w.View.WorldCamera = (0, 1, 100, new Vector3(-20, 30, 20));
        await w.GoToBookmark(camp);
        AssertLooksAt(camp, w);
        Assert.Equal(Lang.T("live.msg.lookingAt", "Camp"), r.Said);
        // The same area.
        Assert.Equal(0, w.View.Scene!.X0);

        // The panel is remembered as the others are, and its button closes it.
        w.Inspector.Close();
        Assert.True(w.BookmarksCard.IsVisible);
        Assert.Equal("bookmarks", w.Prefs.Get("panel.right", ""));
        Click(w.BookmarksButton);
        Assert.False(w.BookmarksCard.IsVisible);
        w.ShowRightPanel("bookmarks");
        Assert.True(w.BookmarksCard.IsVisible);
    }

    [AvaloniaFact]
    public async Task APlaceOutsideTheAreaMovesItUnlessWorkWouldBeLost()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W;
        w.ShowRight(w.BookmarksCard);
        var far = new Bookmark("Far", -70, 31, 5, new(2, 0.6f, 40));
        w.View.Path.Points.Add(new Vector2(10, 10));
        await w.GoToBookmark(far);
        Assert.Equal(Lang.T("live.msg.cannotGo", "Far", Said.Of("top.blocker.path").Shown), r.Said);
        Assert.Equal(0, w.View.Scene!.X0);

        w.View.Path.Clear();
        await w.GoToBookmark(far);

        Assert.Equal((-1, 0), (w.View.Scene!.X0, w.View.Scene.Z0));
        AssertLooksAt(far, w);
    }

    [AvaloniaFact]
    public async Task ThePlaceTheMapWentToIsLookedAtOnceItsAreaOpens()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W;
        w.ShowMap();
        var m = w.MapPage!;
        m.GoBox.Text = "20, -15";
        m.GoTo();
        await w.EditArea(0, 0, 1);
        var (yaw, _, distance, at) = w.View.WorldCamera!.Value;
        Assert.Equal((20, -15), (MathF.Round(at.X), MathF.Round(at.Z)));
        Assert.Equal(60, distance);
        Assert.Equal(0.8f, yaw, 3);

        // Another zone picked since: that area opens as before.
        w.ShowMap();
        m.Pick(0, 0);
        await w.EditArea(0, 0, 1);
        Assert.NotEqual((20, -15), (MathF.Round(w.View.WorldCamera!.Value.World.X), MathF.Round(w.View.WorldCamera.Value.World.Z)));
    }

    // Walking, what is kept is the view seen, not the point the camera turned round before; going to a bookmark ends the
    // walk.
    [AvaloniaFact]
    public void WalkingTheViewAheadIsKept()
    {
        var (w, _) = TestWindows.EditingFlat();
        w.View.WorldCamera = (0, 0.4f, 25, new Vector3(10, 30, 10));
        w.View.CycleEye();
        var eyes = w.View.EyePosition;

        var kept = w.View.KeptView()!;

        Assert.Equal(20, kept.View!.Distance);
        var s = w.View.Scene!;
        var ahead = new Vector3(kept.X - s.Cx, kept.Y!.Value, -(kept.Z - s.Cz));
        Assert.Equal(20, Vector3.Distance(eyes, ahead), 2);
        Assert.Equal(eyes.X, ahead.X, 2);

        GlView.EyeMode? told = null;
        w.View.EyeChanged += e => told = e;
        w.View.LookAt(kept);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(GlView.EyeMode.Orbit, w.View.Eye);
        Assert.Equal(GlView.EyeMode.Orbit, told);
        AssertLooksAt(kept, w);
    }

    [AvaloniaFact]
    public void AHeightTypedCountsOnlyInADungeon()
    {
        var (w, _) = TestWindows.EditingFlat();
        w.View.LookAt(new Bookmark("", 5, 80, 6));
        Assert.Equal(30, w.View.WorldCamera!.Value.World.Y, 2);
        w.View.LookAt(new Bookmark("", 5, 5012, 6));
        Assert.Equal(5012, w.View.WorldCamera!.Value.World.Y, 2);
        // A hand-edited file's camera is brought to what the view can hold.
        w.View.LookAt(new Bookmark("", 5, null, 6, new(0, 9, -4)));
        Assert.Equal((1.55f, 3f), (w.View.WorldCamera!.Value.Pitch, w.View.WorldCamera.Value.Distance));
    }

    [AvaloniaFact]
    public async Task WithNoAreaThereIsNothingToKeepOrGoTo()
    {
        var w = new MainWindow(load: false) { Width = 800, Height = 600 };
        w.Show();
        Assert.Null(w.View.KeptView());
        await w.GoToBookmark(new Bookmark("Camp", 1, null, 2));
        Assert.Null(w.View.WorldCamera);
    }
}
