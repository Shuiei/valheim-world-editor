using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Save;

// The world's settings in a save: its global keys, in the world file and the zone data, and its time.
public static partial class WorldWriter
{
    /// <summary>What a save with changed settings must read back as.</summary>
    /// <param name="Settings">The settings.</param>
    /// <param name="File">The world file around its keys, as it was.</param>
    private sealed record KeptSettings(WorldSettings Settings, WorldFile.Parts File);

    /// <summary>
    /// Works out the settings of the new save from the files of the one it is made from, and writes its world file: with
    /// the changed keys, or copied as it is when none of its keys change.
    /// </summary>
    /// <param name="from">The path of the save it is made from, without extension.</param>
    /// <param name="main">The path of the new save, without extension.</param>
    /// <param name="edit">The settings changed.</param>
    /// <param name="plan">The save's plan, for how many change.</param>
    /// <returns>What the new save must have; its zone data is still to be written.</returns>
    private static KeptSettings WriteSettings(string from, string main, SettingsEdit edit, Planned plan)
    {
        byte[] file = File.ReadAllBytes(from + ".fwl2");
        var parts = WorldFile.Split(file);
        var db = ZoneDb.Load(from + ".db2");
        var was = new WorldSettings(parts.Keys, db.GlobalKeys, db.NetTime);
        var now = edit.On(was);
        WriteAllBytesDurable(main + ".fwl2", now.Starting.SequenceEqual(was.Starting) ? file : WorldFile.WithKeys(file, now.Starting));
        plan.SettingsChanged = WorldChoices.Count(edit.Against(was), SettingsEdit.None, WorldOptions.Current);
        return new KeptSettings(now, parts);
    }

    /// <summary>
    /// Checks the settings of the new save as read back: both lists of keys, key by key in their order, the time, and the
    /// rest of the world file byte for byte.
    /// </summary>
    /// <param name="after">The new save read back.</param>
    /// <param name="main">Its path, without extension.</param>
    /// <param name="kept">What it must have.</param>
    /// <returns>What is wrong, or null when all is right.</returns>
    private static string? CheckSettings(WorldSave after, string main, KeptSettings kept)
    {
        if (!after.StartingGlobalKeys.SequenceEqual(kept.Settings.Starting) || after.Zones?.GlobalKeys.SequenceEqual(kept.Settings.Loaded) != true)
        {
            return "the world's keys differ";
        }
#pragma warning disable S1244 // Written and read as it is, to the last digit.
        if (after.Zones.NetTime != kept.Settings.Time)
        {
            return $"the world's time is {after.Zones.NetTime}, expected {kept.Settings.Time}";
        }
#pragma warning restore S1244
        var file = WorldFile.Split(File.ReadAllBytes(main + ".fwl2"));
        return file.Before.SequenceEqual(kept.File.Before) && file.After.SequenceEqual(kept.File.After) && file.Rest.SequenceEqual(kept.File.Rest)
            ? null : "the rest of the world file differs";
    }
}
