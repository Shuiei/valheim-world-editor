using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

// The mirror pieces: those a placement adds, and those standing that go with pieces taken away or moved.
public sealed partial class SymmetryTool
{
    /// <summary>The building pieces standing in an area, to look one up by its place.</summary>
    /// <param name="Scene">The area.</param>
    /// <param name="Generation">The session's change count it was read at.</param>
    /// <param name="Pieces">The pieces, each with its index in the area's things.</param>
    /// <param name="Index">The same, by place.</param>
    private sealed record Stand(WorldScene Scene, int Generation, List<Hammer.Placed> Pieces, PieceIndex Index);

    /// <summary>The pieces read last.</summary>
    private Stand? _stand;

    /// <summary>The building pieces standing in an area, read again only after a change.</summary>
    /// <param name="s">The area.</param>
    private Stand Standing(WorldScene s)
    {
        int generation = s.Session?.Generation ?? 0;
        if (_stand is { } kept && ReferenceEquals(kept.Scene, s) && kept.Generation == generation)
        {
            return kept;
        }
        var pieces = new List<Hammer.Placed>();
        lock (s.Things)
        {
            for (int i = 0; i < s.Things.Count; i++)
            {
                if (PieceOf(i, s.Things[i]) is { } piece)
                {
                    pieces.Add(piece);
                }
            }
        }
        return _stand = new Stand(s, generation, pieces, new PieceIndex(pieces));
    }

    /// <summary>A thing of the area as a building piece; null when it is gone or is not one.</summary>
    /// <param name="index">Its index in the area's things.</param>
    /// <param name="t">The thing.</param>
    private static Hammer.Placed? PieceOf(int index, WorldScene.Thing t) =>
        !t.Gone && PieceCatalog.Get(t.Prefab) != null && PrefabCatalog.NameOf(t.Prefab) is { } name
            ? new Hammer.Placed(index, name, t.Position, BlueprintFormats.FromEuler(t.Rotation)) : null;

    /// <summary>The mirror pieces of placements.</summary>
    /// <param name="Placed">Those to put down with them.</param>
    /// <param name="Outside">How many would stand outside the area: they are left out.</param>
    public sealed record Mirrored(List<PlaceTool.Placement> Placed, int Outside)
    {
        /// <summary>No mirror pieces.</summary>
        public static Mirrored None { get; } = new([], 0);
    }

    /// <summary>
    /// The mirror pieces that go with some pieces: none where the same piece stands already, none for a piece on the axis,
    /// each as high as the piece it mirrors.
    /// </summary>
    /// <param name="placements">The pieces put down.</param>
    public Mirrored MirrorsOf(IReadOnlyList<PlaceTool.Placement> placements)
    {
        if (!Now.On || placements.Count == 0 || view.Scene is not { } s)
        {
            return Mirrored.None;
        }
        var pieces = placements.Select((p, i) => new Hammer.Placed(i, p.Name, p.Position, BlueprintFormats.FromEuler(p.Rotation))).ToList();
        var placed = new List<PlaceTool.Placement>();
        int outside = 0;
        foreach (var m in Now.Mirrors(pieces, Standing(s).Index))
        {
            if (!Inside(s, m.Position))
            {
                outside++;
                continue;
            }
            placed.Add(new PlaceTool.Placement(m.Prefab, m.Position, BlueprintFormats.ToEuler(m.Rotation), placements[m.Index].Scale,
                new Vector2(m.Position.X - s.OriginX, m.Position.Z - s.OriginZ)));
        }
        return new Mirrored(placed, outside);
    }

    /// <summary>What the status bar adds once pieces were put down with their mirror pieces.</summary>
    /// <param name="put">The kinds put down.</param>
    /// <param name="mirrored">Their mirror pieces.</param>
    public Said Told(IEnumerable<string> put, Mirrored mirrored)
    {
        if (!Now.On)
        {
            return Said.Empty;
        }
        var said = mirrored.Placed.Count > 0 ? Said.Of("build.msg.mirrorsToo", mirrored.Placed.Count) : Said.Empty;
        if (mirrored.Outside > 0)
        {
            said += Said.Of("build.msg.mirrorOutside", mirrored.Outside);
        }
        // Once per kind, not at each click.
        foreach (string name in put.Distinct().Where(n => !Now.IsTrue(n) && _told.Add(n)))
        {
            said += Said.Of("build.msg.noMirrorImage", PieceCost.PieceName(name));
        }
        return said;
    }

    /// <summary>
    /// The pieces standing as mirrors of some things: of the building pieces among them, those not among them already. The
    /// parts of a linked group (a ship) never go alone, so they are no mirrors.
    /// </summary>
    /// <param name="things">Indices into the area's things.</param>
    public List<Symmetry.Mirror> StandingMirrors(IReadOnlyCollection<int> things)
    {
        if (!Now.On || view.Scene is not { } s)
        {
            return [];
        }
        var given = things.ToHashSet();
        var pieces = Standing(s).Pieces.Where(p => given.Contains(p.Index)).ToList();
        var found = Now.Find(pieces, Standing(s).Index);
        if (found.Count == 0 || s.Session is not { } session)
        {
            return found;
        }
        var parts = session.WithLinked(found.Select(m => m.Piece.Index)).Parts;
        return [.. found.Where(m => !parts.Contains(m.Piece.Index))];
    }

    /// <summary>Where a standing mirror piece goes when the piece it mirrors is moved and turned.</summary>
    /// <param name="symmetry">The symmetry it was found with.</param>
    /// <param name="mirror">The mirror piece.</param>
    /// <param name="before">The piece it mirrors, as it stood.</param>
    /// <param name="position">Where that one goes.</param>
    /// <param name="rotation">How that one is turned there (Euler degrees).</param>
    public static (Vector3 Position, Vector3 Rotation) Followed(Symmetry symmetry, Symmetry.Mirror mirror, WorldScene.Thing before, Vector3 position, Vector3 rotation)
    {
        var stood = new Hammer.Placed(mirror.Of, PrefabCatalog.NameOf(before.Prefab)!, before.Position, BlueprintFormats.FromEuler(before.Rotation));
        var moved = symmetry.Follow(mirror, stood, stood with { Position = position, Rotation = BlueprintFormats.FromEuler(rotation) });
        return (moved.Position, BlueprintFormats.ToEuler(moved.Rotation));
    }
}
