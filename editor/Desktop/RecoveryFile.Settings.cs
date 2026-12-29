using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

// The world's settings in a recovery file (since version 2).
internal static partial class RecoveryFile
{
    /// <summary>The world's settings changed, with what they were changed from: the save itself may be gone.</summary>
    /// <param name="Read">The settings of the save the changes were made on.</param>
    /// <param name="Mine">The changes.</param>
    /// <param name="Saved">Those of them the last save has.</param>
    internal sealed record KeptSettings(WorldSettings Read, SettingsEdit Mine, SettingsEdit Saved);

    private static void WriteSettings(BinaryWriter o, KeptSettings? s)
    {
        o.Write(s != null);
        if (s == null)
        {
            return;
        }
        WriteTexts(o, s.Read.Starting);
        WriteTexts(o, s.Read.Loaded);
        o.Write(s.Read.Time);
        WriteEdit(o, s.Mine);
        WriteEdit(o, s.Saved);
    }

    private static KeptSettings? ReadSettings(BinaryReader i) =>
        i.ReadBoolean() ? new KeptSettings(new WorldSettings(ReadTexts(i), ReadTexts(i), i.ReadDouble()), ReadEdit(i), ReadEdit(i)) : null;

    private static void WriteTexts(BinaryWriter o, IReadOnlyList<string> texts)
    {
        o.Write(texts.Count);
        foreach (string text in texts)
        {
            o.Write(text);
        }
    }

    private static List<string> ReadTexts(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var texts = new List<string>(HistoryFile.Capacity(count));
        for (int n = 0; n < count; n++)
        {
            texts.Add(i.ReadCheckedString());
        }
        return texts;
    }

    private static void WriteEdit(BinaryWriter o, SettingsEdit edit)
    {
        var keys = edit.Keys.ToList();
        o.Write(keys.Count);
        foreach (var k in keys)
        {
            o.Write(k.Name);
            WriteText(o, k.Line);
            o.Write(k.Setting);
        }
        o.Write(edit.Time != null);
        o.Write(edit.Time ?? 0);
    }

    private static SettingsEdit ReadEdit(BinaryReader i)
    {
        int count = HistoryFile.ReadCount(i);
        var edit = SettingsEdit.None;
        for (int n = 0; n < count; n++)
        {
            edit = edit.With(new KeyEdit(i.ReadCheckedString(), ReadText(i), i.ReadBoolean()));
        }
        bool timed = i.ReadBoolean();
        double time = i.ReadDouble();
        return edit.At(timed ? time : null);
    }
}
