namespace TerrainEditor.Desktop;

/// <summary>The command of the Draw a world page.</summary>
public static partial class Driver
{
    /// <summary>
    /// 'drawing &lt;file.png&gt;': the Draw a world page shown (opened from the start page when it is not), with that
    /// master map opened as its drawing, as its Open… button does without the file dialog.
    /// </summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdDrawing(Call call)
    {
        if (call.A.Length < 2)
        {
            throw new InvalidOperationException("usage: drawing <file.png>");
        }
        // The rest of the line: a file name may hold spaces.
        string path = call.A[1];
        if (!File.Exists(path))
        {
            throw new InvalidOperationException("no file " + path);
        }
        if (call.W.DrawWorld == null)
        {
            call.W.ShowDrawWorld();
        }
        var page = call.W.DrawWorld ?? throw new InvalidOperationException("the Draw a world page did not open");
        if (!await page.OpenPicture(path))
        {
            throw new InvalidOperationException("the picture did not open: " + page.NoteText.Text);
        }
        return State(call.W);
    }
}
