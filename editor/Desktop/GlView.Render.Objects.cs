using System.Numerics;
using Silk.NET.OpenGL;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// Drawing the objects: their shader's uniforms, and the batches in their passes (opaque, then see-through).
public sealed partial class GlView
{
    /// <summary>
    /// Sets the object shader's uniforms for the frame (the matrix, the sun, the fog, the eye, the cut), and the cells
    /// the view is in when the cells are shown.
    /// </summary>
    /// <param name="s">The area shown.</param>
    /// <param name="vp">The camera's view × projection of the frame.</param>
    /// <param name="eye">The eye's position.</param>
    /// <returns>The material uniforms, to draw the batches with.</returns>
    private unsafe MaterialUniforms SetObjectUniforms(WorldScene s, Matrix4x4 vp, Vector3 eye)
    {
        var sun = _light.SunDirView;
        _gl.UseProgram(_objectProg);
        _gl.UniformMatrix4(_u.At(_objectProg, "uViewProj"), 1, false, (float*)&vp);
        _gl.Uniform3(_u.At(_objectProg, "uSun"), sun.X, sun.Y, sun.Z);
        void V3(string n, Vector3 v) => _gl.Uniform3(_u.At(_objectProg, n), v.X, v.Y, v.Z);
        V3("uSunColor", _light.SunColor);
        V3("uAmbient", _light.Ambient);
        V3("uShine", _light.Shine);
        V3("uFogColor", _light.FogColor);
        V3("uSunFogColor", _light.SunFogColor);
        _gl.Uniform1(_u.At(_objectProg, "uFogDensity"), _light.FogDensity);
        _gl.Uniform1(_u.At(_objectProg, "uFogStart"), GameLookGl.FogStart);
        V3("uEye", eye);
        SetLamps(_objectProg, null);
        var u = MaterialUniforms.Of(_u, _objectProg);
        _gl.Uniform1(_u.At(_objectProg, "uMap"), 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        float? cut = CutY;
        _gl.Uniform2(_u.At(_objectProg, "uCut"), cut != null ? 1f : 0f, cut ?? 0f);
        if (_cellScene == s)
        {
            SeeCells(vp, eye);
        }
        return u;
    }

    /// <summary>Draws the opaque batches of the kinds shown, without the buildings when they are seen through.</summary>
    /// <param name="u">The material uniforms.</param>
    /// <param name="seeThrough">Whether the see-through view is on.</param>
    /// <returns>The instances drawn.</returns>
    private int DrawOpaque(MaterialUniforms u, bool seeThrough)
    {
        _drawCalls = 0;
        int drawn = 0;
        foreach (var b in _batches)
        {
            if (_shown[(int)b.Kind] && !b.Material.Transparent && !b.Material.HidesWater && !(seeThrough && b.Kind == ObjectKind.Buildings))
            {
                UseMaterial(b, u);
                _gl.BindVertexArray(b.Vao);
                drawn += DrawCells(b);
            }
        }
        return drawn;
    }

    /// <summary>
    /// Draws the buildings seen through (View), glass and all: faint, blended over what is drawn and not hiding what is
    /// behind them.
    /// </summary>
    /// <param name="u">The material uniforms.</param>
    /// <returns>The instances drawn.</returns>
    private int DrawSeeThroughBuildings(MaterialUniforms u)
    {
        if (!_shown[(int)ObjectKind.Buildings])
        {
            return 0;
        }
        int uSee = _u.At(_objectProg, "uSeeThrough");
        GlBlend.Over(_gl);
        _gl.DepthMask(false);
        _gl.Uniform1(uSee, 1f);
        int drawn = 0;
        foreach (var b in _batches)
        {
            if (b.Kind == ObjectKind.Buildings && !b.Material.HidesWater)
            {
                UseMaterial(b, u);
                _gl.BindVertexArray(b.Vao);
                drawn += DrawCells(b);
            }
        }
        _gl.Uniform1(uSee, 0f);
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
        return drawn;
    }
}
