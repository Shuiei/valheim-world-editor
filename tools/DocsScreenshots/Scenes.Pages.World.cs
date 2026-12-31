namespace TerrainEditor.DocsScreenshots;

/// <summary>
/// The World settings page's pictures (world-settings.md).
/// </summary>
public sealed partial class Scenes
{
    /// <summary>
    /// world-settings.webp: the page of the Docs world, two bosses checked, Combat on Hard, the day moved on, the count in
    /// the bar. world-settings-preset.webp: the preset Hardcore chosen instead, with two global keys added.
    /// world-settings-save.webp: the question Save to world asks (answered Cancel). The world is opened from its card, in
    /// Valheim's own worlds folder (Program.cs links it there), so its folder reads "~/…".
    /// </summary>
    private void WorldSettings(Editor e)
    {
        WaitForLook(e);
        OpenCard(e);
        e.Send("click World settings");
        e.Send("wait 800");
        e.Send("check Eikthyr|on");
        e.Send("check The Elder|on");
        e.Send("choose Hard");
        e.Send("set Day|12");
        e.Send("set at|8");
        e.Send("click Set");
        e.Send("wait 500");
        e.Shot(Out("world-settings.webp"));
        e.Send("click Hardcore");
        foreach (string key in new[] { "killedtroll", "killed_surtling" })
        {
            e.Send($"type A key, with its value|{key}");
            e.Send("key Escape");
            e.Send("click Add");
        }
        e.Send("wait 500");
        e.Shot(Out("world-settings-preset.webp"));
        e.Send("click Save to world…");
        e.Send("wait 1000");
        e.Shot(Out("world-settings-save.webp"));
        e.Send("click Cancel");
    }
}
