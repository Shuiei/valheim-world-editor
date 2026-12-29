namespace WorldEditor.Tests.GameCode;

// Made-up lists of names, in place of the game's code for the World page's scan (this assembly put in as
// assembly_valheim.dll): found by their names alone.

/// <summary>Global keys: two settings, the mark after them, then two of the world's progress.</summary>
public enum GlobalKeys
{
    /// <summary>A setting with a value.</summary>
    PlayerDamage = 0,
    /// <summary>A setting that is there or not.</summary>
    NoMap = 1,
    /// <summary>The mark: the settings come before it.</summary>
    NonServerOption = 2,
    /// <summary>A boss's key.</summary>
    DefeatedStag = 3,
    /// <summary>Another key.</summary>
    StoneCircle = 4,
    /// <summary>How many there are.</summary>
    Count = 5,
}

/// <summary>World modifiers.</summary>
public enum WorldModifiers
{
    /// <summary>The first the dialog has.</summary>
    Combat = 1,
    /// <summary>One whose title in the dialog is another word.</summary>
    Raids = 4,
}

/// <summary>The modifiers' settings.</summary>
public enum WorldModifierOption
{
    /// <summary>As the game is without.</summary>
    Default = 0,
    /// <summary>Another.</summary>
    Hard = 3,
}

/// <summary>Presets.</summary>
public enum WorldPresets
{
    /// <summary>A preset.</summary>
    Hammer = 7,
}
