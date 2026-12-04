using System.Globalization;

namespace ExpandWorld.WorldEditor;

// A setting's text as a value, as the mods read it.
public static partial class ExpandWorldMod
{
    /// <summary>A setting's number, as the mod reads it (invariant culture); the default when missing or not a number.</summary>
    internal static float Float(string? value, float fallback) => Float(value) ?? fallback;

    /// <summary>A setting's number, or null when missing, empty or not a number (an unset optional setting).</summary>
    internal static float? Float(string? value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && float.IsFinite(f) ? f : null;

    /// <summary>A setting's whole number; the default when missing or not one.</summary>
    internal static int Int(string? value, int fallback) => Int(value) ?? fallback;

    /// <summary>A setting's whole number, or null when missing or not one.</summary>
    internal static int? Int(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : null;

    /// <summary>A text as the mod keeps a name it may leave blank: null when blank, else without spaces around.</summary>
    internal static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>A setting's true or false; the default when missing or neither.</summary>
    internal static bool Bool(string? value, bool fallback) => bool.TryParse(value, out bool b) ? b : fallback;

    /// <summary>
    /// Whether one of Expand World Data's data switches ("Location data", ...) is on, so that the mod reads that kind's
    /// files. Data 1.84 made them On, Automatic or Off (any case), reading the files only when On: Automatic turns
    /// itself On once the game runs and a data file is edited, which the editor cannot know. A file from before 1.84
    /// still says true or false until the mod migrates it (true to On, false to Automatic).
    /// </summary>
    internal static bool DataSwitchOn(string? value)
    {
        string text = value?.Trim() ?? "";
        return text.Equals("On", StringComparison.OrdinalIgnoreCase) || (bool.TryParse(text, out bool b) && b);
    }
}
