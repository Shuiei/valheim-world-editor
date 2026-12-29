
namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>Go to a player: right here when they are in the area, else the area around them.</summary>
    internal async Task GoToPlayer(string? name)
    {
        if (name == null || View.Scene is not { } s || LivePlayers.FirstOrDefault(p => p.Name == name) is not { Name: not null } p)
        {
            return;
        }
        if (await BringIntoArea(s, name, p.World.X, p.World.Z))
        {
            View.Focus(p.World);
            Msg("live.msg.lookingAt", name);
        }
    }

    /// <summary>
    /// A world point brought into the area: nothing when it is there already, else the area moved around it, at the size
    /// it has.
    /// </summary>
    /// <param name="s">The area open.</param>
    /// <param name="name">What is there, for the message when the area cannot move now.</param>
    /// <param name="x">World x.</param>
    /// <param name="z">World z.</param>
    /// <returns>Whether the point is in the area open now; why not is said.</returns>
    private async Task<bool> BringIntoArea(WorldScene s, string name, float x, float z)
    {
        float gx = x - s.OriginX, gz = z - s.OriginZ;
        if ((gx > 2 && gz > 2 && gx < s.W - 3 && gz < s.H - 3) || s.Owner == null)
        {
            return true;
        }
        if (MoveBlocker() is { } why)
        {
            Msg("live.msg.cannotGo", name, why);
            return false;
        }
        var (zx, zz) = TerrainEditor.Save.ChunkMath.SectorOf(x, z);
        return await EditBlock(zx - s.ZonesX / 2, zz - s.ZonesZ / 2, s.ZonesX, s.ZonesZ);
    }
}
