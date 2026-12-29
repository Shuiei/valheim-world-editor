using Avalonia;
using Avalonia.Input;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// A dungeon's entrance clicked: the entrances are parts of the game's locations, which no tool selects.
public sealed partial class GlView
{
    /// <summary>
    /// A plain click in the View or Select tool ended: the dungeon entrance under it and where it was clicked, or null
    /// when it was beside every entrance.
    /// </summary>
    internal event Action<(LocationParts.Shown Entrance, Point At)?>? EntranceClicked;

    /// <summary>How far through the ground's surface an entrance is still clicked, in metres: its foot stands in it.</summary>
    private const float GroundOver = 1;
    /// <summary>How much nearer than the entrance an object of its own may be (its door, a torch), in metres.</summary>
    private const float ThingBefore = 4;

    /// <summary>Tells whether a click was on a dungeon's entrance (<see cref="EntranceClicked"/>).</summary>
    /// <param name="at">Where the pointer is, on the surface.</param>
    /// <param name="size">The surface's size.</param>
    /// <param name="mods">The keys held.</param>
    private void ClickEntrance(Point at, Size size, KeyModifiers mods)
    {
        if (Mode is not (ToolMode.View or ToolMode.Select) || mods != KeyModifiers.None || Panning || !IsSmallLeftPress(at))
        {
            return;
        }
        EntranceClicked?.Invoke(EntranceAt(at, size) is { } entrance ? (entrance, at) : null);
    }

    /// <summary>
    /// The dungeon entrance under a point of the view, or null: only from outside, where nothing hides it, and with the
    /// ruins shown (an entrance not drawn would be given away).
    /// </summary>
    /// <param name="at">The point.</param>
    /// <param name="size">The view's size.</param>
    internal LocationParts.Shown? EntranceAt(Point at, Size size)
    {
        if (!_shown[(int)ObjectKind.Ruins] || Scene is not { Owner: not null } s || WorldRay(at, size) is not { } ray || ray.O.Y > InteriorHeight)
        {
            return null;
        }
        float reach = ray.GroundT + GroundOver ?? float.MaxValue;
        if (ObjectAt(at, size) is int i)
        {
            reach = MathF.Min(reach, System.Numerics.Vector3.Dot(s.Things[i].Position - ray.O, ray.D) + ThingBefore);
        }
        return DungeonSites.EntranceAt(s, Models, ray.O, ray.D, reach);
    }
}
