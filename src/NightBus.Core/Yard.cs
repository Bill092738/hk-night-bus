using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The ground of the terminus for somebody on foot: where the kerbs are and what stands in the way. Flat and straight, so
/// places are X metres right of the departure lane and Y metres along it.
/// </summary>
public sealed class Yard
{
    public const float Shoulder = .22f;
    /// <summary>The bus halts with its middle here; its front door is ahead of that, on the left.</summary>
    public const float BusAt = Route.TerminusStop;
    public static readonly Vector2 Start = new(-2.72f, 65.5f);

    private readonly record struct Block(float X0, float X1, float Y0, float Y1);
    private readonly List<Block> _blocks = [];
    private readonly List<(Vector2 At, float R)> _round = [];

    public Frame Origin { get; }

    public Yard(StreetLayout l)
    {
        Origin = l.Path.At(0);
        void Around(float x, float y, float halfX, float halfY) => _blocks.Add(new(x - halfX, x + halfX, y - halfY, y + halfY));
        Around(0, BusAt, 1.27f, 6.15f);
        foreach (var (what, x, y) in StreetLayout.Waiting) Around(x, y, what == "bus" ? 1.27f : .88f, what == "bus" ? 6.15f : 2.4f);
        foreach (var m in l.Modules)
        {
            var d = m.Pos - Origin.Pos;
            float x = Vector3.Dot(d, Origin.Right), y = Vector3.Dot(d, Origin.Forward);
            if (y > Route.SeafrontTo + 2) continue;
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
                case "shelter":
                    foreach (float a in (float[])[-2.4f, 0, 2.4f]) _round.Add((Local(a, -.95f), .06f));
                    Box(-2.28f, -1.02f, -1, -.9f);          // lightbox
                    Box(-.9f, 2.3f, -.96f, -.62f);          // bench
                    break;
            }
        }
    }

    public static float Height(Vector2 p)
    {
        const float A = StreetLayout.PlatformFrom, B = StreetLayout.PlatformTo, W = StreetLayout.PlatformWidth;
        float edge = -2.25f, second = edge - W - StreetLayout.BayLane;
        bool up = p.Y is > A and < B && (p.X < edge && p.X > edge - W || p.X < second && p.X > second - W) || p.X > StreetLayout.PromenadeFrom || p.Y > Route.SeafrontTo - 2.4f && Math.Abs(p.X) > 3.15f;
        return up ? StreetLayout.KerbHeight : 0;
    }

    private static Vector2 Within(Vector2 p) => new(Math.Clamp(p.X, StreetLayout.TerminusLeft + 1.8f, StreetLayout.QuayX - .65f), Math.Clamp(p.Y, StreetLayout.TerminusBack + 2, StreetLayout.QuayS - 1));

    public bool Free(Vector2 p) => Within(p) == p && !_blocks.Any(b => Vector2.Distance(p, Nearest(b, p)) < Shoulder - .001f) && !_round.Any(r => Vector2.Distance(p, r.At) < r.R + Shoulder - .001f);

    private static Vector2 Nearest(Block b, Vector2 p) => new(Math.Clamp(p.X, b.X0, b.X1), Math.Clamp(p.Y, b.Y0, b.Y1));

    /// <summary>Where a step takes somebody who slides along whatever is in the way.</summary>
    public Vector2 Step(Vector2 from, Vector2 step)
    {
        // Never further than a shoulder at once, or thin rails would let people through.
        int n = Math.Max(1, (int)MathF.Ceiling(step.Length() / (Shoulder * .5f)));
        for (int i = 0; i < n; i++)
        {
            var p = Within(from + step / n);
            for (int k = 0; k < 4; k++)
            {
                foreach (var b in _blocks) p = Push(p, Nearest(b, p), Shoulder);
                foreach (var (at, r) in _round) p = Push(p, at, r + Shoulder);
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
    private float _steps, _amount, _ground = Yard.Height(at);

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
        _ground += (Yard.Height(At) - _ground) * (1 - MathF.Exp(-dt / .07f));
    }

    /// <summary>The eyes, X right, Y up and Z along, with the same bobbing as in the bus.</summary>
    public (Vector3 Eye, float Roll, float Nod) Look(float bobbing, float heading)
    {
        var (sin, cos) = MathF.SinCos(heading);
        var (side, roll, down, nod) = Walk.Bob(_steps, _amount * bobbing, .040f);
        return (new Vector3(At.X, _ground + Eyes - down, At.Y) + new Vector3(cos, 0, -sin) * side, roll, nod);
    }
}
