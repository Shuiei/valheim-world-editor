using System.Numerics;

namespace TerrainEditor.Export;

/// <summary>A part of a closed surface being made of fewer triangles (see <see cref="SurfaceSimplifier"/>).</summary>
internal sealed class SurfacePatch
{
    /// <summary>The most sides that may meet at a point.</summary>
    private const int MostSides = 32;

    /// <summary>The least a triangle may still face the way it did, as the cosine of its turn.</summary>
    private const float LeastFacing = 0.5f;

    /// <summary>The least two triangles side by side may face the same way, as the cosine between them: past it, one lies back over the other.</summary>
    private const float LeastBend = -0.5f;

    /// <summary>How thin a triangle may become, as its surface against its longest side's square.</summary>
    private const float LeastShape = 0.004f;

    /// <summary>The sum of the squared distances to planes, as a function of the point (the ten numbers of a quadric).</summary>
    private record struct Planes
    {
        /// <summary>Its numbers.</summary>
        private double _xx, _xy, _xz, _yy, _yz, _zz, _x, _y, _z, _one;

        /// <summary>Adds a plane.</summary>
        /// <param name="n">The way it faces, one long.</param>
        /// <param name="d">What its points give with that, negated.</param>
        public void Add(Vector3 n, double d)
        {
            (_xx, _xy, _xz) = (_xx + (double)n.X * n.X, _xy + (double)n.X * n.Y, _xz + (double)n.X * n.Z);
            (_yy, _yz, _zz) = (_yy + (double)n.Y * n.Y, _yz + (double)n.Y * n.Z, _zz + (double)n.Z * n.Z);
            (_x, _y, _z, _one) = (_x + n.X * d, _y + n.Y * d, _z + n.Z * d, _one + d * d);
        }

        /// <summary>Adds others.</summary>
        public void Add(Planes o)
        {
            (_xx, _xy, _xz, _yy, _yz) = (_xx + o._xx, _xy + o._xy, _xz + o._xz, _yy + o._yy, _yz + o._yz);
            (_zz, _x, _y, _z, _one) = (_zz + o._zz, _x + o._x, _y + o._y, _z + o._z, _one + o._one);
        }

        /// <summary>The sum at a point.</summary>
        public readonly double At(Vector3 p) =>
            p.X * (_xx * p.X + 2 * (_xy * p.Y + _xz * p.Z + _x)) + p.Y * (_yy * p.Y + 2 * (_yz * p.Z + _y)) + p.Z * (_zz * p.Z + 2 * _z) + _one;
    }

    /// <summary>The whole surface's points.</summary>
    private readonly Vector3[] _all;

    /// <summary>Each of this part's points: its index among all, where it is, its planes, whether it must stay, and how often it changed.</summary>
    private readonly int[] _name;

    /// <inheritdoc cref="_name"/>
    private readonly Vector3[] _at;

    /// <inheritdoc cref="_name"/>
    private readonly Planes[] _planes;

    /// <inheritdoc cref="_name"/>
    private readonly bool[] _stays;

    /// <inheritdoc cref="_name"/>
    private readonly int[] _changes;

    /// <summary>The triangles, three points each (the first -1: gone), and those at each point.</summary>
    private readonly int[] _triangles;

    /// <inheritdoc cref="_triangles"/>
    private readonly List<int>[] _around;

    /// <summary>The sides that may be shrunk, with what both their points had changed then, the least moving first.</summary>
    private readonly PriorityQueue<(int A, int B, int ChangesA, int ChangesB), double> _sides = new();

    /// <summary>The points found round one end of a side, and round both.</summary>
    private readonly HashSet<int> _roundA = [], _roundB = [];

    /// <summary>The triangles there would be round a point: each with the points it goes from and to round it, and the way it faces.</summary>
    private readonly List<(int Triangle, int From, int To, Vector3 Faces)> _fan = [];

    /// <summary>Takes a part of a surface.</summary>
    /// <param name="all">The whole surface's points.</param>
    /// <param name="triangles">This part's triangles.</param>
    /// <param name="of">The part each point is in, another number for one in several, which stays; null: all are in this one.</param>
    /// <param name="number">This part.</param>
    public SurfacePatch(Vector3[] all, int[] triangles, int[]? of, int number)
    {
        _all = all;
        _triangles = new int[triangles.Length];
        var names = new Dictionary<int, int>(triangles.Length / 5);
        for (int i = 0; i < triangles.Length; i++)
        {
            if (!names.TryGetValue(triangles[i], out int p))
            {
                names[triangles[i]] = p = names.Count;
            }
            _triangles[i] = p;
        }
        _name = new int[names.Count];
        foreach (var (name, p) in names)
        {
            _name[p] = name;
        }
        _at = Array.ConvertAll(_name, n => all[n]);
        _stays = Array.ConvertAll(_name, n => of != null && of[n] != number);
        _changes = new int[_name.Length];
        _planes = new Planes[_name.Length];
        _around = Array.ConvertAll(_name, _ => new List<int>(6));
        for (int t = 0; t < _triangles.Length; t += 3)
        {
            var n = Facing(_at[_triangles[t]], _at[_triangles[t + 1]], _at[_triangles[t + 2]]);
            double d = -((double)n.X * _at[_triangles[t]].X + (double)n.Y * _at[_triangles[t]].Y + (double)n.Z * _at[_triangles[t]].Z);
            for (int k = t; k < t + 3; k++)
            {
                _around[_triangles[k]].Add(t);
                _planes[_triangles[k]].Add(n, d);
            }
        }
    }

    /// <summary>The way a triangle faces, one long; zero when it has no surface.</summary>
    private static Vector3 Facing(Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - a);
        float size = n.Length();
        return size > 1e-10f ? n / size : Vector3.Zero;
    }

    /// <summary>Shrinks every side that moves the surface no farther than asked, and puts the points where they are now.</summary>
    /// <param name="most">How far it may move.</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>The triangles left.</returns>
    public int[] Shrink(float most, CancellationToken cancel)
    {
        double least = (double)most * most;
        for (int t = 0; t < _triangles.Length; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (_triangles[t + k], _triangles[t + (k + 1) % 3]);
                // Each side is also in the triangle across it, the other way round (not at the part's edge, where it stays).
                if (a < b)
                {
                    Ask(a, b, least);
                }
            }
        }
        int done = 0;
        while (_sides.TryDequeue(out var side, out _))
        {
            if ((++done & 4095) == 0)
            {
                cancel.ThrowIfCancellationRequested();
            }
            if (_changes[side.A] == side.ChangesA && _changes[side.B] == side.ChangesB)
            {
                Shrink(side.A, side.B, least);
            }
        }
        for (int p = 0; p < _name.Length; p++)
        {
            if (!_stays[p])
            {
                _all[_name[p]] = _at[p];
            }
        }
        return [.. Enumerable.Range(0, _triangles.Length).Where(i => _triangles[i / 3 * 3] >= 0).Select(i => _name[_triangles[i]])];
    }

    /// <summary>Puts a side among those to shrink, when that moves the surface little enough.</summary>
    private void Ask(int a, int b, double least)
    {
        if (_stays[a] && _stays[b])
        {
            return;
        }
        double cost = Goal(a, b).Cost;
        if (cost <= least)
        {
            // Of those that move nothing, the shorter first: the triangles stay well shaped.
            _sides.Enqueue((a, b, _changes[a], _changes[b]), cost + 1e-7 * Vector3.DistanceSquared(_at[a], _at[b]));
        }
    }

    /// <summary>Where a side shrinks to: one of its ends or its middle, whichever moves the surface least.</summary>
    private (Vector3 At, double Cost) Goal(int a, int b)
    {
        var planes = _planes[a];
        planes.Add(_planes[b]);
        if (_stays[a] || _stays[b])
        {
            var stays = _at[_stays[a] ? a : b];
            return (stays, planes.At(stays));
        }
        var middle = (_at[a] + _at[b]) / 2;
        double costA = planes.At(_at[a]), costB = planes.At(_at[b]), cost = planes.At(middle);
        if (cost < costA && cost < costB)
        {
            return (middle, cost);
        }
        return costA <= costB ? (_at[a], costA) : (_at[b], costB);
    }

    /// <summary>Shrinks a side to a point, unless the surface would fold over or not stay closed.</summary>
    private void Shrink(int a, int b, double least)
    {
        if (_stays[a])
        {
            (a, b) = (b, a);
        }
        // a goes, b stays there.
        var to = Goal(a, b).At;
        if (!MayJoin(a, b) || Folds(a, b, to) || Folds(b, a, to) || Creases(a, b, to))
        {
            return;
        }
        _at[b] = to;
        _planes[b].Add(_planes[a]);
        foreach (int t in _around[a])
        {
            int k = Array.IndexOf(_triangles, a, t, 3);
            if (Array.IndexOf(_triangles, b, t, 3) < 0)
            {
                _triangles[k] = b;
                _around[b].Add(t);
                continue;
            }
            // Gone with the side: out of the lists of its other two points.
            for (int i = t; i < t + 3; i++)
            {
                if (_triangles[i] != a)
                {
                    _around[_triangles[i]].Remove(t);
                }
            }
            _triangles[t] = -1;
        }
        _around[a].Clear();
        _changes[a]++;
        _changes[b]++;
        Round(b, _roundB);
        foreach (int p in _roundB)
        {
            Ask(b, p, least);
        }
    }

    /// <summary>The points a point has a side to.</summary>
    private void Round(int p, HashSet<int> round)
    {
        round.Clear();
        foreach (int t in _around[p])
        {
            round.Add(_triangles[t]);
            round.Add(_triangles[t + 1]);
            round.Add(_triangles[t + 2]);
        }
        round.Remove(p);
    }

    /// <summary>
    /// Whether the surface stays closed when a side goes: its ends have only the two points across it in common. A point
    /// of several parts can have sides to others that are not seen from here, so there is none to go over.
    /// </summary>
    /// <param name="a">The point that goes, in this part only.</param>
    /// <param name="b">The other.</param>
    private bool MayJoin(int a, int b)
    {
        Round(a, _roundA);
        Round(b, _roundB);
        int both = 0;
        foreach (int p in _roundA)
        {
            bool common = _roundB.Contains(p);
            both += common ? 1 : 0;
            if (!common && p != b && _stays[b] && _stays[p])
            {
                return false;
            }
        }
        int sides = _roundA.Count + _roundB.Count - 4;
        return both == 2 && sides is > 2 and <= MostSides;
    }

    /// <summary>Whether a triangle at a point, other than those of the side, would turn over or lose its surface.</summary>
    /// <param name="p">The point that moves.</param>
    /// <param name="other">The side's other end.</param>
    /// <param name="to">Where it moves to.</param>
    private bool Folds(int p, int other, Vector3 to)
    {
        foreach (int t in _around[p])
        {
            var (a, b, c) = (_triangles[t], _triangles[t + 1], _triangles[t + 2]);
            if (a == other || b == other || c == other)
            {
                continue;
            }
            var was = Facing(_at[a], _at[b], _at[c]);
            var now = Facing(a == p ? to : _at[a], b == p ? to : _at[b], c == p ? to : _at[c]);
            if (now == Vector3.Zero || IsNeedle(a == p ? to : _at[a], b == p ? to : _at[b], c == p ? to : _at[c]) || was != Vector3.Zero && Vector3.Dot(was, now) < LeastFacing)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether two triangles side by side would lie back over one another once a side is a point.</summary>
    /// <param name="a">One of its ends.</param>
    /// <param name="b">The other.</param>
    /// <param name="to">Where both go.</param>
    private bool Creases(int a, int b, Vector3 to)
    {
        // Each triangle left at the point, by the point it goes from and the one it goes to round it.
        _fan.Clear();
        foreach (int t in _around[a].Concat(_around[b]))
        {
            int k = t;
            while (_triangles[k] != a && _triangles[k] != b)
            {
                k++;
            }
            var (x, y) = (_triangles[t + (k - t + 1) % 3], _triangles[t + (k - t + 2) % 3]);
            if (x != a && x != b && y != a && y != b)
            {
                _fan.Add((t, x, y, Facing(to, _at[x], _at[y])));
            }
        }
        foreach (var (t, x, y, faces) in _fan)
        {
            foreach (var (_, from, _, beside) in _fan)
            {
                if (from == y && Vector3.Dot(faces, beside) < LeastBend)
                {
                    return true;
                }
            }
            // And the one past it, which stays as it is.
            foreach (int past in _around[x])
            {
                if (past != t && Array.IndexOf(_triangles, y, past, 3) >= 0
                    && Vector3.Dot(faces, Facing(_at[_triangles[past]], _at[_triangles[past + 1]], _at[_triangles[past + 2]])) < LeastBend)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Whether a triangle is so thin that it would be taken for a line.</summary>
    private static bool IsNeedle(Vector3 a, Vector3 b, Vector3 c)
    {
        float longest = MathF.Max(Vector3.DistanceSquared(a, b), MathF.Max(Vector3.DistanceSquared(b, c), Vector3.DistanceSquared(c, a)));
        return Vector3.Cross(b - a, c - a).Length() < LeastShape * longest;
    }
}
