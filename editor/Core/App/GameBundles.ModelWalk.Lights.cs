using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace TerrainEditor.App;

/// <summary>
/// The model walk's lights: the point lights a prefab shines with, a fire's as when it burns.
/// </summary>
public sealed partial class GameBundles
{
    internal sealed partial class ModelWalk
    {
        /// <summary>
        /// The lights found, in the walk's order.
        /// </summary>
        public List<Light> Lights { get; } = [];
        /// <summary>
        /// The objects a fire shows while it burns: walked though the prefab has them off.
        /// </summary>
        private readonly HashSet<long> _burning = [];
        /// <summary>
        /// The objects a fire shows in place of those when it is low on fuel.
        /// </summary>
        private readonly HashSet<long> _burningLow = [];

        /// <summary>
        /// Finds the point lights of an object and those below it: of active objects, and of what a fire that burns fuel
        /// shows when it is well lit (its lights are off in the prefab: the game switches them on by its fuel). Left out
        /// like the model's parts: the worn and broken looks, and a room's saved objects.
        /// </summary>
        /// <param name="goPid">The object.</param>
        /// <param name="parent">Its parent's transform in the model.</param>
        /// <param name="isRoot">Whether it is where the walk starts.</param>
        internal void WalkLights(long goPid, float[] parent, bool isRoot)
        {
            if (!isRoot && (_skipGo.Contains(goPid) || _burningLow.Contains(goPid)) || _owner.Read(_bundle, goPid) is not { } go
                || !isRoot && !go["m_IsActive"].AsBool && !_burning.Contains(goPid))
            {
                return;
            }
            var cs = _owner.Components(_bundle, go).ToList();
            var tr = cs.FirstOrDefault(c => c.Type == (int)AssetClassID.Transform).F;
            if (tr == null)
            {
                return;
            }
            float[] w = isRoot ? Matrix.Identity() : Matrix.Mul(parent, Matrix.Trs(tr["m_LocalPosition"], tr["m_LocalRotation"], tr["m_LocalScale"]));
            foreach (var (type, _, f) in cs)
            {
                if (type == (int)AssetClassID.MonoBehaviour)
                {
                    AddFire(f);
                }
                else if (type == (int)AssetClassID.Light && PointLight(f, w) is { } light)
                {
                    Lights.Add(light);
                }
            }
            foreach (long c in ChildObjects(tr))
            {
                WalkLights(c, w, false);
            }
        }

        /// <summary>
        /// A fire's script (Fireplace): the objects it shows while it burns, the well lit ones rather than the low ones
        /// when it has both.
        /// </summary>
        private void AddFire(AssetTypeValueField f)
        {
            if (!Has(f, "m_enabledObject") || !Has(f, "m_enabledObjectHigh") || !Has(f, "m_enabledObjectLow"))
            {
                return;
            }
            long high = f["m_enabledObjectHigh.m_PathID"].AsLong, low = f["m_enabledObjectLow.m_PathID"].AsLong;
            _burning.Add(f["m_enabledObject.m_PathID"].AsLong);
            _burning.Add(high);
            if (high != 0 && low != high)
            {
                _burningLow.Add(low);
            }
        }

        /// <summary>
        /// A Light component that shines all round, placed; null for a disabled one, one without reach, and the kinds that
        /// are not lamps (Unity's type 2 is a point light; the spots are shafts of daylight in caves).
        /// </summary>
        /// <param name="f">The component's fields.</param>
        /// <param name="w">Its object's transform in the model.</param>
        private static Light? PointLight(AssetTypeValueField f, float[] w)
        {
            const int Point = 2;
            float range = f["m_Range"].AsFloat, intensity = f["m_Intensity"].AsFloat;
            if (!f["m_Enabled"].AsBool || f["m_Type"].AsInt != Point || range <= 0 || intensity <= 0)
            {
                return null;
            }
            var c = f["m_Color"];
            return new Light([w[3], w[7], w[11]], [c["r"].AsFloat, c["g"].AsFloat, c["b"].AsFloat], intensity, range);
        }
    }
}
