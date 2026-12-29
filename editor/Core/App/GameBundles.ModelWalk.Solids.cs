using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace TerrainEditor.App;

/// <summary>
/// The model walk's solid pass: an object's colliders as triangles, in place of its renderers.
/// </summary>
public sealed partial class GameBundles
{
    internal sealed partial class ModelWalk
    {
        /// <summary>
        /// The layers that stop a player: Default, piece, terrain, static_solid, Default_small, blocker and vehicle.
        /// </summary>
        private static readonly HashSet<int> StoppingLayers = [0, 10, 11, 15, 20, 23, 28];

        /// <summary>How many sides a round collider (a ball, a capsule) gets.</summary>
        private const int Sides = 10;

        /// <summary>The walk gathers the solid colliders (<see cref="Corners"/>), not the renderers' parts.</summary>
        public bool OnlySolids { get; init; }

        /// <summary>The solid colliders' triangles found, in the walk's order: x, y, z for each corner.</summary>
        public List<float> Corners { get; } = [];

        /// <summary>
        /// A player gets past it in game: a door to open, or something to break or mine that is no building piece (the
        /// mud of a sunken crypt, a cave's ice, a rusty gate).
        /// </summary>
        public bool GivesWay { get; private set; }

        /// <summary>Gathers the solid colliders of an object, when its layer stops a player.</summary>
        /// <param name="go">The object.</param>
        /// <param name="cs">Its components as (type, path id, fields).</param>
        /// <param name="w">Its transform in the prefab.</param>
        private void AddSolids(AssetTypeValueField go, List<(int Type, long Pid, AssetTypeValueField F)> cs, float[] w)
        {
            GivesWay |= IsPassable(cs);
            if (!StoppingLayers.Contains(go["m_Layer"].AsInt))
            {
                return;
            }
            foreach (var (type, _, c) in cs)
            {
                if ((AssetClassID)type is not (AssetClassID.BoxCollider or AssetClassID.SphereCollider or AssetClassID.CapsuleCollider or AssetClassID.MeshCollider)
                    || !c["m_Enabled"].AsBool || c["m_IsTrigger"].AsBool)
                {
                    continue;
                }
                AddCollider((AssetClassID)type, c, w);
            }
        }

        /// <summary>
        /// Whether an object's scripts let a player past it: Door, Destructible, or worn down (WearNTear) with only a
        /// name shown over it (HoverText), as the rusty gates have.
        /// </summary>
        /// <param name="cs">The object's components.</param>
        private static bool IsPassable(List<(int Type, long Pid, AssetTypeValueField F)> cs)
        {
            var scripts = cs.Where(c => c.Type == (int)AssetClassID.MonoBehaviour).Select(c => c.F).ToList();
            return scripts.Exists(f => (Has(f, "m_keyItem") && Has(f, "m_openEffects")) || Has(f, "m_destructibleType"))
                || (scripts.Exists(f => Has(f, "m_noRoofWear")) && scripts.Exists(f => Has(f, "m_text") && Has(f, "m_hoverOffset")));
        }

        /// <summary>Adds one collider's triangles.</summary>
        /// <param name="type">What collider it is.</param>
        /// <param name="c">Its fields.</param>
        /// <param name="w">Its object's transform in the prefab.</param>
        private void AddCollider(AssetClassID type, AssetTypeValueField c, float[] w)
        {
            if (type == AssetClassID.MeshCollider)
            {
                if (_owner.Resolve(_bundle, c["m_Mesh"]) is { } at && _owner.Read(at.Bundle, at.PathId) is { } m)
                {
                    var mesh = _owner.ReadMesh(at, m);
                    foreach (int i in mesh.Submeshes.SelectMany(s => s))
                    {
                        Corner(w, mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2]);
                    }
                }
                else
                {
                    AddUnitysOwn(c["m_Mesh.m_PathID"].AsLong, w);
                }
                return;
            }
            var centre = c["m_Center"];
            float x = centre["x"].AsFloat, y = centre["y"].AsFloat, z = centre["z"].AsFloat;
            if (type == AssetClassID.BoxCollider)
            {
                var size = c["m_Size"];
                AddBox(w, [x, y, z], [size["x"].AsFloat / 2, size["y"].AsFloat / 2, size["z"].AsFloat / 2]);
                return;
            }
            float r = c["m_Radius"].AsFloat;
            bool ball = type == AssetClassID.SphereCollider;
            AddRound(w, [x, y, z], r, ball ? 0 : Math.Max(0, c["m_Height"].AsFloat / 2 - r), ball ? 1 : c["m_Direction"].AsInt);
        }

        /// <summary>
        /// Adds a shape every Unity game has without a file of its own (a cube, a square...): the game's rooms have
        /// floors made of them.
        /// </summary>
        /// <param name="shape">Which one: its fixed number in Unity's default resources. Another number adds nothing.</param>
        /// <param name="w">Its object's transform in the prefab.</param>
        private void AddUnitysOwn(long shape, float[] w)
        {
            switch (shape)
            {
                case 10202:
                    AddBox(w, [0, 0, 0], [0.5f, 0.5f, 0.5f]);
                    break;
                case 10207:
                    AddRound(w, [0, 0, 0], 0.5f, 0, 1);
                    break;
                case 10206 or 10208:
                    AddRound(w, [0, 0, 0], 0.5f, 0.5f, 1);
                    break;
                case 10209:
                    Quad(w, [-5, 0, -5], [5, 0, -5], [5, 0, 5], [-5, 0, 5]);
                    break;
                case 10210:
                    Quad(w, [-0.5f, -0.5f, 0], [0.5f, -0.5f, 0], [0.5f, 0.5f, 0], [-0.5f, 0.5f, 0]);
                    break;
                default:
                    break;
            }
        }

        /// <summary>Adds a box's six sides.</summary>
        /// <param name="w">Its object's transform in the prefab.</param>
        /// <param name="c">Its centre.</param>
        /// <param name="h">Its half size.</param>
        private void AddBox(float[] w, float[] c, float[] h)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                foreach (int side in new[] { -1, 1 })
                {
                    float[] At(int su, int sv)
                    {
                        float[] p = [.. c];
                        p[axis] += side * h[axis];
                        p[u] += su * h[u];
                        p[v] += sv * h[v];
                        return p;
                    }
                    Quad(w, At(-1, -1), At(1, -1), At(1, 1), At(-1, 1));
                }
            }
        }

        /// <summary>
        /// Adds a ball or a capsule as rings of flat sides from one end to the other.
        /// </summary>
        /// <param name="w">Its object's transform in the prefab.</param>
        /// <param name="c">Its centre.</param>
        /// <param name="r">Its radius.</param>
        /// <param name="half">Half the length between its two end balls' middles (0 for a ball).</param>
        /// <param name="axis">The axis it runs along: 0 x, 1 y, 2 z.</param>
        private void AddRound(float[] w, float[] c, float r, float half, int axis)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            // The rings: how far along the axis, and how wide.
            const float Slant = 0.70710677f;
            (float Along, float Wide)[] rings = [(-half - r, 0), (-half - r * Slant, r * Slant), (-half, r), (half, r), (half + r * Slant, r * Slant), (half + r, 0)];
            float[] At((float Along, float Wide) ring, int k)
            {
                float a = k * MathF.Tau / Sides;
                float[] p = [.. c];
                p[axis] += ring.Along;
                p[u] += ring.Wide * MathF.Cos(a);
                p[v] += ring.Wide * MathF.Sin(a);
                return p;
            }
            foreach (var (from, to) in rings.Zip(rings.Skip(1)))
            {
                for (int k = 0; k < Sides; k++)
                {
                    Quad(w, At(from, k), At(from, k + 1), At(to, k + 1), At(to, k));
                }
            }
        }

        /// <summary>Adds a quad (its corners in order round it) as two triangles.</summary>
        private void Quad(float[] w, float[] a, float[] b, float[] c, float[] d)
        {
            foreach (float[] p in new[] { a, b, c, a, c, d })
            {
                Corner(w, p[0], p[1], p[2]);
            }
        }

        /// <summary>Adds one corner, from its object's own frame to the prefab's.</summary>
        private void Corner(float[] w, float x, float y, float z)
        {
            for (int row = 0; row < 3; row++)
            {
                Corners.Add(w[row * 4] * x + w[row * 4 + 1] * y + w[row * 4 + 2] * z + w[row * 4 + 3]);
            }
        }
    }
}
