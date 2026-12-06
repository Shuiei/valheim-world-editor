using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using WorldEditorBridge.Api;

namespace WorldEditorBridge;

public sealed partial class WorldEditorBridgePlugin
{
    /// <summary>Prefab hash of _TerrainCompiler, the per-zone object holding the zone's ground edits (TCData).</summary>
    private static readonly int TerrainCompilerPrefab = "_TerrainCompiler".GetStableHashCode();

    /// <summary>
    /// POST /terrain: sets the terrain data of each zone's terrain compiler object (creating it when the zone has
    /// none). The game syncs the object to everyone, and TerrainComp reloads when its data changes. A zone with two or
    /// more compilers (a game bug) gets the data in every one: the game keeps whichever has the most operations and
    /// removes the others when the zone loads, so a copy left with its old data could win and throw the ground away.
    /// </summary>
    /// <returns>JSON: how many zones were applied and how many compilers were made; and what the mods are told.</returns>
    private (byte[] Json, AppliedChanges Changes) ApplyTerrain(byte[] body)
    {
        ZPackage pkg = new(body);
        int count = pkg.ReadInt();
        var dict = AllZdos();
        Dictionary<Vector2s, List<ZDO>> compilers = [];
        foreach (ZDO zdo in dict.Values)
        {
            if (zdo.GetPrefab() == TerrainCompilerPrefab)
            {
                Vector2s zone = ZoneSystem.GetZone(zdo.GetPosition());
                if (!compilers.TryGetValue(zone, out List<ZDO> list))
                {
                    compilers[zone] = list = [];
                }
                list.Add(zdo);
            }
        }
        int applied = 0, created = 0;
        List<Zone> zones = [];
        for (int i = 0; i < count; i++)
        {
            int zx = pkg.ReadInt(), zz = pkg.ReadInt();
            byte[] data = pkg.ReadByteArray();
            zones.Add(new Zone(zx, zz));
            Vector2s key = new((short)zx, (short)zz);
            if (!compilers.TryGetValue(key, out List<ZDO> copies))
            {
                compilers[key] = copies = [CreateTerrainCompiler(key)];
                created++;
            }
            foreach (ZDO tc in copies)
            {
                tc.Set(ZDOVars.s_TCData, KeepSnowTimer(tc.GetByteArray(ZDOVars.s_TCData), data));
            }
            applied++;
        }
        Logger.LogInfo($"WorldEditorBridge: applied terrain to {applied} zone(s) ({created} new)");
        return (Encoding.UTF8.GetBytes($"{{\"applied\":{applied},\"created\":{created}}}"), new AppliedChanges([], [], zones, []));
    }

    /// <summary>
    /// The new terrain data with the server's own snow timer (TerrainComp.m_lastSnowTimerIncrement, the last field of
    /// data version 2): the editor's copy of the world may hold an older one, or none for a zone its copy has no data
    /// for, and the game would then grow all the zone's snow back at once. Data of another version is sent as it is.
    /// </summary>
    /// <param name="existing">The zone's terrain data on the server (compressed); null for none.</param>
    /// <param name="data">The editor's new terrain data (compressed).</param>
    private static byte[] KeepSnowTimer(byte[] existing, byte[] data)
    {
        if (existing == null)
        {
            return data;
        }
        byte[] was = Utils.Decompress(existing), now = Utils.Decompress(data);
        if (was.Length < 12 || now.Length < 12 || BitConverter.ToInt32(was, 0) != 2 || BitConverter.ToInt32(now, 0) != 2)
        {
            return data;
        }
        Buffer.BlockCopy(was, was.Length - 8, now, now.Length - 8, 8);
        return Utils.Compress(now);
    }

    /// <summary>Like ZNetView.Awake for the _TerrainCompiler prefab, at the zone centre.</summary>
    private static ZDO CreateTerrainCompiler(Vector2s zone)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(TerrainCompilerPrefab);
#pragma warning disable IDE0031 // Unity's == null also catches destroyed objects; ?. does not
        ZNetView view = prefab != null ? prefab.GetComponent<ZNetView>() : null;
#pragma warning restore IDE0031
        ZDO zdo = ZDOMan.instance.CreateNewZDO(ZoneSystem.GetZonePos(zone), TerrainCompilerPrefab);
        zdo.Persistent = view == null || view.m_persistent;
        zdo.Type = view != null ? view.m_type : ZDO.ObjectType.Terrain;
        zdo.Distant = view != null && view.m_distant;
        zdo.SetPrefab(TerrainCompilerPrefab);
        return zdo;
    }
}
