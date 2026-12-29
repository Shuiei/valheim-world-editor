namespace TerrainEditor.Editing;

/// <summary>What building repeats a piece about (<see cref="Symmetry"/>).</summary>
public enum SymmetryKind
{
    /// <summary>Nothing: a piece stands alone.</summary>
    Off,
    /// <summary>One axis: the other side of an upright mirror.</summary>
    OneAxis,
    /// <summary>Two axes crossing at a right angle: four corners.</summary>
    TwoAxes,
    /// <summary>Three times round a point.</summary>
    Around3,
    /// <summary>Four times round a point.</summary>
    Around4,
    /// <summary>Six times round a point.</summary>
    Around6,
    /// <summary>Eight times round a point.</summary>
    Around8,
}
