namespace TerrainEditor.Editing;

// The clusters with long furniture, along a wall. Sizes are the game's models' (metres, from their vertices).
internal sealed partial class DungeonDresser
{
    /// <summary>A camp: a bedroll along the wall, a fire in its pit before it, and a stack of wood or a barrel past its end.</summary>
    private bool ClusterCamp(Frame f, ClusterSpot at)
    {
        // The first is long one way and the second the other.
        bool wide = Chance(0.5);
        var (half, deep) = wide ? (2.1f, 1.1f) : (1.1f, 0.4f);
        at = at.Middle(half + 0.15f, deep + 0.15f);
        float turn = R(-5, 5);
        // (A wide one is turned a quarter, so its floor is kept along the wall by hand.)
        if (wide ? !PutTurned(f, "Morkhalla_Bedroll1", at, turn, half, deep) : !PutLong(f, "Morkhalla_Bedroll2", (at.U, at.V), at.Yaw + turn, half, deep))
        {
            return false;
        }
        var (pit, round) = Chance(0.5) ? ("Morkhalla_firepit", 1.5f) : ("fire_pit", 0.8f);
        // (A wide pit before a short bedroll keeps off the corner's other wall.)
        float shift = Math.Max(0, round - half);
        var (fu, fv) = at.At(shift, deep + round + 0.3f);
        Put(f, pit, fu, fv, R(0, 360), round);
        var (fuel, size) = One([("prop_wood_stack", 1.2f), ("piece_pot3_cracked", 0.45f), ("barrell", 0.45f)]);
        var (ru, rv) = at.At(Math.Max(half, shift + round * 0.7f) + size + 0.1f, Math.Max(0, size - deep));
        Put(f, fuel, ru, rv, R(0, 360), size);
        return true;
    }

    /// <summary>Puts a piece whose long side is its own z along the cluster's wall, keeping the floor under all of it.</summary>
    private bool PutTurned(Frame f, string prefab, ClusterSpot at, float turn, float half, float deep)
    {
        float reach = half - deep;
        var spots = new[] { -reach, 0, reach }.Select(d => at.At(d, 0)).ToList();
        if (!spots.TrueForAll(s => f.Free(s.U, s.V, deep)) || !Put(f, prefab, at.U, at.V, at.Yaw + 90 + turn, 0))
        {
            return false;
        }
        spots.ForEach(s => f.Take(s.U, s.V, deep));
        return true;
    }

    /// <summary>A meal: a table with food or a tankard, a seat on the wall's side of it and a bench on the other.</summary>
    private bool ClusterMeal(Frame f, ClusterSpot at)
    {
        var d = Furniture;
        at = at.Middle(Math.Max(d.Half, d.BenchHalf) + 0.15f, d.Deep + 0.85f);
        if (!PutLong(f, d.Table, (at.U, at.V), at.Yaw, d.Half, d.Deep))
        {
            return false;
        }
        Put(f, Chance(0.5) ? FeastFood : "prop_Tankard", at.U, at.V, R(0, 360), 0, y: d.Top, force: true);
        PutLong(f, d.Bench, at.At(0, d.Deep + 0.5f), at.Yaw + 180, d.BenchHalf, Math.Min(0.4f, d.BenchHalf));
        var (ku, kv) = at.At(0, -(d.Deep + 0.4f));
        Put(f, d.Seat, ku, kv, at.Yaw, 0.35f);
        return true;
    }

    /// <summary>A scribe's desk: a table against the wall with a chair, candles or a lantern on it, and a chest past its end.</summary>
    private bool ClusterScribe(Frame f, ClusterSpot at)
    {
        var d = Furniture;
        at = at.Middle(d.Half + 0.15f, d.Deep + 0.1f);
        if (!PutLong(f, d.Table, (at.U, at.V), at.Yaw, d.Half, d.Deep))
        {
            return false;
        }
        // What stands on the table keeps to its long side. Only a table that is a building piece carries a light the
        // support check can see; else it stands before the desk's end, clear of the chair.
        if (!Stability.Known(d.Table))
        {
            var (su, sv) = at.At(-(d.Half - 0.15f), d.Deep + 0.35f);
            Put(f, _mat.Name == "Dvergr" ? "dvergrprops_lantern_standing" : _b.Torch, su, sv, at.Yaw, 0.25f);
        }
        else if (!_s.Respawn)
        {
            foreach (float along in new[] { 0.5f, -0.6f })
            {
                var (au, av) = at.At(along, 0);
                Put(f, "Candle_resin", au, av, R(0, 360), 0, y: d.Top, force: true);
            }
        }
        else
        {
            Put(f, "piece_hoodedlantern", at.U, at.V, at.Yaw, 0, y: d.Top, force: true);
        }
        var (cu, cv) = at.At(0, d.Deep + 0.45f);
        Put(f, d.Seat, cu, cv, at.Yaw + 180, 0.35f);
        var (chest, half, deep) = _mat.Name == "Dvergr" ? ("dvergrprops_crate", 0.5f, 0.5f) : ("piece_chest_wood", 0.82f, 0.4f);
        PutLong(f, chest, at.At(d.Half + half + 0.15f, deep - d.Deep), at.Yaw, half, deep);
        return true;
    }

    /// <summary>
    /// A workshop: a bench against the wall with a tool past its end, and a stack of wood, a pickaxe or another tool on
    /// the corner's other wall.
    /// </summary>
    private bool ClusterWorkshop(Frame f, ClusterSpot at)
    {
        var (bench, half, deep) = _mat.Name == "Dvergr" ? ("dvergrprops_table", 0.91f, 0.67f) : ("piece_workbench", 1.55f, 0.68f);
        at = at.Middle(half + 0.15f, deep + 0.1f);
        if (!PutLong(f, bench, (at.U, at.V), at.Yaw, half, deep))
        {
            return false;
        }
        var (tool, th, td) = One([("prop_piece_workbench_ext1", 0.6f, 0.36f), ("prop_piece_workbench_ext2", 1.21f, 0.9f)]);
        PutLong(f, tool, at.At(half + th + 0.15f, td - deep), at.Yaw, th, td);
        var (other, oh, od) = One([("prop_wood_stack", 1.2f, 1.2f), ("dvergrprops_pickaxe", 0.5f, 0.3f), ("prop_piece_workbench_ext4", 0.91f, 0.25f)]);
        PutLong(f, other, at.At(od - half, deep + oh + 0.3f), at.Yaw + 90 * at.Side, oh, od);
        return true;
    }
}
