using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// The area's fires, torches and lamps, from dusk to dawn (DayLight.Lamps): gathered from the kinds shown, the nearest
// given to the shaders.
public sealed partial class GlView
{
    /// <summary>Every lamp of the area whose object is shown, in view space.</summary>
    private readonly List<Lamps.Lamp> _lamps = [];
    /// <summary>The objects, or the kinds shown, changed: the lamps are gathered again when next needed.</summary>
    private volatile bool _lampsStale = true;
    /// <summary>The frame's lamps, and what they were chosen for.</summary>
    private Lamps.Lamp[] _lampsLit = [];
    /// <summary>See <see cref="_lampsLit"/>.</summary>
    private (Vector3 From, float Strength) _lampsFor;

    /// <summary>
    /// The lamps of the frame: none by day (nothing is even gathered), else the nearest to the point the view turns
    /// around, or to the eye when walking or flying.
    /// </summary>
    /// <param name="eye">The eye's position.</param>
    private void ChooseLamps(Vector3 eye)
    {
        float strength = _light.Lamps;
        if (strength <= 0)
        {
            _lampsLit = [];
            _lampsFor = default;
            return;
        }
        Vector3 from;
        lock (_camLock)
        {
            from = _eye == EyeMode.Orbit ? _target : eye;
        }
        if (!_lampsStale && _lampsFor == (from, strength))
        {
            return;
        }
        if (_lampsStale)
        {
            _lampsStale = false;
            GatherLamps();
        }
        _lampsFor = (from, strength);
        _lampsLit = Lamps.Nearest(_lamps, from, strength);
    }

    /// <summary>The lamps of the things, the dungeons' rooms, the locations' parts and the stands' items that are shown.</summary>
    private void GatherLamps()
    {
        _lamps.Clear();
        lock (_groups)
        {
            foreach (var g in _groups.Values.Where(g => _shown[(int)g.Kind]))
            {
                _lamps.AddRange(g.LampsPlaced);
            }
        }
        if (_shown[(int)ObjectKind.Dungeons])
        {
            _lamps.AddRange(_roomsMade.Lamps);
        }
        if (_shown[(int)ObjectKind.Ruins])
        {
            _lamps.AddRange(_locationsMade.Lamps);
        }
        // Those of the kinds hidden are not among them.
        _lamps.AddRange(_standsMade.Lamps);
    }

    /// <summary>
    /// Gives the frame's lamps to the program in use (<see cref="GameLookGl.LampLight"/>).
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="unity">For a program that works in Unity's world space (the game's ground and water): the area it is
    /// offset by; null for view space.</param>
    private unsafe void SetLamps(uint program, WorldScene? unity)
    {
        int n = _lampsLit.Length;
        _gl.Uniform1(_u.At(program, "uLamps"), n);
        if (n == 0)
        {
            return;
        }
        Span<Vector4> at = stackalloc Vector4[n], colors = stackalloc Vector4[n];
        for (int i = 0; i < n; i++)
        {
            var l = _lampsLit[i];
            var p = unity == null ? l.Position : new Vector3(l.Position.X + unity.Cx, l.Position.Y, unity.Cz - l.Position.Z);
            at[i] = new Vector4(p, 1 / (l.Range * l.Range));
            colors[i] = new Vector4(l.Color, 0);
        }
        fixed (Vector4* a = at, c = colors)
        {
            _gl.Uniform4(_u.At(program, "uLampAt"), (uint)n, (float*)a);
            _gl.Uniform4(_u.At(program, "uLampColor"), (uint)n, (float*)c);
        }
    }
}
