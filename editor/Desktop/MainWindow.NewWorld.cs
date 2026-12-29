using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>
    /// What is waiting, as a list for people: the zones of ground as the caller says them, then the objects deleted,
    /// added, the zones reset and the world's settings; empty when nothing is.
    /// </summary>
    /// <param name="zones">The zones of ground changed, as text; empty when none.</param>
    /// <param name="deleted">Objects deleted.</param>
    /// <param name="added">Objects added.</param>
    /// <param name="resets">Zones marked for reset.</param>
    /// <param name="settings">World settings changed.</param>
    internal static string PendingList(string zones, int deleted, int added, int resets, int settings = 0)
    {
        return string.Join(", ", new[]
        {
            zones,
            deleted > 0 ? Lang.T("save.count.deleted", deleted) : "",
            added > 0 ? Lang.T("save.count.added", added) : "",
            resets > 0 ? Lang.T("save.count.resets", resets) : "",
            settings > 0 ? Lang.T("save.count.settings", settings) : "",
        }.Where(x => x != ""));
    }

    /// <summary>
    /// Whether the busy veil is up.
    /// </summary>
    internal bool IsBusy => _busy.IsVisible;

    /// <summary>
    /// The busy veil with what is being done, or none (null).
    /// </summary>
    private void Busy(string? text)
    {
        _busyText.Text = text ?? "";
        _busy.IsVisible = text != null;
    }

    /// <summary>
    /// A new world: the seed's preview and search, then Create (a world in the game's folder, opened). Null when that
    /// page is not shown.
    /// </summary>
    internal NewWorldPage? NewWorld { get; private set; }

    /// <summary>
    /// Shows a new New world page.
    /// </summary>
    internal void ShowNewWorld()
    {
        var page = NewWorld = new NewWorldPage();
        page.BackRequested += () => { page.Dispose(); NewWorld = null; ShowStart(); };
        page.CreateRequested += async (folder, name, seed) => await CreateWorld(folder, name, seed, page.Rules, page.Radius);
        Title = Lang.T("world.title.newWorld", BuildInfo.Version);
        _pages.Content = page.View;
    }

    /// <summary>The Draw a world page, or null when it is not shown.</summary>
    internal DrawWorldPage? DrawWorld { get; private set; }

    /// <summary>Shows a new Draw a world page.</summary>
    internal void ShowDrawWorld()
    {
        var page = DrawWorld = new DrawWorldPage();
        page.BackRequested += async () =>
        {
            if (page.Unsaved && !await Ask(Lang.T("drawWorld.ask.leave.title"), Lang.T("drawWorld.ask.leave.text"), Lang.T("common.leaveAnyway"), Lang.T("common.stay")))
            {
                return;
            }
            page.Dispose();
            DrawWorld = null;
            ShowStart();
        };
        page.CreateRequested = (folder, name, seed, rules) => CreateWorld(folder, name, seed, rules);
        Title = Lang.T("world.title.drawWorld", BuildInfo.Version);
        _pages.Content = page.View;
    }

    /// <summary>
    /// Makes a world in <paramref name="folder"/> and opens it; on failure the New world page says why.
    /// </summary>
    /// <param name="folder">The world's folder.</param>
    /// <param name="name">The world's name.</param>
    /// <param name="seed">The seed.</param>
    /// <param name="rules">What the world follows (Expand World's rules, or the game's); null: as the New world page would.</param>
    /// <param name="radius">How many zones round the start temple's to generate, each way; 0 leaves them all to the game.</param>
    /// <returns>Null when made, else why it could not be, in English (what Claude is told).</returns>
    internal async Task<string?> CreateWorld(string folder, string name, string seed, ValheimGen.WorldRules? rules = null, int radius = 0)
    {
        Busy(Lang.T("newWorld.msg.making", name));
        WorldCreator.Created? made = null;
        try
        {
            if (radius > 0)
            {
                // The zones' places are laid out by the game's own rules: read by now, or waited for.
                await GameLocations.UseGameRules(GameLook.Bundles);
                if (!ValheimGen.SeedLocations.Available || Regrow.RuleCount == 0)
                {
                    throw new InvalidOperationException(Lang.T("generate.no.rules"));
                }
            }
            var with = rules ?? WorldGenerators.ForNewWorld(AppSettings.Load());
            made = await Task.Run(() => WorldCreator.Create(folder, name, seed, radius, rules: with, start: true));
            Console.WriteLine($"New world: made {name} (seed {seed}) in {folder}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Log.Caught(ex, "making a new world");
            Busy(null);
            var failed = Said.Of("newWorld.error.make", ex.Message);
            if (NewWorld is { } p)
            {
                p.Problem.Text = failed.Shown;
            }
            if (DrawWorld is { } d)
            {
                d.Problem.Text = failed.Shown;
            }
            return failed.English;
        }
        Busy(null);
        NewWorld?.Dispose();
        NewWorld = null;
        var drawn = DrawWorld;
        DrawWorld = null;
        await OpenWorld(() => Task.Run(() => WorldSession.Open(folder)), Lang.T("newWorld.msg.opening", name));
        // Only now: the page stays drawn under the busy veil until the world is open, and needs its pictures.
        drawn?.Dispose();
        var said = radius > 0 ? Said.Of("newWorld.msg.madeZones", name, seed, made.Zones, made.Objects) : Said.Of("newWorld.msg.made", name, seed);
        // Opened: on its map, where the status bar is not shown.
        if (World != null)
        {
            Say(said);
        }
        else
        {
            Msg(said);
        }
        if (made.Left.Count > 0)
        {
            await Tell(said.Shown + LeftText(made.Left));
        }
        return null;
    }
}
