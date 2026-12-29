namespace TerrainEditor.Desktop;

public partial class MainWindow
{
    /// <summary>
    /// The documentation's place for what the window shows (F1): the start page's (its form for a rented server's when that is open), the map's, a new world's; in the
    /// 3D editor the Inspector's when it is open, the Workshop's, live mode's while looking around a running game, and
    /// otherwise the tool in use.
    /// </summary>
    internal HelpTarget HelpTopic()
    {
        object? page = _pages.Content;
        if (StartPage != null && page == StartPage.View)
        {
            return StartPage.FilesFormShown ? HelpTopics.RentedServer : HelpTopics.StartPage;
        }
        if (MapShown)
        {
            return HelpTopics.Map;
        }
        if (WorldPageShown)
        {
            return HelpTopics.WorldSettings;
        }
        if (NewWorld != null && page == NewWorld.View)
        {
            return HelpTopics.NewWorld;
        }
        if (DrawWorld != null && page == DrawWorld.View)
        {
            return HelpTopics.DrawWorld;
        }
        if (Inspector.Card.IsVisible)
        {
            return Inspector.Topic;
        }
        return Tools.Mode switch
        {
            ToolMode.View or ToolMode.Place when InWorkshop => HelpTopics.Workshop,
            ToolMode.Place when Tools.BuildMode => HelpTopics.Build,
            ToolMode.View when World?.IsLive == true => HelpTopics.Live,
            _ => HelpTopics.Tool(Tools.Mode, Tools.Tool),
        };
    }

    /// <summary>F1, on any page and while typing: the Help window at what the window shows (HelpTopic).</summary>
    /// <returns>Whether the key was F1.</returns>
    private bool HelpKey(Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key != Avalonia.Input.Key.F1 || e.KeyModifiers != Avalonia.Input.KeyModifiers.None)
        {
            return false;
        }
        HelpWindow.Open(HelpTopic());
        e.Handled = true;
        return true;
    }
}
