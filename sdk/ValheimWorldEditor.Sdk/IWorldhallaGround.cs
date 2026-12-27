namespace ValheimWorldEditor.Sdk;

/// <summary>
/// A world's ground (<see cref="IGroundLayout"/>) of a mod that may answer the game through Worldhalla. Expand World Size
/// and Data know Worldhalla and ask it themselves: the forest is asked at the point once more over the world's stretch,
/// and the altitudes of Data's world rules are its ground's.
/// </summary>
public interface IWorldhallaGround : IGroundLayout
{
    /// <summary>Whether the game asks Worldhalla for this ground (a mod may have done without it in older versions).</summary>
    bool ThroughWorldhalla { get; }
}
