using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public partial class MainWindow
{
    /// <summary>
    /// <see cref="OpenWorkshop"/>'s work, once no other open is under way.
    /// </summary>
    /// <param name="path">The blueprint to open, or null for a blank plot.</param>
    private async Task OpenWorkshopOnce(string? path)
    {
        if (!await WorkshopGameDataReady() || !await MayLeaveForWorkshop())
        {
            return;
        }
        string? name = null, text = null;
        Homestead.Details? details = null;
        BlueprintFormats.Parsed? parsed = null;
        if (path != null)
        {
            if (await ReadForWorkshop(path) is not { } read)
            {
                return;
            }
            (text, parsed, details) = read;
            name = parsed.Name;
        }
        // Left only once the blueprint could be read.
        if (World != null)
        {
            CloseWorld();
        }
        // The area's name stays English: Claude reads it (editor_state); the title shows it in the user's language.
        var scene = Workshop.Create(name != null ? $"Workshop · {name}" : "Workshop");
        await ShowEditor(scene);
        // The start page left: it no longer polls the game or the worlds (Start shows it again).
        StartPage?.Stop();
        TitleText.Text = name != null ? Lang.T("workshop.title", name) : Lang.T("workshop.name");
        InWorkshop = true;
        _workshopName = name;
        _workshopLift = 0;
        _workshopTerrain = [];
        _workshopGround = parsed != null ? Workshop.HeldGround.Of(parsed) : null;
        WorkshopDetails = details;
        // Only Homestead's own folder is saved back to without asking (however its path is written: a separator at the
        // end, a link, Windows' letter case), and then by the path the editor saves under.
        _workshopFile = path != null && Path.GetDirectoryName(Path.GetFullPath(path)) is { } dir
            && Places.FolderKey(dir) == Places.FolderKey(Blueprints.Status.Folder)
            ? Path.Combine(Blueprints.Status.Folder, Path.GetFileName(path)) : null;
        var msg = Said.Of("workshop.msg.welcome");
        if (path != null)
        {
            var (placed, unknown, lift, terrain, stood) = Workshop.Open(scene.Session!, path, text);
            _workshopLift = lift;
            _workshopTerrain = terrain;
            msg = Said.Of("workshop.msg.opened", name, placed) + GroundHeld(parsed) + UnknownLeftOut(unknown) + CreatureStand.Note(stood) + Said.Of("workshop.msg.changeIt");
        }
        _workshopSaved = scene.Session!.Edits.Version;
        ShowPlotTools();
        Msg(msg);
        KeepPlotAgainstCrash(scene.Session);
        RecoveryOffered = OfferPlotRecovery(scene.Session);
    }

    /// <summary>What is said of the ground of a blueprint just opened: held until it is saved, or that it cannot be read.</summary>
    /// <param name="parsed">The blueprint, as read.</param>
    private static Said GroundHeld(BlueprintFormats.Parsed? parsed) => parsed?.Ground != null ? Said.Of("workshop.msg.groundHeld")
        : parsed?.GroundProblem is { } problem ? Said.Of("blueprints.msg.groundUnreadable", problem) : Said.Empty;

    /// <summary>The window's bars and panels for the plot just shown.</summary>
    private void ShowPlotTools()
    {
        EnterBuilding();
        MapButton.Content = Icons.With("back", Lang.T("workshop.label.start"));
        MapButton.IsVisible = true;
        SupportBox.IsVisible = ExportButton.IsVisible = true;
        DiscardButton.IsVisible = false;
        ShowWorkshopCost();
        Tools.ChooseMode(ToolMode.Place);
        BuildPanel.Card.IsVisible = true;
        _ = ScanModPieces();
        RefreshSupport();
        UpdateSaveBar();
    }
}
