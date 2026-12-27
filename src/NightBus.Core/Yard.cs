using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The ground of the terminus for somebody on foot: where the kerbs are and what stands in the way. Flat and straight, so
/// places are X metres right of the way of the street and Y metres along it.
/// </summary>
public sealed class Yard
{
    public const float Shoulder = .22f;

    private readonly record struct Block(float X0, float X1, float Y0, float Y1);
    private readonly List<Block> _blocks = [];
    private readonly List<(Vector2 At, float R)> _round = [];
    /// <summary>Walls that run at a slant.</summary>
    private readonly List<(Vector2 A, Vector2 B, float R)> _slants = [];

    public Frame Origin { get; }

    /// <param name="lanes">Those with a bus in them.</param>
    public Yard(StreetLayout l, IEnumerable<int> lanes)
    {
        Origin = l.Path.At(0);
        // The houses along the lanes, with what sticks out of their shopfronts; more of that on the side of the buses.
        const float Left = StreetLayout.TerminusLeft;
        foreach (var b in StreetLayout.Blocks)
        {
            float from = b.Y0 - .30f;
            void Wall(float to) { if (to > from) _blocks.Add(new(b.X0, b.X1 + (b.X1 == Left ? .53f : .30f), from, to)); }
            // There is no wall in front of a shop one can walk into, but one behind it.
            foreach (var s in HomeShop.All.Where(s => b.X1 == Left && s.At > b.Y0 && s.At < b.Y1)) { Wall(s.At - s.Half); _blocks.Add(new(b.X0, Left - s.Deep + .05f, s.At - s.Half, s.At + s.Half)); from = s.At + s.Half; }
            Wall(b.Y1 + .30f);
        }
        _slants.Add((Terminus.BlockWalls[1], Terminus.BlockTip[0], .53f)); _slants.Add((Terminus.BlockTip[0], Terminus.BlockTip[1], .30f));
        // The stairs are cut out of the houses.
        foreach (var m in l.Modules.Where(m => Stairway.Is(m.Module)))
        {
            Vector2 OnGround(Vector3 v) => new(Vector3.Dot(v, Origin.Right), Vector3.Dot(v, Origin.Forward));
            Vector2 at = OnGround(m.Pos - Origin.Pos), into = OnGround(-m.Facing), side = OnGround(Vector3.Cross(Vector3.UnitY, m.Facing));
            if (at.Y > Route.SeafrontTo || at.X > StreetLayout.TerminusLeft + .1f) continue;
            var plan = l.Flats.Find(f => f.Stairs.Pos == m.Pos).Plan;
            _stairs.Add(new(at, into, side, plan));
            void Room(float a0, float a1, float d0, float d1) { Vector2 a = at + side * a0 + into * d0, b = at + side * a1 + into * d1; Cut(new(Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y))); }
            Room(-Stairway.Half, Stairway.Half, -.60f, Stairway.Deep); Room(Stairway.Left, Stairway.Half, Stairway.Turn, Stairway.Deep); Room(Stairway.Left, Stairway.Spine, Stairway.End, Stairway.Deep);
            if (plan == null) continue;
            Room(Flat.Far, Flat.Near, plan.Parapet, Flat.Back); Room(Flat.Near - .01f, Stairway.Left + .01f, Flat.Door - Flat.DoorHalf, Flat.Door + Flat.DoorHalf);
            Block Solid(float a0, float a1, float d0, float d1) { Vector2 a = at + side * a0 + into * d0, b = at + side * a1 + into * d1; return new(Math.Min(a.X, b.X), Math.Max(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)); }
            foreach (var (a0, a1, d0, d1) in plan.Things) _blocks.Add(Solid(a0, a1, d0, d1));
            foreach (var (a, d, r) in plan.Round) _round.Add((at + side * a + into * d, r));
            _homes.Add(new(_stairs[^1], plan));
        }
        foreach (var s in HomeShop.All) Furnish(s);
        Door = new();
        Leaves();
        foreach (var (x, y, halfX, halfY) in StreetLayout.Beds) Around(x, y, halfX, halfY);
        foreach (int i in lanes) Around(Terminus.X(i), Terminus.Stop(i), 1.27f, 6.15f);
        foreach (var (what, x, y, across) in StreetLayout.Waiting)
        {
            var (wide, @long) = what == "bus" ? (1.27f, 6.15f) : (.88f, 2.4f);
            if (across) Around(x, y, @long, wide); else Around(x, y, wide, @long);
        }
        Gather(l, (_, y) => y <= Route.SeafrontTo + 2);
    }

    /// <summary>The platform of an interchange: places are metres right of the lane of the bus, and along it from the middle of the bus in front.</summary>
    public Yard(StreetLayout l, Highway h)
    {
        Origin = l.Path.At(h.Interchange);
        _platform = new(h.DeckLeft(h.Interchange) + .40f, -2.36f, -Highway.PlatformBefore + Highway.WorksBefore + .45f, Highway.PlatformAfter - Highway.WorksAfter - .45f);
        Gather(l, (x, y) => x is > -9 and < -1.5f && y is > -40 and < 32);
    }
    private readonly Block? _platform;

    /// <summary>One of the stairs: the middle of its door, the way in, and along the front.</summary>
    /// <param name="Flat">The flat at the top, if one can go on into it.</param>
    public readonly record struct Stair(Vector2 At, Vector2 Into, Vector2 Side, Flat? Flat = null)
    {
        public Vector2 Place(float aside, float depth) => At + Side * aside + Into * depth;
        public float? Level(Vector2 p)
        {
            var (aside, depth) = Of(p);
            return Stairway.Level(aside, depth) ?? Flat?.Level(aside, depth);
        }
        /// <summary>The other way round: how far aside and how deep a place is.</summary>
        public (float Aside, float Depth) Of(Vector2 p) => (Vector2.Dot(p - At, Side), Vector2.Dot(p - At, Into));
    }
    private readonly List<Stair> _stairs = [];
    public IReadOnlyList<Stair> Stairs => _stairs;

    /// <summary>The flats, each with the stairs that lead to it and its door.</summary>
    public IReadOnlyList<Home> Homes => _homes;
    private readonly List<Home> _homes = [];
    public sealed record Home(Stair Stair, Flat Plan)
    {
        public HingedDoor Door { get; } = new();
        public bool Locked { get; set; } = Plan.Keyed;
        /// <summary>The door from its hinge to its other edge, as it stands now.</summary>
        public (Vector2 Hinge, Vector2 Edge) Leaf
        {
            get
            {
                var (sin, cos) = MathF.SinCos(Flat.Swing * Door.Open); var hinge = Stair.Place(Flat.Near + .02f, Flat.Door + Flat.DoorHalf);
                return (hinge, hinge + (Stair.Into * -cos + Stair.Side * sin) * (Flat.DoorHalf * 2));
            }
        }
        /// <summary>The door of the bathroom, where there is one.</summary>
        public HingedDoor? Bath { get; } = Plan.Keyed ? new() : null;
        public (Vector2 Hinge, Vector2 Edge) BathLeaf
        {
            get
            {
                var (sin, cos) = MathF.SinCos(Flat.BathSwing * Bath!.Open); var hinge = Stair.Place(Flat.BathHinge, Flat.BathDepth);
                return (hinge, hinge + (Stair.Side * -cos - Stair.Into * sin) * (Flat.DoorHalf * 2));
            }
        }
        /// <summary>Every door leaf that is in the way.</summary>
        public IEnumerable<(Vector2 Hinge, Vector2 Edge)> Leaves => Bath == null ? [Leaf] : [Leaf, BathLeaf];
        private bool InBathDoorway(Vector2 p) { var (aside, depth) = Stair.Of(p); return MathF.Abs(aside - Flat.Bath) < Flat.DoorHalf + .1f && MathF.Abs(depth - Flat.BathDepth) < .185f; }
        public bool BesideBath(Vector2 p) => Bath != null && Holds(p) && Vector2.Distance(p, Stair.Place(Flat.Bath, Flat.BathDepth)) < 1.9f;
        public bool TurnBath(Vector2 p)
        {
            if (!BesideBath(p) || Bath!.Opening && InBathDoorway(p)) return false;
            Bath.Turn();
            return true;
        }

        /// <summary>How much of the street the walls keep out: more with every step up the stairs, the last of it on the way through the door.</summary>
        public float Muffled(Vector2 p)
        {
            if (Stair.Level(p) is not { } up) return 0;
            float climbed = Math.Clamp((up - Stairway.Floor) / (Stairway.Top - Stairway.Floor), 0, 1), through = Math.Clamp((-.95f - Stair.Of(p).Aside) / .75f, 0, 1);
            return Holds(p) ? .88f + .12f * through : .88f * climbed + (climbed > .99f ? .12f * through : 0);
        }

        /// <summary>Between this yard, X right, Y up and Z along, and the room's own places: see RoomLife.</summary>
        public Vector3 Into(Vector3 p) { var (aside, depth) = Stair.Of(new(p.X, p.Z)); return new(aside - Flat.Middle, p.Y - Stairway.Top, -depth); }
        public Vector3 OutOf(Vector3 q) { var p = Stair.Place(q.X + Flat.Middle, -q.Z); return new(p.X, q.Y + Stairway.Top, p.Y); }
        public Vector3 Turned(Vector3 way) => new(Vector2.Dot(new(way.X, way.Z), Stair.Side), way.Y, -Vector2.Dot(new(way.X, way.Z), Stair.Into));

        /// <summary>Close enough to the door, on its floor.</summary>
        public bool Beside(Vector2 p) => Stair.Level(p) >= Stairway.Top - .4f && Vector2.Distance(p, Stair.Place(Flat.Near, Flat.Door)) < 1.9f;
        /// <summary>In the flat itself, past its door.</summary>
        public bool Holds(Vector2 p) { var (aside, depth) = Stair.Of(p); return aside < Flat.Near && Stair.Level(p) != null && Stairway.Level(aside, depth) == null; }
        /// <summary>So near that the door cannot shut.</summary>
        private bool InDoorway(Vector2 p) { var (aside, depth) = Stair.Of(p); return aside is > Flat.Near - .15f and < Stairway.Left + .10f && MathF.Abs(depth - Flat.Door) < Flat.DoorHalf + .1f; }
        /// <summary>Opens or shuts it, but never on somebody who stands in the doorway.</summary>
        public bool Turn(Vector2 p)
        {
            if (Locked || !Beside(p) || Door.Opening && InDoorway(p)) return false;
            Door.Turn();
            return true;
        }
        public void Update(float dt, Vector2 p)
        {
            if (Door is { Opening: false, Open: > 0 } && InDoorway(p)) Door.Turn();        // whoever hurries through while it shuts pushes it open again
            Door.Update(dt);
            if (Bath is { Opening: false, Open: > 0 } && InBathDoorway(p)) Bath.Turn();
            Bath?.Update(dt);
        }
    }

    /// <summary>How high somebody on one of the stairs, or in the flat, stands.</summary>
    public float? Climb(Vector2 p)
    {
        foreach (var s in _stairs) if (s.Level(p) is { } up) return up;
        return null;
    }

    /// <summary>Take a piece out of whatever is solid there.</summary>
    private void Cut(Block hole)
    {
        for (int i = _blocks.Count - 1; i >= 0; i--)
        {
            var b = _blocks[i];
            if (hole.X0 >= b.X1 || hole.X1 <= b.X0 || hole.Y0 >= b.Y1 || hole.Y1 <= b.Y0) continue;
            _blocks.RemoveAt(i);
            float y0 = Math.Max(b.Y0, hole.Y0), y1 = Math.Min(b.Y1, hole.Y1);
            foreach (var r in (Block[])[new(b.X0, b.X1, b.Y0, y0), new(b.X0, b.X1, y1, b.Y1), new(b.X0, Math.Max(b.X0, hole.X0), y0, y1), new(Math.Min(b.X1, hole.X1), b.X1, y0, y1)])
                if (r.X1 - r.X0 > .001f && r.Y1 - r.Y0 > .001f) _blocks.Add(r);
        }
    }

    /// <summary>Of the convenience store; null on a platform out on the road.</summary>
    public AutoDoor? Door { get; }

    private void Furnish(HomeShop s)
    {
        void In(float x0, float x1, float z0, float z1) { Vector2 a = s.Place(x0, z0), b = s.Place(x1, z1); _blocks.Add(new(a.X, b.X, a.Y, b.Y)); }
        In(-s.Half - .1f, -s.Half + .04f, -s.Deep, 0); In(s.Half - .04f, s.Half + .1f, -s.Deep, 0);
        var (boxes, round) = s.Things;
        foreach (var (x0, x1, z0, z1) in boxes) In(x0, x1, z0, z1);
        foreach (var (x, z, r) in round) _round.Add((s.Place(x, z), r));
    }

    private static readonly HomeShop Store = HomeShop.Of(ShopKind.Convenience);
    /// <summary>What the two leaves of the door still shut off.</summary>
    private readonly Block[] _leaves = new Block[2];
    private void Leaves()
    {
        float gap = AutoDoor.Slide * Door!.Open, y = Store.At + AutoDoor.Middle, x = StreetLayout.TerminusLeft + AutoDoor.Plane;
        _leaves[0] = new(x - .02f, x + .02f, y - AutoDoor.Half, y - gap);
        _leaves[1] = new(x - .02f, x + .02f, y + gap, y + AutoDoor.Half);
    }

    /// <summary>Time passes, with somebody at p.</summary>
    public void Update(float dt, Vector2 p)
    {
        foreach (var h in _homes) h.Update(dt, p);
        if (Door == null) return;
        Door.Update(dt, new(p.Y - Store.At, p.X - StreetLayout.TerminusLeft));
        Leaves();
    }

    /// <summary>The shop somebody is in.</summary>
    public static HomeShop? Inside(Vector2 p) => At(p);
    private static HomeShop? At(Vector2 p)
    {
        if (p.X < StreetLayout.TerminusLeft + .1f) foreach (var s in HomeShop.All) if (s.Holds(p)) return s;
        return null;
    }
    /// <summary>Inside a shop people turn their shoulders.</summary>
    private float Wide(Vector2 p) => Inside(p) != null || Climb(p) != null || AtStairs(p) ? .17f : Shoulder;
    /// <summary>Between the door posts of some stairs, which stand out from the house: whoever leaves widens only beyond them, or the posts would push.</summary>
    private bool AtStairs(Vector2 p)
    {
        foreach (var s in _stairs) if (Vector2.Dot(p - s.At, s.Into) is > -.64f and <= .1f && MathF.Abs(Vector2.Dot(p - s.At, s.Side)) < Stairway.Half) return true;
        return false;
    }

    private void Around(float x, float y, float halfX, float halfY) => _blocks.Add(new(x - halfX, x + halfX, y - halfY, y + halfY));

    private void Gather(StreetLayout l, Func<float, float, bool> here)
    {
        foreach (var m in l.Modules)
        {
            var d = m.Pos - Origin.Pos;
            float x = Vector3.Dot(d, Origin.Right), y = Vector3.Dot(d, Origin.Forward);
            if (!here(x, y)) continue;
            // Along and out from the module, in this yard's directions.
            Vector2 Local(float along, float outward)
            {
                var w = Vector3.Cross(Vector3.UnitY, m.Facing) * along + m.Facing * outward;
                return new(x + Vector3.Dot(w, Origin.Right), y + Vector3.Dot(w, Origin.Forward));
            }
            void Box(float a0, float a1, float o0, float o1)
            {
                Vector2 p = Local(a0, o0), q = Local(a1, o1);
                _blocks.Add(new(Math.Min(p.X, q.X), Math.Max(p.X, q.X), Math.Min(p.Y, q.Y), Math.Max(p.Y, q.Y)));
            }
            switch (m.Module)
            {
                case "ped" or "ped_umbrella": _round.Add((new(x, y), .24f)); break;
                case "lamp": _round.Add((new(x, y), .12f)); break;
                case "stop_pole": _round.Add((new(x, y), .14f)); break;
                case "queue_rail": Box(-1.5f, 1.5f, -.03f, .03f); break;
                // Along the forecourt they stand at an angle.
                case "kerb_rail": for (float a = -1; a <= 1; a += .2f) _round.Add((Local(a, 0), .05f)); break;
                case "bay_sign": _round.Add((new(x, y), .12f)); break;
                case "way_sign": foreach (float a in (float[])[-1.35f, 1.35f]) _round.Add((Local(a, 0), .07f)); break;
                case "info_board": Box(-1.7f, 1.7f, -.12f, .12f); break;
                case "kiosk": Box(-1.35f, 1.35f, -1.05f, 1.05f); break;
                case "dt_bollard" or "dt_minibus": _round.Add((new(x, y), .08f)); break;
                case "dt_bin" or "dt_postbox" or "dt_hydrant_y" or "dt_plant" or "dt_stool" or "dt_bucket_broom": _round.Add((new(x, y), .24f)); break;
                case "ph_trashbag" or "ph_plastic_crate_02" or "ph_cardboard_box_01" or "ph_metal_trash_can" or "ph_hand_truck" or "ph_plastic_monobloc_chair_01": _round.Add((new(x, y), .27f)); break;
                case "dt_phone": Box(-.48f, .48f, -.45f, .45f); break;
                case "dt_fold_table": Box(-.42f, .42f, -.05f, .14f); break;
                case "ph_utility_box_02": Box(-.46f, .46f, -.22f, .22f); break;
                case "shrine": Box(-.42f, .42f, 0, .52f); break;
                case "dt_taxi_stand" or "street_plate": _round.Add((new(x, y), .06f)); break;
                case "dt_bicycle": Box(-.88f, .88f, -.22f, .22f); break;
                case "dt_timetable": Box(-.28f, .28f, -.10f, .10f); break;
                case "dt_planter": Box(-.72f, .72f, -.30f, .30f); break;
                case "shelter":
                    foreach (float a in (float[])[-2.4f, 0, 2.4f]) _round.Add((Local(a, -.95f), .06f));
                    Box(-2.28f, -1.02f, -1, -.9f);          // lightbox
                    Box(-.9f, 2.3f, -.96f, -.62f);          // bench
                    break;
            }
        }
    }

    private static float Height(Vector2 p) => Inside(p) != null ? StreetLayout.KerbHeight + .02f : Terminus.Raised(p) ? StreetLayout.KerbHeight : 0;
    /// <summary>The ground under somebody.</summary>
    public float Ground(Vector2 p) => _platform != null ? StreetLayout.KerbHeight : Climb(p) ?? Height(p);

    // Between these the houses on the left are blocks to walk round, not the end of the world.
    private const float LanesFrom = 47, LanesTo = 82;
    private const float Edge = Terminus.Front - .8f;
    /// <summary>In front of the taxi stand one may step off the kerb and walk round the taxis, as far as the pavement across the road; not where the buses come out.</summary>
    public const float StandFrom = StreetLayout.TerminusLeft + .75f, StandTo = -5.6f, StandFar = Route.SeafrontTo - 2.8f;

    /// <param name="off">Beyond the edge of the forecourt already.</param>
    private Vector2 Within(Vector2 p, bool off) => _platform is { } a ? Nearest(a, p) : Climb(p) != null ? p : off || p.Y > Edge && p.X is >= StandFrom and <= StandTo
        ? new(Math.Clamp(p.X, StandFrom, StandTo), Math.Clamp(p.Y, StreetLayout.TerminusBack + 2, StandFar))
        : new(Math.Clamp(p.X, p.Y is > LanesFrom and < LanesTo ? -61 : HomeShop.All.Any(s => Math.Abs(p.Y - s.At) < s.Half) ? StreetLayout.TerminusLeft - 6 : StreetLayout.TerminusLeft + .75f, StreetLayout.QuayX - .65f), Math.Clamp(p.Y, StreetLayout.TerminusBack + 2, Edge));

    public bool Free(Vector2 p)
    {
        if (Within(p, p.Y > Edge) != p) return false;
        float wide = Wide(p);
        bool Hit(Block b) => Vector2.DistanceSquared(p, Nearest(b, p)) < (wide - .001f) * (wide - .001f);
        foreach (var b in _blocks) if (Hit(b)) return false;
        if (Door != null) foreach (var b in _leaves) if (Hit(b)) return false;
        foreach (var h in _homes) foreach (var (a, b) in h.Leaves) { if (Vector2.DistanceSquared(p, Nearest(a, b, p)) < (Leafy + wide - .001f) * (Leafy + wide - .001f)) return false; }
        foreach (var (a, b, r) in _slants) if (Vector2.DistanceSquared(p, Nearest(a, b, p)) < (r + wide - .001f) * (r + wide - .001f)) return false;
        foreach (var (at, r) in _round) if (Vector2.DistanceSquared(p, at) < (r + wide - .001f) * (r + wide - .001f)) return false;
        return true;
    }

    /// <summary>Half as thick as the door of a flat.</summary>
    private const float Leafy = .02f;

    private static Vector2 Nearest(Block b, Vector2 p) => new(Math.Clamp(p.X, b.X0, b.X1), Math.Clamp(p.Y, b.Y0, b.Y1));

    private static Vector2 Nearest(Vector2 a, Vector2 b, Vector2 p) => Vector2.Lerp(a, b, Math.Clamp(Vector2.Dot(p - a, b - a) / Vector2.DistanceSquared(a, b), 0, 1));

    /// <summary>Where a step takes somebody who slides along whatever is in the way.</summary>
    public Vector2 Step(Vector2 from, Vector2 step)
    {
        // Never further than a shoulder at once, or thin rails would let people through.
        int n = Math.Max(1, (int)MathF.Ceiling(step.Length() / (Shoulder * .5f)));
        for (int i = 0; i < n; i++)
        {
            var p = Within(from + step / n, from.Y > Edge);
            for (int k = 0; k < 4; k++)
            {
                foreach (var b in _blocks) p = Push(p, Nearest(b, p), Wide(p));
                if (Door != null) foreach (var b in _leaves) p = Push(p, Nearest(b, p), Wide(p));
                foreach (var h in _homes) foreach (var (a, b) in h.Leaves) { p = Push(p, Nearest(a, b, p), Leafy + Wide(p)); }
                foreach (var (a, b, r) in _slants) p = Push(p, Nearest(a, b, p), r + Wide(p));
                foreach (var (at, r) in _round) p = Push(p, at, r + Wide(p));
            }
            if (!Free(p)) break;
            from = p;
        }
        return from;
    }

    private static Vector2 Push(Vector2 p, Vector2 from, float room)
    {
        var d = p - from;
        float l = d.Length();
        return l >= room || l < 1e-5f ? p : from + d * (room / l);
    }
}

/// <summary>Somebody walking about the terminus by themselves. Heading is clockwise from the way the bus will leave.</summary>
public sealed class Stroll(Yard yard, Vector2 at)
{
    public const float Pace = 1.45f, Hurry = 2.7f, Eyes = Walk.LowerEyes;
    private Vector2 _going;
    private float _steps, _amount, _ground = yard.Ground(at);

    public Vector2 At { get; private set; } = at;
    /// <summary>Off the ground, and how fast upwards. Low enough for the lintel of a door.</summary>
    public float Up { get; private set; }
    private float _rising;
    private const float Leap = 2.55f, Fall = 9.81f;
    /// <summary>True if both feet were on the ground.</summary>
    public bool Jump() { if (Up > 0) return false; _rising = Leap; Up = 1e-4f; return true; }
    public int Landings { get; private set; }

    // ---- sitting and lying down: the feet stay where they are, the eyes go there and come back
    private Vector3 _rest; private float _down; private bool _resting;
    public bool Resting => _resting;
    public void Rest(Vector3 eye) => (_rest, _resting) = (eye, true);
    public void Rise() => _resting = false;
    public int Footfalls => (int)MathF.Floor(_steps + .5f);

    /// <param name="ahead">1 forwards, -1 back.</param>
    /// <param name="aside">1 to the right.</param>
    public void Update(float dt, float heading, float ahead, float aside, bool hurry)
    {
        var (sin, cos) = MathF.SinCos(heading);
        var want = new Vector2(sin * ahead + cos * aside, cos * ahead - sin * aside);
        if (want.LengthSquared() > 1) want = Vector2.Normalize(want);
        if (_resting && want != default) Rise();
        _down = Math.Clamp(_down + (_resting ? dt : -dt) / 1.15f, 0, 1);
        if (_down > .25f) want = default;
        _going += (want * (hurry ? Hurry : Pace) - _going) * (1 - MathF.Exp(-dt / .11f));
        yard.Update(dt, At);
        var before = At;
        At = yard.Step(At, _going * dt);
        float moved = Vector2.Distance(before, At), speed = dt > 0 ? moved / dt : 0;
        _steps += moved / (hurry ? .85f : .68f);
        _amount += (Math.Clamp(speed / 1.2f, 0, 1) - _amount) * (1 - MathF.Exp(-dt / .18f));
        _ground += (yard.Ground(At) - _ground) * (1 - MathF.Exp(-dt / .07f));
        if (Up <= 0) return;
        Up += _rising * dt - Fall * dt * dt / 2; _rising -= Fall * dt;
        if (Up <= 0) { Up = 0; Landings++; }
    }

    /// <summary>The eyes, X right, Y up and Z along, with the same bobbing as in the bus.</summary>
    public (Vector3 Eye, float Roll, float Nod) Look(float bobbing, float heading)
    {
        var (sin, cos) = MathF.SinCos(heading);
        var (side, roll, down, nod) = Walk.Bob(_steps, _amount * bobbing, .040f);
        var eye = new Vector3(At.X, _ground + Up + Eyes - (Up > 0 ? 0 : down), At.Y) + new Vector3(cos, 0, -sin) * side;
        if (_down > 0) eye = Vector3.Lerp(eye, _rest, _down * _down * (3 - 2 * _down));
        return (eye, roll, nod);
    }
}
