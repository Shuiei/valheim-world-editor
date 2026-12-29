using System.Globalization;
using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// Generating zones from the editor: asked for on the map, or offered by a save whose changes lie in zones the game has
/// not generated yet. Either way they are written by a save, with what else is waiting.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>
    /// The map's Generate: works out which of the zones can be generated and about how much they add, asks, then saves
    /// the world with them and says what was left to the game.
    /// </summary>
    /// <param name="asked">The zones asked for.</param>
    internal async Task GenerateZones(IReadOnlyList<(int X, int Z)> asked)
    {
        if (World is not { } w || IsBusy)
        {
            return;
        }
        ZoneMaker.Plan? plan = null;
        ZoneMaker.Size? size = null;
        string? problem;
        try
        {
            Busy(Lang.T("generate.msg.looking"));
            await GameLocations.UseGameRules(GameLook.Bundles);
            // What grows may follow the bosses, as the World page has them now.
            await w.FollowKeys();
            problem = (await Task.Run(w.GenerateProblem))?.Shown;
            plan = problem == null ? await Task.Run(() => w.PlanZones(asked)) : null;
            if (plan is { Zones.Count: > 0 and <= ZoneMaker.MaxZones })
            {
                size = await Task.Run(() => w.EstimateZones(plan));
            }
        }
        catch (Exception ex)
        {
            Log.Caught(ex, "working out the zones to generate");
            problem = Lang.T("generate.msg.failed", ex.Message);
        }
        finally
        {
            Busy(null);
        }
        // The window closed, or the world left, meanwhile.
        if (HasQuit || World != w)
        {
            return;
        }
        if (problem != null)
        {
            await Tell(problem);
            return;
        }
        if (size == null)
        {
            await Tell(plan!.Zones.Count > ZoneMaker.MaxZones
                ? Lang.T("generate.msg.tooMany", plan.Zones.Count, ZoneMaker.MaxZones)
                : Lang.T("generate.msg.none", plan.Already) + LeftText(plan.LeftToGame));
            return;
        }
        string waiting = w.Pending == default ? "" : "\n\n" + Lang.T("generate.ask.pending", Describe(w.Pending));
        string text = Lang.T("generate.ask.text", plan!.Zones.Count, size.Objects, Megabytes(size.Bytes), Ui.Tilde(w.World.Directory))
            + (plan.Already > 0 ? "\n\n" + Lang.T("generate.ask.already", plan.Already) : "") + LeftText(plan.LeftToGame) + waiting;
        // Shown on the map while asked: which of them are left out can be seen.
        MapPage?.ShadeToGenerate(plan.Zones);
        bool yes = await Ask(Lang.T("generate.ask.title"), text, Lang.T("generate.ask.yes"), Lang.T("common.cancel"));
        MapPage?.ShadeToGenerate([]);
        if (yes && !HasQuit && World == w)
        {
            await WriteWorld(w, plan);
        }
    }

    /// <summary>
    /// Before a save: when some of the changes lie in zones no chunk file holds yet, offers to generate those zones with
    /// it. Null when there is nothing to offer, or the offer is declined: the save then leaves those changes out, and
    /// says so. The caller checks <see cref="HasQuit"/> before it goes on with the save.
    /// </summary>
    /// <param name="w">The world to be saved.</param>
    internal async Task<ZoneMaker.Plan?> OfferToGenerate(WorldSession w)
    {
        ZoneMaker.Plan plan;
        try
        {
            var zones = w.UnsavedZones();
            if (zones.Count == 0)
            {
                return null;
            }
            Busy(Lang.T("generate.msg.looking"));
            await GameLocations.UseGameRules(GameLook.Bundles);
            // What grows may follow the bosses, as the World page has them now.
            await w.FollowKeys();
            if (await Task.Run(w.GenerateProblem) != null)
            {
                return null;
            }
            plan = await Task.Run(() => w.PlanZones(zones));
            if (plan.Zones.Count is 0 or > ZoneMaker.MaxZones)
            {
                return null;
            }
        }
        catch (Exception ex)
        {
            // The save itself can go on, as it does without the offer.
            Log.Caught(ex, "working out the zones the save could generate");
            return null;
        }
        finally
        {
            Busy(null);
        }
        if (HasQuit)
        {
            return null;
        }
        string text = Lang.T("generate.offer.text", plan.Zones.Count) + LeftText(plan.LeftToGame);
        return await Ask(Lang.T("generate.ask.title"), text, Lang.T("generate.ask.yes"), Lang.T("generate.offer.no")) ? plan : null;
    }

    /// <summary>The zones left to the game and why, as lines to follow a message; empty when there are none.</summary>
    /// <param name="left">The zones.</param>
    internal static string LeftText(IReadOnlyList<ZoneMaker.Left> left)
    {
        if (left.Count == 0)
        {
            return "";
        }
        const int Shown = 6;
        var lines = left.GroupBy(l => l.Reason).OrderBy(g => g.Key).Select(g =>
        {
            var kinds = g.Select(l => l.Kind).Distinct().Order(StringComparer.Ordinal).ToList();
            string names = string.Join(", ", kinds.Take(Shown)) + (kinds.Count > Shown ? "…" : "");
            return g.Key switch
            {
                ZoneMaker.Why.Dungeon => Lang.T("generate.left.dungeon", g.Count(), names),
                ZoneMaker.Why.Village => Lang.T("generate.left.village", g.Count(), names),
                ZoneMaker.Why.OnlyOne => Lang.T("generate.left.onlyOne", g.Count(), names),
                _ => Lang.T("generate.left.unknown", g.Count(), names),
            };
        });
        return "\n\n" + Lang.T("generate.left.head", left.Count) + "\n• " + string.Join("\n• ", lines);
    }

    /// <summary>A size on disk in megabytes, at least 0.1.</summary>
    private static string Megabytes(long bytes) => Math.Max(0.1, bytes / 1e6).ToString("0.0", CultureInfo.CurrentCulture);
}
