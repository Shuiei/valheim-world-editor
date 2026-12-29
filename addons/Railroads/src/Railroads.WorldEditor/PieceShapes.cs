using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace Railroads.WorldEditor;

/// <summary>
/// One of the mod's pieces drawn as the mod builds it while the game runs, from its own models (<see cref="ModelLibrary"/>):
/// its body, and for a vehicle its wheels under each axle (the locomotive's big driving wheels too), its couplers
/// standing straight out, the look the train workshop gave it (<see cref="VehicleLook"/>), its cow catcher, sleigh bells
/// and string lights once bought, and the hand cart's pump handle as it leans, for the old station its legs unless it was built
/// without, for the drawbridge its leaves, chains and weights raised or lowered (<see cref="DrawbridgeParts"/>), the
/// fitted track's rails bent along its line (<see cref="FittedTrack"/>), the crossing barrier's arm raised with its red
/// stripes and the crossing lights' 2 lamps unlit, as with no train coming. Each part in the game's material the
/// mod gives it (<see cref="Finish"/>). The levers, rods, gauges, lamps and loads the mod adds to its vehicles are left
/// out.
/// </summary>
/// <param name="piece">The piece.</param>
/// <param name="models">The mod's models.</param>
/// <param name="materials">Whether the editor draws the game's materials (<see cref="RailMesh.FirstWithMaterials"/>).</param>
public sealed class PieceShapes(RailPiece piece, ModelLibrary models, bool materials) : IShapeProvider
{
    private readonly object _gate = new();

    /// <summary>The parts that do not change with the object's data, and the models they were made from.</summary>
    private (RailModel?[] From, RailMesh[] Parts)? _fixed;

    /// <summary>The drawbridge's moving parts, lowered then raised, and the models they were made from.</summary>
    private readonly (RailModel?[] From, RailMesh[] Parts)?[] _bridge = new (RailModel?[], RailMesh[])?[2];

    /// <inheritdoc/>
    public IEnumerable<Shape> ShapesOf(IObjectView obj, IWorldView world) => [.. PartsOf(obj).Select(part => part.ToShape(materials))];

    /// <summary>The object's parts, in its own frame.</summary>
    private List<RailMesh> PartsOf(IObjectView obj)
    {
        // Bent to its values; without a far end, its own model as the game shows it then.
        if (piece.Prefab == RailroadsMod.FittedTrack && FittedTrack.LineOf(obj) is { } line && models.Get(FittedTrack.RailModelName) is { } rail)
        {
            return [.. FittedTrack.Rails(line, rail, obj.Orientation)];
        }
        var parts = new List<RailMesh>(Fixed());
        if (piece.Prefab == RailroadsMod.OldStation && !(obj.TryGetInt(RailroadsMod.Keys.Bare, out int bare) && bare != 0)
            && models.Get(RailroadsMod.StationLegs) is { } legs)
        {
            parts.AddRange(Placed(legs, Vector3.Zero, Quaternion.Identity));
        }
        if (piece.Prefab == RailroadsMod.Handcart && models.Get(RailroadsMod.Beam) is { } beam)
        {
            float lean = obj.TryGetFloat(RailroadsMod.Keys.Beam, out float b) && !float.IsNaN(b) && !float.IsInfinity(b) ? b : 0;
            parts.AddRange(Placed(beam, RailroadsMod.BeamAt, Quaternion.CreateFromAxisAngle(Vector3.UnitX, lean * RailroadsMod.BeamDegrees * (float)Math.PI / 180)));
        }
        if (piece.Prefab == RailroadsMod.Drawbridge)
        {
            parts.AddRange(Bridge(DrawbridgeParts.IsUp(obj)));
        }
        if (piece.Kind == RailKind.Vehicle)
        {
            if (piece.Prefab == RailroadsMod.Locomotive)
            {
                Has(obj, RailroadsMod.Keys.UpgradeCatcher, () => Add(parts, RailroadsMod.Catcher, Vector3.Zero));
                Has(obj, RailroadsMod.Keys.UpgradeBells, () => AddBells(parts));
            }
            Paint(parts, VehicleLook.WoodOf(obj, models.Plates));
            Has(obj, RailroadsMod.Keys.UpgradeLights, () => AddLights(parts));
        }
        return parts;
    }

    /// <summary>Does what an upgrade adds to a vehicle that has it (any tier).</summary>
    private static void Has(IObjectView vehicle, string upgrade, Action add)
    {
        if (vehicle.TryGetInt(upgrade, out int tier) && tier > 0)
        {
            add();
        }
    }

    /// <summary>A vehicle's wood as the workshop made it look.</summary>
    private static void Paint(List<RailMesh> parts, Finish wood)
    {
        if (wood == Finish.Wood)
        {
            return;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Finish == Finish.Wood)
            {
                parts[i] = parts[i] with { Finish = wood };
            }
        }
    }

    /// <summary>A model added at a place, in one finish (null: each part its material's); nothing when the mod's copy lacks it.</summary>
    private void Add(List<RailMesh> parts, string name, Vector3 at, Finish? finish = null)
    {
        if (models.Get(name) is { } model)
        {
            parts.AddRange(Placed(model, at, Quaternion.Identity, finish));
        }
    }

    /// <summary>The locomotive's sleigh bells on their arms, hanging still.</summary>
    private void AddBells(List<RailMesh> parts)
    {
        Add(parts, RailroadsMod.BellArms, Vector3.Zero);
        if (models.Get(RailroadsMod.Bell) is { } bell)
        {
            Finish brass = Finish.Painted(RailroadsMod.BellColour), cord = Finish.Painted(RailroadsMod.CordColour);
            parts.AddRange(from at in RailroadsMod.BellsOn(models.Get(RailroadsMod.BellArms))
                           from part in Placed(bell, at, Quaternion.Identity)
                           select part with { Finish = part.Finish == Finish.Wood ? cord : brass });
        }
    }

    /// <summary>The vehicle's string lights, every bulb in its colour (the hand cart takes none).</summary>
    private void AddLights(List<RailMesh> parts)
    {
        if (piece.Prefab == RailroadsMod.Handcart)
        {
            return;
        }
        string wire = RailroadsMod.StringLights + piece.Model;
        Add(parts, wire, Vector3.Zero, Finish.Painted(RailroadsMod.WireColour));
        for (int i = 0; i < RailroadsMod.BulbColours.Count; i++)
        {
            Add(parts, FormattableString.Invariant($"{wire}_{i}"), Vector3.Zero, Finish.Glowing(RailroadsMod.BulbColours[i]));
        }
    }

    /// <summary>The body and its wheels (or a crossing's arm or lamps), made again only when one of their models was read again.</summary>
    private RailMesh[] Fixed()
    {
        var body = models.Get(piece.Model);
        RailModel? wheels = null, big = null, coupler = null, arm = null, stripes = null, lamp = null;
        if (piece.Kind == RailKind.Vehicle && body?.Axles.Count > 0)
        {
            wheels = models.Get(piece.Prefab == RailroadsMod.Locomotive ? RailroadsMod.SmallAxle : RailroadsMod.Axle);
        }
        if (piece.Prefab == RailroadsMod.Locomotive)
        {
            big = models.Get(RailroadsMod.BigAxle);
        }
        // The models of 0.3.0 on have no coupler but where to build it; before, the body had it.
        if (piece.Kind == RailKind.Vehicle && body?.Boxes.Any(IsCoupler) == true)
        {
            coupler = models.Get(RailroadsMod.Coupler);
        }
        if (piece.Prefab == RailroadsMod.CrossingBarrier)
        {
            arm = models.Get(RailroadsMod.CrossingArm);
            stripes = models.Get(RailroadsMod.CrossingStripes);
        }
        if (piece.Prefab == RailroadsMod.CrossingLights)
        {
            lamp = models.Get(RailroadsMod.CrossingLamp);
        }
        RailModel?[] from = [body, wheels, big, coupler, arm, stripes, lamp];
        lock (_gate)
        {
            if (_fixed is { } made && made.From.SequenceEqual(from))
            {
                return made.Parts;
            }
            var parts = new List<RailMesh>();
            if (body != null)
            {
                parts.AddRange(Placed(body, Vector3.Zero, Quaternion.Identity));
                if (wheels != null)
                {
                    foreach (var axle in body.Axles)
                    {
                        parts.AddRange(Placed(wheels, axle, Quaternion.Identity));
                    }
                }
                if (coupler != null)
                {
                    foreach (var box in body.Boxes.Where(IsCoupler))
                    {
                        // From the box's inner end outwards: forward at the front, turned half round at the back.
                        float end = Math.Sign(box.Center.Z);
                        var at = box.Center - (Vector3.UnitZ * end * RailroadsMod.CouplerBox.Z / 2);
                        parts.AddRange(Placed(coupler, at, end > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Math.PI)));
                    }
                }
            }
            if (big != null)
            {
                parts.AddRange(Placed(big, RailroadsMod.BigAxleOn(body), Quaternion.Identity));
            }
            // The stripes are painted on the arm, in its frame.
            if (arm != null)
            {
                parts.AddRange(Placed(arm, RailroadsMod.ArmAt, RailroadsMod.ArmRaised));
            }
            if (stripes != null)
            {
                parts.AddRange(Placed(stripes, RailroadsMod.ArmAt, RailroadsMod.ArmRaised, Finish.Painted(RailroadsMod.StripesColour)));
            }
            if (lamp != null)
            {
                foreach (var at in RailroadsMod.LampsAt)
                {
                    parts.AddRange(Placed(lamp, at, Quaternion.Identity, Finish.Painted(RailroadsMod.LampColour)));
                }
            }
            _fixed = (from, parts.ToArray());
            return _fixed.Value.Parts;
        }
    }

    /// <summary>A box of a vehicle's model where the mod builds a coupler: one of the coupler's size.</summary>
    private static bool IsCoupler(RailModel.Box box) => (box.Size - RailroadsMod.CouplerBox).LengthSquared() < 1e-4f;

    /// <summary>
    /// The drawbridge's moving parts, made again only when one of their models was read again: one a material,
    /// for the hundreds of links of its chains.
    /// </summary>
    private RailMesh[] Bridge(bool up)
    {
        RailModel?[] from = [.. DrawbridgeParts.Models.Select(models.Get)];
        int i = up ? 1 : 0;
        lock (_gate)
        {
            if (_bridge[i] is { } made && made.From.SequenceEqual(from))
            {
                return made.Parts;
            }
            var byName = DrawbridgeParts.Models.Zip(from, (name, model) => (name, model)).ToDictionary(m => m.name, m => m.model);
            var moving = DrawbridgeParts.Parts(up ? 1 : 0)
                .SelectMany(p => byName[p.Model] is { } model ? Placed(model, p.At, p.Turn) : []);
            _bridge[i] = (from, Merged(moving));
            return _bridge[i]!.Value.Parts;
        }
    }

    /// <summary>Parts of one finish made one.</summary>
    private static RailMesh[] Merged(IEnumerable<RailMesh> parts) =>
    [
        .. parts.GroupBy(p => p.Finish).Select(same =>
        {
            var triangles = new List<int>();
            int corners = 0;
            foreach (var part in same)
            {
                int first = corners;
                triangles.AddRange(part.Triangles.Select(t => t + first));
                corners += part.Corners.Length;
            }
            return new RailMesh([.. same.SelectMany(p => p.Corners)], [.. same.SelectMany(p => p.Normals)], [.. same.SelectMany(p => p.Uvs)], [.. triangles], same.Key);
        }),
    ];

    /// <summary>A model's parts turned and then placed in the piece's frame.</summary>
    /// <param name="model">The model.</param>
    /// <param name="at">Where its origin is in the piece's frame.</param>
    /// <param name="turn">How it is turned about its origin.</param>
    /// <param name="finish">What every part is drawn with, as the mod paints it (null: each its material).</param>
    private static IEnumerable<RailMesh> Placed(RailModel model, Vector3 at, Quaternion turn, Finish? finish = null) =>
        model.Parts.Select(part => new RailMesh(
            [.. part.Positions.Select(p => at + Vector3.Transform(p, turn))],
            [.. part.Normals.Select(n => Vector3.Transform(n, turn))],
            part.Uvs, part.Triangles, finish ?? Finish.Of(part.Slot)));
}
