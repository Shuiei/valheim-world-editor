using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>
/// The triangles of an object in a tree of boxes, to ask what a ray meets first and whether a point is inside them, even
/// where some are missing: by how much of the view from that point they fill (the generalized winding number, Jacobson et
/// al. 2013), those far away taken together (Barill et al. 2018).
/// </summary>
internal sealed class TriangleTree
{
    /// <summary>The most triangles a box is left with.</summary>
    private const int Leaf = 4;

    /// <summary>A box seen from farther than this many times its size is taken as one.</summary>
    private const float Far = 2;

    /// <summary>A box of the tree.</summary>
    private struct Node
    {
        /// <summary>The box.</summary>
        public Vector3 Min, Max;
        /// <summary>The middle of its triangles' surface, and the sum of the ways they face, each as long as its surface.</summary>
        public Vector3 Middle, Facing;
        /// <summary>How far its triangles go from <see cref="Middle"/>.</summary>
        public float Radius;
        /// <summary>Its triangles; for a box that holds others, the second of them is <see cref="Second"/> and the first follows it.</summary>
        public int First, Count, Second;
    }

    /// <summary>The corners, three a triangle, in the tree's order.</summary>
    private readonly Vector3[] _corners;

    /// <summary>The boxes, the one round everything first.</summary>
    private readonly List<Node> _nodes = [];

    /// <summary>Makes the tree.</summary>
    /// <param name="corners">The corners, three a triangle, anticlockwise seen from outside.</param>
    public TriangleTree(Vector3[] corners)
    {
        int n = corners.Length / 3;
        int[] order = [.. Enumerable.Range(0, n)];
        var middles = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            middles[i] = (corners[i * 3] + corners[i * 3 + 1] + corners[i * 3 + 2]) / 3;
        }
        _corners = new Vector3[corners.Length];
        if (n > 0)
        {
            Split(corners, middles, order, 0, n);
        }
    }

    /// <summary>Makes the box of some triangles, and those in it.</summary>
    /// <returns>Its index.</returns>
    private int Split(Vector3[] corners, Vector3[] middles, int[] order, int first, int count)
    {
        int at = _nodes.Count;
        _nodes.Add(default);
        int second = 0;
        if (count > Leaf)
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (int i in order.AsSpan(first, count))
            {
                min = Vector3.Min(min, middles[i]);
                max = Vector3.Max(max, middles[i]);
            }
            var size = max - min;
            int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
            order.AsSpan(first, count).Sort((a, b) => middles[a][axis].CompareTo(middles[b][axis]));
            Split(corners, middles, order, first, count / 2);
            second = Split(corners, middles, order, first + count / 2, count - count / 2);
        }
        else
        {
            for (int i = first; i < first + count; i++)
            {
                corners.AsSpan(order[i] * 3, 3).CopyTo(_corners.AsSpan(i * 3));
            }
        }
        _nodes[at] = Around(first, count, second);
        return at;
    }

    /// <summary>The box round these triangles, already in the tree's order.</summary>
    private Node Around(int first, int count, int second)
    {
        var node = new Node { Min = new(float.MaxValue), Max = new(float.MinValue), First = first, Count = count, Second = second };
        float all = 0;
        for (int i = first * 3; i < (first + count) * 3; i += 3)
        {
            var (a, b, c) = (_corners[i], _corners[i + 1], _corners[i + 2]);
            node.Min = Vector3.Min(node.Min, Vector3.Min(a, Vector3.Min(b, c)));
            node.Max = Vector3.Max(node.Max, Vector3.Max(a, Vector3.Max(b, c)));
            var facing = Vector3.Cross(b - a, c - a) / 2;
            float surface = facing.Length();
            node.Facing += facing;
            node.Middle += (a + b + c) / 3 * surface;
            all += surface;
        }
        node.Middle = all > 0 ? node.Middle / all : (node.Min + node.Max) / 2;
        for (int i = first * 3; i < (first + count) * 3; i++)
        {
            node.Radius = MathF.Max(node.Radius, Vector3.Distance(_corners[i], node.Middle));
        }
        return node;
    }

    /// <summary>Whether a point is inside the triangles, whichever way round they are.</summary>
    /// <param name="p">The point.</param>
    public bool Inside(Vector3 p) => _nodes.Count > 0 && MathF.Abs(Winding(p)) > 0.5f;

    /// <summary>How much of the view from a point the triangles fill: 1 inside a closed shape, 0 outside it.</summary>
    /// <param name="p">The point.</param>
    public float Winding(Vector3 p)
    {
        Span<int> waiting = stackalloc int[64];
        int left = 0;
        waiting[left++] = 0;
        float sum = 0;
        while (left > 0)
        {
            int at = waiting[--left];
            var node = _nodes[at];
            var to = node.Middle - p;
            float far = to.Length();
            if (far > Far * node.Radius && far > 0)
            {
                sum += Vector3.Dot(node.Facing, to) / (far * far * far);
            }
            else if (node.Second > 0)
            {
                waiting[left++] = at + 1;
                waiting[left++] = node.Second;
            }
            else
            {
                for (int i = node.First * 3; i < (node.First + node.Count) * 3; i += 3)
                {
                    sum += Angle(_corners[i] - p, _corners[i + 1] - p, _corners[i + 2] - p);
                }
            }
        }
        return sum / (4 * MathF.PI);
    }

    /// <summary>The solid angle of a triangle seen from the origin (Van Oosterom and Strackee, 1983).</summary>
    private static float Angle(Vector3 a, Vector3 b, Vector3 c)
    {
        float la = a.Length(), lb = b.Length(), lc = c.Length();
        float over = Vector3.Dot(a, Vector3.Cross(b, c));
        float under = la * lb * lc + Vector3.Dot(a, b) * lc + Vector3.Dot(b, c) * la + Vector3.Dot(c, a) * lb;
        return over == 0 && under == 0 ? 0 : 2 * MathF.Atan2(over, under);
    }

    /// <summary>How far along a ray the first triangle is met; null when none is before <paramref name="most"/>.</summary>
    /// <param name="from">Where the ray starts.</param>
    /// <param name="way">Where it goes, one long.</param>
    /// <param name="most">How far it goes.</param>
    public float? Hit(Vector3 from, Vector3 way, float most)
    {
        if (_nodes.Count == 0)
        {
            return null;
        }
        Span<int> waiting = stackalloc int[64];
        int left = 0;
        waiting[left++] = 0;
        float nearest = most;
        bool hit = false;
        while (left > 0)
        {
            int at = waiting[--left];
            var node = _nodes[at];
            if (!Meets(node, from, way, nearest))
            {
                continue;
            }
            if (node.Second > 0)
            {
                waiting[left++] = at + 1;
                waiting[left++] = node.Second;
                continue;
            }
            for (int i = node.First * 3; i < (node.First + node.Count) * 3; i += 3)
            {
                if (HitOne(from, way, _corners[i], _corners[i + 1], _corners[i + 2]) is { } far && far < nearest)
                {
                    nearest = far;
                    hit = true;
                }
            }
        }
        return hit ? nearest : null;
    }

    /// <summary>Whether a ray meets a box before some distance.</summary>
    private static bool Meets(Node box, Vector3 from, Vector3 way, float most)
    {
        float enter = 0, leave = most;
        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(way[axis]) < 1e-9f)
            {
                if (from[axis] < box.Min[axis] || from[axis] > box.Max[axis])
                {
                    return false;
                }
                continue;
            }
            float a = (box.Min[axis] - from[axis]) / way[axis], b = (box.Max[axis] - from[axis]) / way[axis];
            enter = MathF.Max(enter, MathF.Min(a, b));
            leave = MathF.Min(leave, MathF.Max(a, b));
        }
        return enter <= leave + 1e-4f;
    }

    /// <summary>How far along a ray a triangle is met, from either side; null when it is not (Möller and Trumbore, 1997).</summary>
    private static float? HitOne(Vector3 from, Vector3 way, Vector3 a, Vector3 b, Vector3 c)
    {
        var (ab, ac) = (b - a, c - a);
        var across = Vector3.Cross(way, ac);
        float det = Vector3.Dot(ab, across);
        if (MathF.Abs(det) < 1e-9f)
        {
            return null;
        }
        var to = from - a;
        float u = Vector3.Dot(to, across) / det;
        var q = Vector3.Cross(to, ab);
        float v = Vector3.Dot(way, q) / det, far = Vector3.Dot(ac, q) / det;
        return u >= 0 && v >= 0 && u + v <= 1 && far >= 0 ? far : null;
    }
}
