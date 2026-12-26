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

    public Frame Origin { get; }

    /// <param name="lanes">Those with a bus in them.</param>
    public Yard(StreetLayout l, IEnumerable<int> lanes)
    {
        Origin = l.Path.At(0);
        // The houses along the lanes, with what sticks out of their shopfronts; more of that on the side of the buses.
        const float Left = StreetLayout.TerminusLeft, Shop = StreetLayout.RamenAt;
        foreach (var b in StreetLayout.Blocks)
        {
            Block Wall(float x0, float x1, float y0, float y1) => new(x0, x1 + (b.X1 == Left ? .53f : .30f), y0, y1);
            if (b.X1 != Left || Shop < b.Y0 || Shop > b.Y1) { _blocks.Add(Wall(b.X0, b.X1, b.Y0 - .30f, b.Y1 + .30f)); continue; }
            // The ramen shop has no wall in front of it.
            _blocks.Add(Wall(b.X0, b.X1, b.Y0 - .30f, Shop - 1.5f)); _blocks.Add(Wall(b.X0, b.X1, Shop + 1.5f, b.Y1 + .30f)); _blocks.Add(new(b.X0, Left - 5.95f, Shop - 1.5f, Shop + 1.5f));
        }
        Ramen();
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
        _platform = new(h.DeckLeft(h.Interchange) + .40f, -2.36f, -Highway.PlatformBefore + .7f, Highway.PlatformAfter - .7f);
        Gather(l, (x, y) => x is > -9 and < -1.5f && y is > -40 and < 32);
    }
    private readonly Block? _platform;

    /// <summary>What is in the ramen shop at the terminus, measured in the shop: x along its front, z into it, below 0. See ramen() in build_shops.py.</summary>
    private void Ramen()
    {
        void In(float x0, float x1, float z0, float z1) => _blocks.Add(new(StreetLayout.TerminusLeft + z0, StreetLayout.TerminusLeft + z1, StreetLayout.RamenAt + x0, StreetLayout.RamenAt + x1));
        In(-1.6f, -1.46f, -6, 0); In(1.46f, 1.6f, -6, 0);
        In(-1.6f, -1.38f, -.12f, .05f); In(.12f, 1.6f, -.12f, .05f);        // the frame of the door, and the window beside it
        In(-1.44f, -1.08f, -1.05f, -.50f);                                  // tickets
        In(-.24f, 1.46f, -5.04f, -.72f);                                    // the counter, and the kitchen behind it
        In(.55f, 1.42f, -5.94f, -5.35f); In(-1.36f, -.42f, -5.80f, -5.44f); // fridge, crates
        for (int i = 0; i < 6; i++) _round.Add((new(StreetLayout.TerminusLeft - 1.12f - i * .70f, StreetLayout.RamenAt - .52f), i is 2 or 3 or 5 ? .22f : .16f));      // stools, three of them taken
    }

    /// <summary>Inside a shop people turn their shoulders.</summary>
    public static bool InRamen(Vector2 p) => p.X < StreetLayout.TerminusLeft + .1f && p.X > StreetLayout.TerminusLeft - 6 && Math.Abs(p.Y - StreetLayout.RamenAt) < 1.5f;
    private static float Wide(Vector2 p) => InRamen(p) ? .17f : Shoulder;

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
                case "dt_taxi_stand": _round.Add((new(x, y), .06f)); break;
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

    public static float Height(Vector2 p) => InRamen(p) ? StreetLayout.KerbHeight + .02f : Terminus.Raised(p) ? StreetLayout.KerbHeight : 0;
    /// <summary>The ground under somebody.</summary>
    public float Ground(Vector2 p) => _platform != null ? StreetLayout.KerbHeight : Height(p);

    // Between these the houses on the left are blocks to walk round, not the end of the world.
    private const float LanesFrom = 47, LanesTo = 82;
    private const float Edge = Terminus.Front - .8f;
    /// <summary>In front of the taxi stand one may step off the kerb and walk round the taxis, as far as the pavement across the road; not where the buses come out.</summary>
    public const float StandFrom = StreetLayout.TerminusLeft + .75f, StandTo = -5.6f, StandFar = Route.SeafrontTo - 2.8f;

    /// <param name="off">Beyond the edge of the forecourt already.</param>
    private Vector2 Within(Vector2 p, bool off) => _platform is { } a ? Nearest(a, p) : off || p.Y > Edge && p.X is >= StandFrom and <= StandTo
        ? new(Math.Clamp(p.X, StandFrom, StandTo), Math.Clamp(p.Y, StreetLayout.TerminusBack + 2, StandFar))
        : new(Math.Clamp(p.X, p.Y is > LanesFrom and < LanesTo ? -61 : Math.Abs(p.Y - StreetLayout.RamenAt) < 1.5f ? StreetLayout.TerminusLeft - 6 : StreetLayout.TerminusLeft + .75f, StreetLayout.QuayX - .65f), Math.Clamp(p.Y, StreetLayout.TerminusBack + 2, Edge));

    public bool Free(Vector2 p) => Within(p, p.Y > Edge) == p && !_blocks.Any(b => Vector2.Distance(p, Nearest(b, p)) < Wide(p) - .001f) && !_round.Any(r => Vector2.Distance(p, r.At) < r.R + Wide(p) - .001f);

    private static Vector2 Nearest(Block b, Vector2 p) => new(Math.Clamp(p.X, b.X0, b.X1), Math.Clamp(p.Y, b.Y0, b.Y1));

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
    public int Footfalls => (int)MathF.Floor(_steps + .5f);

    /// <param name="ahead">1 forwards, -1 back.</param>
    /// <param name="aside">1 to the right.</param>
    public void Update(float dt, float heading, float ahead, float aside, bool hurry)
    {
        var (sin, cos) = MathF.SinCos(heading);
        var want = new Vector2(sin * ahead + cos * aside, cos * ahead - sin * aside);
        if (want.LengthSquared() > 1) want = Vector2.Normalize(want);
        _going += (want * (hurry ? Hurry : Pace) - _going) * (1 - MathF.Exp(-dt / .11f));
        var before = At;
        At = yard.Step(At, _going * dt);
        float moved = Vector2.Distance(before, At), speed = dt > 0 ? moved / dt : 0;
        _steps += moved / (hurry ? .85f : .68f);
        _amount += (Math.Clamp(speed / 1.2f, 0, 1) - _amount) * (1 - MathF.Exp(-dt / .18f));
        _ground += (yard.Ground(At) - _ground) * (1 - MathF.Exp(-dt / .07f));
    }

    /// <summary>The eyes, X right, Y up and Z along, with the same bobbing as in the bus.</summary>
    public (Vector3 Eye, float Roll, float Nod) Look(float bobbing, float heading)
    {
        var (sin, cos) = MathF.SinCos(heading);
        var (side, roll, down, nod) = Walk.Bob(_steps, _amount * bobbing, .040f);
        return (new Vector3(At.X, _ground + Eyes - down, At.Y) + new Vector3(cos, 0, -sin) * side, roll, nod);
    }
}
