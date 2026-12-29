using System.Numerics;
using Silk.NET.OpenGL;

namespace TerrainEditor.Desktop;

// The arrow before a piece being placed, on its front side (FrontArrow).
public sealed partial class GlView
{
    /// <summary>The front arrows on the graphics card.</summary>
    private uint _frontVao, _frontVbo;

    /// <summary>An arrow on the ground shows the front of a piece being placed (View: Front arrow).</summary>
    public bool FrontArrows { get => _frontArrows; set { _frontArrows = value; Wake(); } }
    /// <summary>Backs <see cref="FrontArrows"/>.</summary>
    private volatile bool _frontArrows = true;

    /// <summary>The front arrows of what the Place tool (or Build) shows, over everything else.</summary>
    private void DrawFronts(WorldScene s, PlaceInput place, Matrix4x4 vp)
    {
        if (!FrontArrows)
        {
            return;
        }
        var data = new List<float>();
        foreach (var p in place.Fronts)
        {
            var (x, z) = GridToView(s, p.X - s.OriginX, p.Z - s.OriginZ);
            data.AddRange([x, p.Y, z]);
        }
        DrawLines(ref _frontVao, ref _frontVbo, [.. data], vp, new Vector4(1, 0.78f, 0.25f, 0.9f), PrimitiveType.Triangles, blend: true);
    }
}
