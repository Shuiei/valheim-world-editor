namespace TerrainEditor.Editing;

// The clusters of small things across a corner, and the armoury along its walls. Sizes are the game's models'.
internal sealed partial class DungeonDresser
{
    /// <summary>Stores: crates stacked, barrels either side of them, a wood stack, a pot or a chest before them.</summary>
    private bool ClusterStores(Frame f, ClusterSpot at)
    {
        bool dvergr = _mat.Name == "Dvergr";
        var (crate, box) = dvergr ? ("dvergrprops_crate", 0.55f) : ("CargoCrate", 0.45f);
        var (barrel, round) = dvergr ? ("dvergrprops_barrel", 0.8f) : ("barrell", 0.45f);
        if (!Put(f, crate, at.U, at.V, at.Yaw + R(-12, 12), box))
        {
            return false;
        }
        if (Chance(0.6))
        {
            _o.Add(crate, f.W(at.U, at.V, f.Top + Lift + 0.95f), f.Yaw(at.Yaw + R(-25, 25)));
        }
        // Beside the crates and a little before them, off the corner's walls.
        var (along, into) = dvergr ? (1.2f, 1.0f) : (0.9f, 0.6f);
        var (lu, lv) = at.At(-along, into);
        Put(f, barrel, lu, lv, R(0, 360), round);
        var (ru, rv) = at.At(along, into);
        Put(f, Chance(0.5) ? barrel : crate, ru, rv, R(0, 360), round);
        var (last, size) = One([("prop_wood_stack", 1.2f), ("piece_pot1_cracked", 0.4f), ("piece_chest_wood", 0.6f)]);
        var (fu, fv) = at.At(0, into + 0.4f + round + size);
        Put(f, last, fu, fv, last == "piece_chest_wood" ? at.Yaw + R(-12, 12) : R(0, 360), size);
        return true;
    }

    /// <summary>
    /// An armoury: a weapon stand against the wall, an armour stand past its end, and another, a chest or a barrel on the
    /// corner's other wall.
    /// </summary>
    private bool ClusterArmoury(Frame f, ClusterSpot at)
    {
        const float Half = 1.5f, Deep = 0.7f;
        at = at.Middle(Half + 0.15f, Deep + 0.1f);
        if (!PutLong(f, "Morkhalla_WeaponStand", (at.U, at.V), at.Yaw, Half, Deep))
        {
            return false;
        }
        PutLong(f, One("ArmorStand_Male", "ArmorStand_Female"), at.At(Half + 0.85f, 0.35f - Deep), at.Yaw + R(-8, 8), 0.68f, 0.35f);
        var (other, half, deep) = One([("ArmorStand_Male", 0.68f, 0.35f), ("piece_chest_wood", 0.82f, 0.4f), ("barrell", 0.45f, 0.45f)]);
        PutLong(f, other, at.At(deep - Half, Deep + half + 0.3f), at.Yaw + 90 * at.Side + R(-8, 8), half, deep);
        return true;
    }

    /// <summary>An altar: an idol with candles or a skull pile beside it, and an offering in front.</summary>
    private bool ClusterAltar(Frame f, ClusterSpot at)
    {
        string idol = _style.Name switch
        {
            "Temple" => One("StatueFreya", "StatueThor", "StatueSeed"),
            "Goblin warren" => "goblin_totempole",
            "Dvergr hold" => "blackmarble_altar_crystal",
            _ => One("StatueEvil", "StatueDeer", "MountainGraveStone01"),
        };
        if (!Put(f, idol, at.U, at.V, at.Yaw, 0.7f))
        {
            return false;
        }
        if (!_s.Respawn)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var (u, v) = at.At(side * 1.1f, 0);
                Put(f, "Candle_resin", u, v, R(0, 360), 0.2f);
            }
        }
        else
        {
            var (u, v) = at.At(-1.0f, 0.6f);
            Put(f, "skull_pile", u, v, R(0, 360), 0.4f);
        }
        // (Some offerings are heaps a metre and a half wide.)
        var (ou, ov) = at.At(0, 1.6f);
        Put(f, Chance(0.5) ? _b.Pickable : "treasure_stack", ou, ov, R(0, 360), 0.7f);
        return true;
    }

    /// <summary>Bones: a stack in front, skulls and a long bone beside, a skull pile at the foot.</summary>
    private bool ClusterBones(Frame f, ClusterSpot at)
    {
        if (!Put(f, "bone_stack", at.U, at.V, at.Yaw + R(-30, 30), 0.5f))
        {
            return false;
        }
        var (lu, lv) = at.At(-0.9f, 0.6f);
        Put(f, "skull_pile", lu, lv, R(0, 360), 0.5f);
        var (ru, rv) = at.At(0.9f, 0.6f);
        Put(f, One("LargeBone", "Skull1", "skull_pile"), ru, rv, R(0, 360), 0.5f);
        var (fu, fv) = at.At(0, 1.5f);
        Put(f, One("Skull1", "LargeBone_half01", "Pickable_ForestCryptRemains02"), fu, fv, R(0, 360), 0.3f);
        return true;
    }
}
