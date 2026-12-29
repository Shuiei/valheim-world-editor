using System.Numerics;

namespace Railroads.WorldEditor;

/// <summary>
/// Railroads, the mod of stone track, trains and stations (by VladasZ), as the editor knows it: its plugin file, its
/// pieces and the models it builds them from, and the data keys it keeps on them.
/// </summary>
/// <remarks>Followed: Railroads 0.6.5.</remarks>
public static class RailroadsMod
{
    /// <summary>The mod's plugin file, under a BepInEx plugins folder; its models are in <see cref="MeshFolder"/> beside it.</summary>
    public const string DllName = "Railroads.dll";

    /// <summary>The folder beside the plugin holding the mod's model files (<see cref="ModelFile"/>).</summary>
    public const string MeshFolder = "meshes";

    /// <summary>The folder beside the plugin holding the mod's pictures.</summary>
    public const string TextureFolder = "textures";

    /// <summary>The picture of the iron plates a vehicle can be covered with (0.5.7).</summary>
    public const string PlatesPicture = "iron_color.png";

    /// <summary>The prefab of the locomotive.</summary>
    public const string Locomotive = "bf_locomotive";

    /// <summary>The prefab of the hand cart.</summary>
    public const string Handcart = "bf_handcart";

    /// <summary>The prefab of a station sign, a named stop for trains.</summary>
    public const string Sign = "bf_station_sign";

    /// <summary>The prefab of the station of the mod's first versions (off the hammer from 0.2.5, back on it since 0.3.5).</summary>
    public const string OldStation = "bf_station";

    /// <summary>
    /// The prefab of the drawbridge: 16 m of track between 2 stone towers, whose 2 leaves the mod raises for ships
    /// (<see cref="Keys.BridgeUp"/>), drawn from <see cref="DrawbridgeParts"/>.
    /// </summary>
    public const string Drawbridge = "bf_track_drawbridge";

    /// <summary>
    /// The prefab of the fitted track (0.4.0): one piece joining two free track ends that do not line up, its shape in
    /// its values (<see cref="Keys.FitEnd"/>), drawn and laid out by <see cref="WorldEditor.FittedTrack"/>.
    /// </summary>
    public const string FittedTrack = "bf_track_fit";

    /// <summary>
    /// The prefab of the buffer stop (0.4.15): a beam at the end of a line, snapped onto a free track end, with 0.6 m of
    /// track up to its beam, where a train stops with its front against it.
    /// </summary>
    public const string BufferStop = "bf_track_buffer";

    /// <summary>
    /// The prefab of the object the server keeps the count of numbered trains on (<see cref="Keys.TrainCount"/>): one
    /// in a world, at its centre, with nothing to see. No piece: the mod makes it when it first numbers a train.
    /// </summary>
    public const string Register = "bf_rail_world";

    /// <summary>The prefab of the crossing lights (0.4.7): a post with 2 lamps (<see cref="CrossingLamp"/>) and a bell.</summary>
    public const string CrossingLights = "bf_crossing_lights";

    /// <summary>The prefab of the crossing barrier (0.4.7): a post with its arm (<see cref="CrossingArm"/>).</summary>
    public const string CrossingBarrier = "bf_crossing_barrier";

    /// <summary>
    /// The prefab of the train workshop (0.5.0): a shed whose window changes the torches of a locomotive or wagon near it
    /// (<see cref="Keys.Light0"/>); it keeps nothing of its own.
    /// </summary>
    public const string TrainWorkshop = "bf_train_workshop";

    /// <summary>
    /// Every piece the mod adds, with the model it is built from (meshes/&lt;model&gt;.bfm beside the plugin) and what it
    /// is. Retired pieces are no longer on the hammer, but stand in worlds built with older versions.
    /// </summary>
    public static readonly IReadOnlyList<RailPiece> Pieces =
    [
        Track("bf_track_straight", "track_straight"),
        Track("bf_track_straight_1", "track_straight_1"),
        Track("bf_track_straight_4", "track_straight_4"),
        Track("bf_track_straight_8", "track_straight_8"),
        Track("bf_track_straight_16", "track_straight_16"),
        Track("bf_track_straight_32", "track_straight_32"),
        Track("bf_track_curve_r8_22", "track_curve_r8_22"),
        Track("bf_track_curve_r8_45", "track_curve_r8_45"),
        Track("bf_track_curve_r8_90", "track_curve_r8_90"),
        Track("bf_track_curve_r16_22", "track_curve_r16_22"),
        Track("bf_track_curve_r16_45", "track_curve_r16_45"),
        Track("bf_track_curve_r32_22", "track_curve_r32_22"),
        Track("bf_track_s_left", "track_s_left"),
        Track("bf_track_s_right", "track_s_right"),
        Track("bf_track_slope_gentle", "track_slope_gentle"),
        Track("bf_track_slope_steep", "track_slope_steep"),
        Track("bf_track_slope_bottom_gentle", "track_slope_bottom_gentle"),
        Track("bf_track_slope_top_gentle", "track_slope_top_gentle"),
        Track("bf_track_slope_bottom_steep", "track_slope_bottom_steep"),
        Track("bf_track_slope_top_steep", "track_slope_top_steep"),
        Track("bf_track_switch_right", "track_switch_right", retired: true),
        Track("bf_track_switch_left", "track_switch_left", retired: true),
        Track("bf_track_switch_right_8", "track_switch_right_8"),
        Track("bf_track_switch_left_8", "track_switch_left_8"),
        Track("bf_track_crossing", "track_crossing"),
        Track("bf_track_loop", "track_loop"),
        Track("bf_track_junction_t", "track_junction_t"),
        Track("bf_track_junction_x", "track_junction_x"),
        Track(Drawbridge, "track_drawbridge"),
        Track(FittedTrack, "track_fit"),
        Track(BufferStop, "track_buffer"),
        new(OldStation, "station", RailKind.Station),
        new(Sign, "station_sign", RailKind.Station),
        new("bf_train_console", "train_console", RailKind.Station),
        new(Locomotive, "locomotive", RailKind.Vehicle),
        new("bf_wagon", "wagon", RailKind.Vehicle),
        new("bf_wagon_restaurant", "restaurant", RailKind.Vehicle),
        new("bf_wagon_portal", "portal", RailKind.Vehicle),
        new("bf_wagon_flat", "flatbed", RailKind.Vehicle),
        new(Handcart, "handcart", RailKind.Vehicle),
        new("bf_feedback_post", "feedback_post", RailKind.Other, Retired: true),
        new(CrossingLights, "crossing_lights", RailKind.Other),
        new(CrossingBarrier, "crossing_barrier", RailKind.Other),
        new(TrainWorkshop, "train_workshop", RailKind.Other),
    ];

    /// <summary>The old station's legs (unless it keeps <see cref="Keys.Bare"/>), drawn from their own model.</summary>
    public const string StationLegs = "station_legs";

    /// <summary>The wheel set under each of a wagon's or the hand cart's axles (<see cref="RailModel.Axles"/>).</summary>
    public const string Axle = "axle";

    /// <summary>The wheel set under each of the locomotive's own axles.</summary>
    public const string SmallAxle = "axle_small";

    /// <summary>
    /// A vehicle's coupler, at each of its model's boxes of <see cref="CouplerBox"/>'s size: since 0.3.0 the mod builds
    /// it apart from the body (whose model no longer has it), to turn it towards the next vehicle on slopes.
    /// </summary>
    public const string Coupler = "coupler";

    /// <summary>The size of the box the mod builds a coupler at; the coupler reaches from the box's inner end to its outer one.</summary>
    public static readonly Vector3 CouplerBox = new(0.2f, 0.2f, 0.45f);

    /// <summary>The locomotive's big driving wheels, at <see cref="BigAxleOn"/>.</summary>
    public const string BigAxle = "axle_big";

    /// <summary>Where the locomotive's big driving wheels turn, in its frame, up to Railroads 0.6.3.</summary>
    public static readonly Vector3 BigAxleAt = new(0, 1.19f, -1.8f);

    /// <summary>Where the locomotive's big driving wheels turn: since Railroads 0.6.4 its model says.</summary>
    /// <param name="locomotive">The locomotive's model (null: it could not be read).</param>
    public static Vector3 BigAxleOn(RailModel? locomotive) =>
        locomotive != null && locomotive.Places.TryGetValue("big_axle", out var at) ? at : BigAxleAt;

    /// <summary>The hand cart's pump handle, turning about <see cref="BeamAt"/>.</summary>
    public const string Beam = "handcart_beam";

    /// <summary>Where the hand cart's pump handle turns, in its frame.</summary>
    public static readonly Vector3 BeamAt = new(0, 2.27f, 0);

    /// <summary>How far the pump handle leans per unit of <see cref="Keys.Beam"/>, in degrees about its axis.</summary>
    public const float BeamDegrees = 12;

    /// <summary>
    /// The crossing barrier's arm, turning about <see cref="ArmAt"/>: the mod raises it (<see cref="ArmRaised"/>) and
    /// lowers it across the road only while a train comes, which it keeps nowhere.
    /// </summary>
    public const string CrossingArm = "crossing_arm";

    /// <summary>The red stripes on the crossing barrier's arm, turning with it, in <see cref="StripesColour"/>.</summary>
    public const string CrossingStripes = "crossing_stripes";

    /// <summary>One of the crossing lights' 2 lamps, at <see cref="LampsAt"/>, in <see cref="LampColour"/> while unlit.</summary>
    public const string CrossingLamp = "crossing_lamp";

    /// <summary>Where the crossing barrier's arm turns, in its frame.</summary>
    public static readonly Vector3 ArmAt = new(0, 1.45f, 0);

    /// <summary>The crossing barrier's arm raised, as it stands with no train coming: a quarter turn back about x, upright.</summary>
    public static readonly Quaternion ArmRaised = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -(float)Math.PI / 2);

    /// <summary>Where the crossing lights' 2 lamps are, in their frame.</summary>
    public static readonly IReadOnlyList<Vector3> LampsAt = [new(0, 1.9f, -0.55f), new(0, 1.9f, 0.55f)];

    /// <summary>The red the mod paints the stripes of the crossing barrier's arm.</summary>
    public static readonly Vector4 StripesColour = new(0.62f, 0.06f, 0.03f, 1);

    /// <summary>The colour of an unlit lamp of the crossing lights, as the mod paints it.</summary>
    public static readonly Vector4 LampColour = new(0.22f, 0.14f, 0.08f, 1);

    /// <summary>
    /// The cow catcher at a locomotive's front, built on it once <see cref="Keys.UpgradeCatcher"/> is bought (0.5.8),
    /// in the locomotive's frame.
    /// </summary>
    public const string Catcher = "catcher";

    /// <summary>The arms the sleigh bells hang from on a locomotive with <see cref="Keys.UpgradeBells"/> (0.6.0), in its frame.</summary>
    public const string BellArms = "bells";

    /// <summary>One sleigh bell on its cord, at each of <see cref="BellsOn"/>.</summary>
    public const string Bell = "bell";

    /// <summary>Where the sleigh bells hang, in the locomotive's frame, up to Railroads 0.6.3: 4 on each side of its seat.</summary>
    public static readonly IReadOnlyList<Vector3> BellsAt =
        [.. from x in new[] { 1f, -1f } from z in new[] { -2.65f, -2.35f, -2.05f, -1.75f } select new Vector3(x, 2.76f, z)];

    /// <summary>Where the sleigh bells hang, in the locomotive's frame: since Railroads 0.6.4 the model of their arms says.</summary>
    /// <param name="arms">The model of their arms (null: it could not be read).</param>
    public static IReadOnlyList<Vector3> BellsOn(RailModel? arms) => arms?.Row("bell") is { Count: > 0 } named ? named : BellsAt;

    /// <summary>The brass the mod paints a sleigh bell, and the leather of its cord.</summary>
    public static readonly Vector4 BellColour = new(0.72f, 0.53f, 0.2f, 1), CordColour = new(0.22f, 0.12f, 0.06f, 1);

    /// <summary>
    /// The wire of the string lights on a vehicle with <see cref="Keys.UpgradeLights"/> (0.6.0): this then the vehicle's
    /// model; its bulbs, one model a colour (<see cref="BulbColours"/>), have the colour's number after that.
    /// </summary>
    public const string StringLights = "lights_";

    /// <summary>The string lights' wire, as the mod paints it.</summary>
    public static readonly Vector4 WireColour = new(0.04f, 0.06f, 0.04f, 1);

    /// <summary>The colours of the string lights' bulbs: red, amber, green and blue.</summary>
    public static readonly IReadOnlyList<Vector4> BulbColours =
        [new(1, 0.12f, 0.08f, 1), new(1, 0.72f, 0.15f, 1), new(0.15f, 0.9f, 0.25f, 1), new(0.2f, 0.45f, 1, 1)];

    /// <summary>A piece of track: its prefab, its model, and whether it is retired.</summary>
    private static RailPiece Track(string prefab, string model, bool retired = false) => new(prefab, model, RailKind.Track, retired);

    /// <summary>The data keys the mod keeps, as its code names them.</summary>
    public static class Keys
    {
        /// <summary>A track piece's or old station's exact turn (quaternion), which the mod gives it back as the world loads.</summary>
        public const string Turn = "bf_turn";

        /// <summary>A station's name (string).</summary>
        public const string Name = "bf_name";

        /// <summary>A station sign's stop on the track (vec3, world); a locomotive's stop along its route (float).</summary>
        public const string Stop = "bf_stop";

        /// <summary>An old station built without its legs (bool).</summary>
        public const string Bare = "bf_bare";

        /// <summary>The track line a vehicle stands on (bytes, <see cref="TrackLines"/>).</summary>
        public const string Line = "bf_line";

        /// <summary>How far along its line a vehicle stands, in metres (float).</summary>
        public const string At = "bf_at";

        /// <summary>Which way along its line a vehicle faces (int: 1 or -1).</summary>
        public const string Dir = "bf_dir";

        /// <summary>The lines a train's wagons stand on behind it (bytes, <see cref="TrackLines"/>).</summary>
        public const string Trail = "bf_trail";

        /// <summary>The lines a sent train still runs on to its stop (bytes, <see cref="TrackLines"/>).</summary>
        public const string Route = "bf_route";

        /// <summary>The lines past the stop its wagons need (bytes, <see cref="TrackLines"/>).</summary>
        public const string After = "bf_after";

        /// <summary>The legs of a trip after the one under way (bytes, <see cref="TripLegs"/>).</summary>
        public const string Legs = "bf_legs";

        /// <summary>A train sent somewhere and on its way (bool).</summary>
        public const string Moving = "bf_moving";

        /// <summary>The wagons a train pulls, in order (bytes, <see cref="ObjectIds"/>).</summary>
        public const string Wagons = "bf_wagons";

        /// <summary>A wagon's own object id as last seen (bytes, <see cref="ObjectIds"/>): how the mod finds its wagons again.</summary>
        public const string Self = "bf_self";

        /// <summary>
        /// The track lines ahead of a locomotive that the wagons it pushes stand on (bytes, <see cref="TrackLines"/>;
        /// 0.5.10).
        /// </summary>
        public const string Lead = "bf_lead";

        /// <summary>The coal in a locomotive (int).</summary>
        public const string Coal = "bf_coal";

        /// <summary>The metres run on the coal last burnt (float).</summary>
        public const string Odometer = "bf_odo";

        /// <summary>A train's speed, metres a second (float).</summary>
        public const string Speed = "bf_speed";

        /// <summary>The player driving (long).</summary>
        public const string Driver = "bf_driver";

        /// <summary>The station a train is sent to (string).</summary>
        public const string Destination = "bf_dest";

        /// <summary>The switch lever (int).</summary>
        public const string Switch = "bf_switch";

        /// <summary>
        /// The speed or way lever (int): -1 backward, 0 stop, 1 forward; on a locomotive since Railroads 0.6.4, 1 slow, 2
        /// half and 3 full speed forward.
        /// </summary>
        public const string Gear = "bf_gear";

        /// <summary>Which way a sent train runs its leg (int: 1 or -1).</summary>
        public const string Way = "bf_way";

        /// <summary>The trips a train was sent on (int).</summary>
        public const string Trips = "bf_trips";

        /// <summary>The whistle sound a sent train blows (string).</summary>
        public const string Horn = "bf_horn";

        /// <summary>The hand cart's pump handle (float, leaning <see cref="BeamDegrees"/> per unit).</summary>
        public const string Beam = "bf_beam";

        /// <summary>
        /// On the hand cart, the player holding its front handle (long). On a locomotive, the wagons coupled at its front,
        /// which it pushes, the nearest first (bytes, <see cref="ObjectIds"/>; 0.5.10).
        /// </summary>
        public const string Front = "bf_front";

        /// <summary>The player holding the hand cart's back handle (long).</summary>
        public const string Back = "bf_back";

        /// <summary>A flatbed's own deck id (long), which the pieces built on it name.</summary>
        public const string DeckKey = "bf_deck_key";

        /// <summary>The flatbed a piece is built on (long, its <see cref="DeckKey"/>).</summary>
        public const string Deck = "bf_deck";

        /// <summary>A piece's place on its flatbed's deck, in the flatbed's frame (vec3).</summary>
        public const string DeckPos = "bf_deck_pos";

        /// <summary>A piece's turn on its flatbed's deck, in the flatbed's frame (quaternion).</summary>
        public const string DeckRot = "bf_deck_rot";

        /// <summary>The fuel left in a vehicle's first lamp (float; the mod names its lamps' keys by number).</summary>
        public const string Torch0 = "bf_torch0";

        /// <summary>The fuel left in a vehicle's second lamp (float).</summary>
        public const string Torch1 = "bf_torch1";

        /// <summary>When the first lamp's fuel was last counted (long, the game's ticks).</summary>
        public const string Torch0Time = "bf_torch0_time";

        /// <summary>When the second lamp's fuel was last counted (long, the game's ticks).</summary>
        public const string Torch1Time = "bf_torch1_time";

        /// <summary>
        /// What stands at a vehicle's first lamp (int, 0.5.0, changed at the train workshop): 0 a wood torch (also when
        /// the key is missing), 1 none, 2 a wisp torch, which burns no fuel; since 0.5.2 also 3 an iron torch (resin),
        /// 4 a green iron torch (guck), 5 a blue iron torch (greydwarf eyes), 6 a Dvergr lantern (no fuel); since 0.6.0
        /// also 7 a Yule tree.
        /// </summary>
        public const string Light0 = "bf_light0";

        /// <summary>What stands at a vehicle's second lamp (int, as <see cref="Light0"/>).</summary>
        public const string Light1 = "bf_light1";

        /// <summary>
        /// A locomotive's engine upgrade tier (int, 0.5.2, bought at the train workshop): top speed and how fast it speeds
        /// up. Each upgrade key holds 0 none (also when missing) to 3.
        /// </summary>
        public const string UpgradeEngine = "bf_up_engine";

        /// <summary>A locomotive's coal use upgrade tier (int, as <see cref="UpgradeEngine"/>): how little coal it burns.</summary>
        public const string UpgradeCoal = "bf_up_coal";

        /// <summary>A locomotive's coal box upgrade tier (int, as <see cref="UpgradeEngine"/>): how much coal it holds.</summary>
        public const string UpgradeBox = "bf_up_box";

        /// <summary>A locomotive's brakes upgrade tier (int, as <see cref="UpgradeEngine"/>): how hard it brakes.</summary>
        public const string UpgradeBrake = "bf_up_brake";

        /// <summary>A locomotive's wagons upgrade tier (int, as <see cref="UpgradeEngine"/>): how many wagons it pulls.</summary>
        public const string UpgradeWagons = "bf_up_wagons";

        /// <summary>A locomotive's cow catcher tier (int, 0.5.8, as <see cref="UpgradeEngine"/>): how hard it hits what is on the track.</summary>
        public const string UpgradeCatcher = "bf_up_catcher";

        /// <summary>A locomotive's sleigh bells (int, 0.6.0): 0 none (also when missing), 1 bought.</summary>
        public const string UpgradeBells = "bf_up_bells";

        /// <summary>The string lights of a locomotive or a wagon, each its own (int, 0.6.0): 0 none (also when missing), 1 bought.</summary>
        public const string UpgradeLights = "bf_up_lights";

        /// <summary>How a vehicle's string lights blink (int, 0.6.0): 0 steady (also when missing), 1 fade, 2 chase, 3 twinkle.</summary>
        public const string LightsMode = "bf_lights_mode";

        /// <summary>
        /// The paint on a vehicle's wood (int, 0.5.7): 0 none (also when missing), 1 red, 2 blue, 3 yellow, 4 green, 5 black,
        /// 6 white. A mixed colour (<see cref="MixedPaint"/>) takes its place.
        /// </summary>
        public const string Paint = "bf_paint";

        /// <summary>What a vehicle's wood is covered with (int, 0.5.7): 0 plain wood (also when missing), 1 dark wood, 2 iron.</summary>
        public const string WoodLook = "bf_wood";

        /// <summary>The mixed colour on a vehicle's wood (int, 0.6.0): 0 none (also when missing), else a packed colour (<see cref="VehicleLook"/>).</summary>
        public const string MixedPaint = "bf_color";

        /// <summary>A train kept off the map of players not allowed to use it, with the server's TrainOwners setting on (bool, 0.6.0).</summary>
        public const string MapHidden = "bf_map_hidden";

        /// <summary>
        /// The players besides its builder who may use a locomotive when the server's TrainOwners setting is on (string,
        /// 0.5.2): one a line, the player's id then a space and their name.
        /// </summary>
        public const string Allowed = "bf_allowed";

        /// <summary>The name of a locomotive's builder, as its train console and workshop show it (string, 0.5.2).</summary>
        public const string OwnerName = "bf_owner_name";

        /// <summary>
        /// A station sign's own id (long, 0.5.1), random, which the players' favourite stations name. The mod gives one to a
        /// sign without it.
        /// </summary>
        public const string StationId = "bf_sid";

        /// <summary>A wagon's sign (string).</summary>
        public const string Sign = "bf_sign";

        /// <summary>The restaurant wagon's name (string).</summary>
        public const string Cafe = "bf_cafe";

        /// <summary>A train's name, on its locomotive (string; empty or missing: the train is called by its <see cref="TrainNumber"/>).</summary>
        public const string TrainName = "bf_train_name";

        /// <summary>A train's number, on its locomotive (int), which the server gives each train it has not numbered yet.</summary>
        public const string TrainNumber = "bf_train_number";

        /// <summary>The last number the server gave a train (int), on the <see cref="Register"/>.</summary>
        public const string TrainCount = "bf_train_count";

        /// <summary>
        /// What a support pole under track is made of (int): 1 wood, 2 core wood, 3 iron; since 0.5.7 also 4 dark wood, 5
        /// ashwood, 6 stone, 7 black marble.
        /// </summary>
        public const string Leg = "bf_leg";

        /// <summary>Which part of a support a pole is (int).</summary>
        public const string LegPart = "bf_leg_part";

        /// <summary>A support built for free (bool).</summary>
        public const string LegFree = "bf_leg_free";

        /// <summary>A track piece's price is known (bool).</summary>
        public const string Paid = "bf_paid";

        /// <summary>The wood a track piece was paid with (int).</summary>
        public const string PaidWood = "bf_paid_wood";

        /// <summary>The stone a track piece was paid with (int).</summary>
        public const string PaidStone = "bf_paid_stone";

        /// <summary>The core wood a track piece was paid with (int).</summary>
        public const string PaidCoreWood = "bf_corewood";

        /// <summary>
        /// What a piece was paid with, as the game names items ("Wood 4, Stone 2"; "-": nothing), since 0.3.2: what
        /// removing it gives back (string).
        /// </summary>
        public const string PaidItems = "bf_paid_items";

        /// <summary>The chains a piece was paid with (int, since 0.4.6): what removing it gives back.</summary>
        public const string PaidChains = "bf_paid_chains";

        /// <summary>A drawbridge's leaves are up, or swinging up (bool).</summary>
        public const string BridgeUp = "bf_bridge_up";

        /// <summary>A fitted track's far end (vec3), from the piece's place along the world's axes.</summary>
        public const string FitEnd = "bf_fit_end";

        /// <summary>The way a fitted track leaves its first end, the piece's place (vec3, along the world's axes).</summary>
        public const string FitWayA = "bf_fit_way_a";

        /// <summary>The way a fitted track reaches its far end (vec3, along the world's axes).</summary>
        public const string FitWayB = "bf_fit_way_b";

        /// <summary>How far up a drawbridge's leaves were when they last began to swing, 0 down to 1 up (float).</summary>
        public const string BridgeFrom = "bf_bridge_from";

        /// <summary>When a drawbridge's leaves last began to swing (long, the game's ticks): they take 8 s.</summary>
        public const string BridgeSince = "bf_bridge_since";

        /// <summary>The player who sent a train (long), told when a raised drawbridge holds it.</summary>
        public const string SentBy = "bf_sent_by";

        /// <summary>
        /// What a train carries, on its locomotive (float, the game's weight units): its wagons' and flatbeds' items, and
        /// each piece on a flatbed. The server weighs it again every second (Railroads 0.4.1).
        /// </summary>
        public const string Load = "bf_load";

        /// <summary>How fast a sent train burns coal on its trip, set as it is sent (float, 1 for an empty train; Railroads 0.4.1).</summary>
        public const string TripCoal = "bf_trip_coal";

        /// <summary>
        /// The wagons of a train turned to face its back (bytes, <see cref="ObjectIds"/>), on its locomotive: the mod lays
        /// them out turned (Railroads 0.4.4).
        /// </summary>
        public const string Flips = "bf_flips";
    }
}

/// <summary>What a piece of the mod is.</summary>
public enum RailKind
{
    /// <summary>Track: rails a train runs on.</summary>
    Track,

    /// <summary>A station, its sign or a train console.</summary>
    Station,

    /// <summary>A locomotive, a wagon or the hand cart: it runs on the track.</summary>
    Vehicle,

    /// <summary>A piece of the mod of none of those kinds: the crossing lights and barrier, the feedback post.</summary>
    Other,
}

/// <summary>One piece the mod adds.</summary>
/// <param name="Prefab">Its prefab.</param>
/// <param name="Model">The model it is built from (meshes/&lt;model&gt;.bfm beside the plugin).</param>
/// <param name="Kind">What it is.</param>
/// <param name="Retired">No longer on the hammer (still in worlds built with older versions).</param>
public sealed record RailPiece(string Prefab, string Model, RailKind Kind, bool Retired = false);
