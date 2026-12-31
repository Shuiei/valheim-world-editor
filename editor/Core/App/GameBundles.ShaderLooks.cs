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
    private sealed record ShaderLook(string Name, IReadOnlySet<string> Properties, bool CullsNothing);

    /// <summary>What is known of a shader that cannot be read: nothing.</summary>
    private static readonly ShaderLook NoShader = new("", new HashSet<string>(), false);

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

    /// <summary>A shader's name, properties and culling, from its parsed form.</summary>
    private static ShaderLook LookOf(AssetTypeValueField form)
    {
        var properties = Has(form, "m_PropInfo") ? form["m_PropInfo.m_Props.Array"].Children.Select(p => p["m_Name"].AsString).ToHashSet(StringComparer.Ordinal) : [];
        var pass = form["m_SubShaders.Array"].Children?.FirstOrDefault()?["m_Passes.Array"].Children?.FirstOrDefault();
        return new ShaderLook(form["m_Name"].AsString, properties, pass != null && Has(pass, "m_State") && CullsNothing(pass["m_State"]));
    }

    /// <summary>
    /// Whether a pass culls neither side: its culling is 0 (Unity's Off), written in the shader and not taken from a
    /// property of the material.
    /// </summary>
    private static bool CullsNothing(AssetTypeValueField state) =>
        Has(state, "culling") && state["culling.val"].AsFloat == 0 && state["culling.name"].AsString is "" or "<noninit>";
}
