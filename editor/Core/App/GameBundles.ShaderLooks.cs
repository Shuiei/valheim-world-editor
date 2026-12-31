using AssetsTools.NET;

namespace TerrainEditor.App;

/// <summary>
/// What a shader says of how its materials are drawn: its name, its properties and the faces it leaves out.
/// </summary>
public sealed partial class GameBundles
{
    /// <summary>
    /// What is kept of a shader.
    /// </summary>
    /// <param name="Name">Its name, empty when it cannot be read.</param>
    /// <param name="Properties">The names of the properties it has: a material keeps the values of those of the shaders it
    /// had before too.</param>
    /// <param name="CullsNothing">Whether it draws both sides of a face whatever the material says.</param>
    /// <param name="Blends">Whether it lets what is behind show through whatever the material says.</param>
    private sealed record ShaderLook(string Name, IReadOnlySet<string> Properties, bool CullsNothing, bool Blends);

    /// <summary>What is known of a shader that cannot be read: nothing.</summary>
    private static readonly ShaderLook NoShader = new("", new HashSet<string>(), false, false);

    /// <summary>
    /// What was read of the shaders so far. Kept: a shader's fields are its programs' too, and those of a mod that carries
    /// a copy of Unity's Standard take a second to read, which was once for each material that uses it.
    /// </summary>
    private readonly Dictionary<Where, ShaderLook> _shaderLooks = [];

    /// <summary>What a shader says of how its materials are drawn, read once.</summary>
    private ShaderLook LookOf(Where at)
    {
        if (!_shaderLooks.TryGetValue(at, out var look))
        {
            _shaderLooks[at] = look = Read(at.Bundle, at.PathId) is { } f && Has(f, "m_ParsedForm") ? LookOf(f["m_ParsedForm"]) : NoShader;
        }
        return look;
    }

    /// <summary>A shader's name, properties, culling and blending, from its parsed form (its first pass's).</summary>
    private static ShaderLook LookOf(AssetTypeValueField form)
    {
        var properties = Has(form, "m_PropInfo") ? form["m_PropInfo.m_Props.Array"].Children.Select(p => p["m_Name"].AsString).ToHashSet(StringComparer.Ordinal) : [];
        var pass = Has(form, "m_SubShaders") ? form["m_SubShaders.Array"].Children?.FirstOrDefault()?["m_Passes.Array"].Children?.FirstOrDefault() : null;
        var state = pass != null && Has(pass, "m_State") ? pass["m_State"] : null;
        // Unity's Off is 0 for culling; 0 (Zero) of what is behind stays where nothing shows through.
        return new ShaderLook(form["m_Name"].AsString, properties, state != null && Written(state, "culling") == 0,
            state != null && Has(state, "rtBlend0") && Written(state["rtBlend0"], "destBlend") is > 0);
    }

    /// <summary>
    /// A value of a pass's state when it is written in the shader; null when it is taken from a property of the material, or
    /// not there.
    /// </summary>
    private static float? Written(AssetTypeValueField state, string field) =>
        Has(state, field) && state[field]["name"].AsString is "" or "<noninit>" ? state[field]["val"].AsFloat : null;
}
