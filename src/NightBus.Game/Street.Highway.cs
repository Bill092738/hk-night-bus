using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>The expressway: deck, walls, piers, the streets below it, lamps and signs. All widths come from <see cref="NightBus.Core.Highway"/>.</summary>
public sealed partial class Street
{
    private static readonly Vector3 Cast_ = new(.46f, .45f, .43f), Galvanised = new(.34f, .35f, .36f), DarkSteel = new(.12f, .13f, .13f);
    private static readonly Vector4 Dull = default;

    private void Highway(List<Action<Dictionary<(string, string), List<Vtx>>>> jobs, Highway h, Func<float, Emitter[]> near)
    {
        for (float s = h.From; s < h.To; s += 4)
        {
            float a = s, b = Math.Min(s + 4, h.To);
            jobs.Add(o => { for (float q = a; q < b; q += 2) Deck(o, h, q, Math.Min(q + 2, b), near(q)); if (h.Level) Kerbs(o, h, a, b, near(a)); else Sides(o, h, a, b, near(a)); });
        }
        if (!h.Level) for (float s = h.From; s < h.To; s += 6) { float a = s; jobs.Add(o => Below(o, h, a, Math.Min(a + 6, h.To), near(a))); }
        jobs.Add(o => FootRoad(o, h, true, near(h.From + h.Mouth(true) / 2)));
        jobs.Add(o => FootRoad(o, h, false, near(h.To - h.Mouth(false) / 2)));
        foreach (var l in _l.HighwayLamps) jobs.Add(o => TallLamp(o, l, near(l.S)));
        foreach (var g in _l.Gantries) jobs.Add(o => Frame(o, g, near(g.S)));
        foreach (var p in _l.Panels) jobs.Add(o => Board(o, p, near(p.S)));
        foreach (var (from, to) in _l.Screens) jobs.Add(o => Screen(o, h, from, to, near));
        if (h.Land is { To: > 0 } land)
        {
            for (float s = land.From - NightBus.Core.Highway.Foot; s < land.To + NightBus.Core.Highway.Foot; s += 4) { float a = s; jobs.Add(o => Slopes(o, h, a, a + 4, near(a))); }
            if (h.HasInterchange) jobs.Add(o => Platform(o, h, near));
            foreach (var b in _l.Booths) jobs.Add(o => Booth(o, b.S, b.X, near(b.S)));
            if (_l.Canopy.Count > 0) jobs.Add(o => Canopy(o, h, near(h.TollAt)));
            if (h.HasTunnel)
            {
                for (float s = h.TunnelFrom; s < h.TunnelTo; s += 3) { float a = s; jobs.Add(o => Bores(o, h, a, Math.Min(a + 3, h.TunnelTo), near(a))); }
                jobs.Add(o => Portal(o, h, h.TunnelFrom, -1, near(h.TunnelFrom - 8)));
                jobs.Add(o => Portal(o, h, h.TunnelTo, 1, near(h.TunnelTo + 8)));
            }
        }
        for (float s = h.From + 40; s < h.To - 40; s += 28) { float a = s; if (h.Under(s) > 3.4f) jobs.Add(o => Pier(o, h, a, near(a))); }
    }

    /// <summary>Two metres of the surface, in strips: hard shoulder, the lane of the bus, lanes, reserve, lanes, hard shoulder.</summary>
    private void Deck(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        // On level ground at the foot the whole width is tarmac, drawn by FootRoad.
        s0 = Math.Max(s0, h.From + h.Flat(true)); s1 = Math.Min(s1, h.To - h.Flat(false));
        if (s1 <= s0) return;
        var road = List(o, "Road", "asphalt");
        Frame f0 = _l.Path.At(s0), f1 = _l.Path.At(s1);
        var n = Vector3.Normalize(new Vector3(-f0.Forward.X * f0.Grade, 1, -f0.Forward.Z * f0.Grade));
        float dry = h.InTunnel(s0 + 1) ? .12f : 1;
        void Strip(Func<float, float> left, Func<float, float> right, float lane, int cuts, bool wheels)
        {
            float a0 = left(s0), a1 = left(s1), b0 = right(s0), b1 = right(s1);
            if (b0 - a0 < .01f && b1 - a1 < .01f) return;
            // Where wheels run, the shader wants the distance from the middle of the lane; every lane starts its patches elsewhere.
            float c0 = (a0 + b0) / 2, c1 = (a1 + b1) / 2, v0 = s0 + lane * 41.7f, v1 = s1 + lane * 41.7f;
            var fx = new Vector4(dry, wheels ? 3 : 99, 0, 0);
            for (int i = 0; i < cuts; i++)
            {
                float t0 = i / (float)cuts, t1 = (i + 1f) / cuts;
                float p0 = a0 + (b0 - a0) * t0, q0 = a0 + (b0 - a0) * t1, p1 = a1 + (b1 - a1) * t0, q1 = a1 + (b1 - a1) * t1;
                Quad(road, f0.At(p0, 0), f0.At(q0, 0), f1.At(q1, 0), f1.At(p1, 0), wheels ? new(p0 - c0, v0) : new(p0, v0), wheels ? new(q0 - c0, v0) : new(q0, v0), wheels ? new(q1 - c1, v1) : new(q1, v1), wheels ? new(p1 - c1, v1) : new(p1, v1), n, new(.80f), fx, near);
            }
        }
        const float Half = NightBus.Core.Highway.LaneWidth / 2;
        bool apart = h.ByPlatform(s0) > 0 || h.ByPlatform(s1) > 0;
        Strip(h.DeckLeft, _ => -Half, 5, h.ByPlatform(s0) > .5f ? 3 : 1, false);
        if (apart)
        {
            Strip(_ => -Half, s => Math.Min(Half, h.NearLeft(s)), 0, 2, h.NearLeft(s0) > Half);
            Strip(_ => Half, s => Math.Max(Half, h.NearLeft(s)), 6, 3, false);
        }
        for (int i = 0; i < h.Lanes; i++) { int k = i; Strip(s => h.NearLeft(s) + k * h.Pitch(s), s => h.NearLeft(s) + (k + 1) * h.Pitch(s), i, 2, true); }
        Strip(h.NearRight, h.FarLeft, 7, 2, false);
        for (int i = 0; i < h.Lanes; i++) { int k = i; Strip(s => h.FarLeft(s) + k * h.Pitch(s), s => h.FarLeft(s) + (k + 1) * h.Pitch(s), i + 9, 2, true); }
        Strip(h.FarRight, h.DeckRight, 8, 1, false);
    }

    /// <summary>A bar of any profile along the way of the bus between two places. Points are (across, up), in order round it.</summary>
    private void Extrude(List<Vtx> list, float s0, float s1, Func<float, float> x, ReadOnlySpan<Vector2> profile, Vector3 tint, Emitter[] near, bool closed = false)
    {
        Frame f0 = _l.Path.At(s0), f1 = _l.Path.At(s1);
        float x0 = x(s0), x1 = x(s1), along = 0;
        for (int i = 0; i < (closed ? profile.Length : profile.Length - 1); i++)
        {
            Vector2 a = profile[i], b = profile[(i + 1) % profile.Length], d = b - a;
            float l = d.Length();
            var n = Vector3.Normalize(f0.Right * -d.Y + Vector3.UnitY * d.X);
            Quad(list, f0.At(x0 + a.X, a.Y), f0.At(x0 + b.X, b.Y), f1.At(x1 + b.X, b.Y), f1.At(x1 + a.X, a.Y), new(s0, along), new(s0, along + l), new(s1, along + l), new(s1, along), n, tint, Dull, near);
            along += l;
        }
    }

    /// <summary>Four metres of parapets, of the barrier in the middle, and what holds the deck up at the sides.</summary>
    private void Sides(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        const float P = NightBus.Core.Highway.Parapet;
        s0 = Math.Max(s0, h.From + h.Flat(true)); s1 = Math.Min(s1, h.To - h.Flat(false));
        if (s1 <= s0) return;
        var stone = List(o, "Surface", "concrete");
        var steel = List(o, "Surface", "metal");
        float under = Math.Max(h.Under(s0), h.Under(s1));
        bool raised = under > .5f;
        // Solid walls while the ramp is low, then the edge of a deck with daylight below.
        float skirt = under < 3.4f ? under + .4f : 1.5f;
        if (!h.InTunnel(s0 + 2, 3))
        {
            foreach (int side in (int[])[-1, 1])
            {
                Func<float, float> edge = side < 0 ? h.DeckLeft : h.DeckRight;
                Extrude(stone, s0, s1, edge, side < 0 ? [new(-P, -skirt), new(-P, .86f), new(-.10f, .86f), new(-.10f, .30f), new(0, 0)] : [new(0, 0), new(.10f, .30f), new(.10f, .86f), new(P, .86f), new(P, -skirt)], Cast_, near);
                // A steel rail on top, on short posts.
                float at = side * .21f;
                Extrude(steel, s0, s1, s => edge(s) + at, [new(-.05f, 1.08f), new(-.05f, 1.18f), new(.05f, 1.18f), new(.05f, 1.08f)], Galvanised, near, true);
                for (float q = s0; q < s1; q += 2) { var f = _l.Path.At(q); Box(steel, f.At(edge(q) + at, .97f), f.Right, Vector3.UnitY, f.Forward, new(.035f, .11f, .05f), Galvanised, Dull, near); }
            }
            // The underside, seen from the street.
            if (raised && under >= 3.4f)
                Extrude(stone, s0, s1, _ => 0, [new(h.DeckRight(s0) + P, -1.5f), new(h.DeckRight(s0) - 2, -1.9f), new(h.DeckLeft(s0) + 2, -1.9f), new(h.DeckLeft(s0) - P, -1.5f)], Cast_ * .8f, near);
        }
        if (h.InTunnel(s0 + 2, 1)) return;
        Extrude(stone, s0, s1, h.Middle, [new(-.30f, 0), new(-.24f, .16f), new(-.11f, .34f), new(-.08f, .90f), new(.08f, .90f), new(.11f, .34f), new(.24f, .16f), new(.30f, 0)], Cast_ * 1.05f, near);
    }

    private void Pier(Dictionary<(string, string), List<Vtx>> o, Highway h, float s, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete");
        var f = _l.Path.At(s);
        float l = h.DeckLeft(s), r = h.DeckRight(s), deep = h.Under(s), mid = (l + r) / 2;
        Box(stone, f.At(mid, -2.45f), f.Right, Vector3.UnitY, f.Forward, new((r - l) / 2 - 1.2f, .60f, .9f), Cast_ * .9f, Dull, near);
        foreach (float x in (float[])[mid - (r - l) * .27f, mid + (r - l) * .27f])
        {
            float low = -deep - .2f, high = -3.0f;
            for (float y = low; y < high; y += 2) Box(stone, f.At(x, (y + Math.Min(y + 2, high)) / 2), f.Right, Vector3.UnitY, f.Forward, new(.8f, (Math.Min(y + 2, high) - y) / 2, .7f), Cast_ * .85f, Dull, near);
        }
    }

    /// <summary>The street at the foot of the houses, from wall to wall, partly under the deck.</summary>
    private void Below(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        s0 = Math.Max(s0, h.From + h.Mouth(true)); s1 = Math.Min(s1, h.To - h.Mouth(false));
        if (s1 <= s0) return;
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        Frame f0 = _l.Path.At(s0), f1 = _l.Path.At(s1);
        float d0 = h.Under(s0), d1 = h.Under(s1), k = StreetLayout.KerbHeight;
        if (h.OnLand(s0) >= 1 && h.OnLand(s1) >= 1) return;
        const float Walk = 2.3f;
        void Flat(List<Vtx> list, float a0, float a1, float b0, float b1, float y, int cuts, Vector3 tint, Vector4 fx, float uv)
        {
            for (int i = 0; i < cuts; i++)
            {
                float t0 = i / (float)cuts, t1 = (i + 1f) / cuts, p0 = a0 + (b0 - a0) * t0, q0 = a0 + (b0 - a0) * t1, p1 = a1 + (b1 - a1) * t0, q1 = a1 + (b1 - a1) * t1;
                Quad(list, f0.At(p0, y - d0), f0.At(q0, y - d0), f1.At(q1, y - d1), f1.At(p1, y - d1), new(p0 * uv, s0 * uv), new(q0 * uv, s0 * uv), new(q1 * uv, s1 * uv), new(p1 * uv, s1 * uv), Vector3.UnitY, tint, fx, near);
            }
        }
        float l0 = h.Wall(-1, s0) - .4f, l1 = h.Wall(-1, s1) - .4f, r0 = h.Wall(1, s0) + .4f, r1 = h.Wall(1, s1) + .4f;
        // A finger's breadth under the deck where the two meet.
        Flat(road, l0 + Walk, l1 + Walk, r0 - Walk, r1 - Walk, -.02f, 10, new(.85f), new(1, 99, 0, 0), 1);
        Flat(pave, l0, l1, l0 + Walk, l1 + Walk, k, 1, PaveTint, PaveFx, PaveUv);
        Flat(pave, r0 - Walk, r1 - Walk, r0, r1, k, 1, PaveTint, PaveFx, PaveUv);
        Kerb(pave, f0.At(l0 + Walk, -d0), f1.At(l1 + Walk, -d1), f0.Right, near);
        Kerb(pave, f0.At(r0 - Walk, -d0), f1.At(r1 - Walk, -d1), -f0.Right, near);
    }

    /// <summary>The road that crosses at the foot of a ramp, and the level ground up to where the ramp begins.</summary>
    private void FootRoad(Dictionary<(string, string), List<Vtx>> o, Highway h, bool start, Emitter[] near)
    {
        if (start ? h.RoundFrom : h.RoundTo) { Ring(o, h, start, near); return; }
        const float Apron = NightBus.Core.Highway.Apron, Cross = NightBus.Core.Highway.Cross, Far = 80.4f, R = 3.5f;
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        // Seen from the street the bus is in: z runs from its mouth towards the ramp.
        float mouth = start ? h.From : h.To, way = start ? 1 : -1, k = StreetLayout.KerbHeight;
        var f = _l.Path.At(mouth);
        Vector3 At(float x, float z, float y = 0) => _l.Path.At(mouth + z * way).At(x, y);
        void Tile(List<Vtx> list, float x0, float x1, float z0, float z1, float y, float cell, Vector3 tint, Vector4 fx, float uv)
        {
            int nx = Math.Max(1, (int)MathF.Ceiling((x1 - x0) / cell)), nz = Math.Max(1, (int)MathF.Ceiling((z1 - z0) / cell));
            for (int i = 0; i < nx; i++)
                for (int q = 0; q < nz; q++)
                {
                    float a = x0 + (x1 - x0) * i / nx, b = x0 + (x1 - x0) * (i + 1) / nx, c = z0 + (z1 - z0) * q / nz, d = z0 + (z1 - z0) * (q + 1) / nz;
                    Quad(list, At(a, c, y), At(b, c, y), At(b, d, y), At(a, d, y), new Vector2(c, a) * uv, new Vector2(c, b) * uv, new Vector2(d, b) * uv, new Vector2(d, a) * uv, Vector3.UnitY, tint, fx, near);
                }
        }
        float s = h.From + Cross + 1, left = -h.Wall(-1, s), right = h.Wall(1, s), street = _l.Route.RoadHalf(mouth - way * .1f), wall = StreetLayout.FacadeX(start ? District.OldTown : District.Walled);
        Vector4 wet = new(1, 99, 0, 0);
        const float Mid = Cross / 2;
        Tile(road, -left - .4f, right + .4f, 0, Apron, 0, 1.8f, new(.85f), wet, 1);
        Tile(road, -Far, -left - .4f, Mid - R, Mid + R, 0, 1.8f, new(.85f), wet, 1);
        Tile(road, right + .4f, Far, Mid - R, Mid + R, 0, 1.8f, new(.85f), wet, 1);
        foreach (int side in (int[])[-1, 1])
        {
            float w = side < 0 ? left : right;
            void Walk(float x0, float x1, float z0, float z1) => Tile(pave, Math.Min(x0 * side, x1 * side), Math.Max(x0 * side, x1 * side), z0, z1, k, 1.6f, PaveTint, PaveFx, PaveUv);
            void Edge(float x0, float x1, float z, Vector3 n) { for (float x = x0; x < x1; x += 2) Kerb(pave, At(x * side, z), At(Math.Min(x + 2, x1) * side, z), n, near); }
            // A round corner between the kerb of the street, at x, and that of the crossing road, at z, whose pavement reaches back to z0.
            void Corner(float x, float z0, float z)
            {
                float r = Math.Min(2.4f, Math.Abs(z0 - z)), e = MathF.Sign(z0 - z); const int N = 7;
                Vector2 c = new(x + r, z + e * r), hub = new(x + r, z0);
                for (int i = 0; i < N; i++)
                {
                    Vector2 P(int q) { var (sin, cos) = MathF.SinCos(MathF.PI / 2 * q / N); return c + new Vector2(-cos, -e * sin) * r; }
                    Vector2 a = P(i), b = P(i + 1), m = c - (a + b) / 2;
                    Quad(pave, At(a.X * side, a.Y, k), At(b.X * side, b.Y, k), At(hub.X * side, hub.Y, k), At(hub.X * side, hub.Y, k), a * PaveUv, b * PaveUv, hub * PaveUv, hub * PaveUv, Vector3.UnitY, PaveTint, PaveFx, near);
                    Kerb(pave, At(a.X * side, a.Y), At(b.X * side, b.Y), Vector3.Normalize(f.Right * (-m.X * side) + f.Forward * (way * -m.Y)), near);
                }
                if (Math.Abs(z0 - c.Y) > .02f) { Walk(x, x + r, Math.Min(z0, c.Y), Math.Max(z0, c.Y)); Kerb(pave, At(x * side, z0), At(x * side, c.Y), f.Right * -side, near); }
            }
            var ahead = f.Forward * way;
            // Along the houses at the mouth of the street, and along those beside the ramp.
            Corner(street, 0, Mid - R);
            Walk(street + 2.4f, Far, 0, Mid - R);
            Edge(street + 2.4f, Far, Mid - R, ahead);
            float corner = h.Level ? side < 0 ? -h.DeckLeft(s) : h.DeckRight(s) : w - 1.9f;
            Corner(corner, Cross + .1f, Mid + R);
            Walk(corner + 2.4f, Far, Mid + R, Cross + .1f);
            Edge(corner + 2.4f, Far, Mid + R, -ahead);
        }
    }

    /// <summary>The ground of a roundabout: tarmac from house to house, the stone rim round the bed, four corners of pavement.</summary>
    private void Ring(Dictionary<(string, string), List<Vtx>> o, Highway h, bool start, Emitter[] near)
    {
        var road = List(o, "Road", "asphalt"); var pave = List(o, "Road", "paving"); var stone = List(o, "Surface", "concrete");
        var plan = Roundabout.Of(h, _l.Path, _l.Route, start);
        const float K = StreetLayout.KerbHeight, Far = 82.4f, Half = Roundabout.ArmHalf, Wall = Roundabout.ArmWall + .3f;
        float reach = Roundabout.Reach, flat = reach + NightBus.Core.Highway.Apron - NightBus.Core.Highway.Cross;
        var wet = new Vector4(1, 99, 0, 0); var up = Vector3.UnitY;
        void Flat(List<Vtx> l, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y, Vector3 tint, Vector4 fx, float uv) => Quad(l, plan.At(a.X, a.Y, y), plan.At(b.X, b.Y, y), plan.At(c.X, c.Y, y), plan.At(d.X, d.Y, y), a * uv, b * uv, c * uv, d * uv, up, tint, fx, near);
        void Tile(float x0, float x1, float z0, float z1, float y)
        {
            int nx = Math.Max(1, (int)MathF.Ceiling((x1 - x0) / 1.8f)), nz = Math.Max(1, (int)MathF.Ceiling((z1 - z0) / 1.8f));
            for (int i = 0; i < nx; i++)
                for (int q = 0; q < nz; q++)
                {
                    float a = x0 + (x1 - x0) * i / nx, b = x0 + (x1 - x0) * (i + 1) / nx, c = z0 + (z1 - z0) * q / nz, d = z0 + (z1 - z0) * (q + 1) / nz;
                    Flat(road, new(a, c), new(b, c), new(b, d), new(a, d), y, new(.85f), wet, 1);
                }
        }
        float left = plan.Edge(-1, 1).Kerb - 1, right = plan.Edge(1, 1).Kerb + 1, x0 = Math.Min(-24, left), x1 = Math.Max(24, right);
        // A hand's breadth lower than the ring laid over it, too little to see.
        Tile(x0, x1, -reach, reach, -.015f); Tile(-Far, x0, -Half - .1f, Half + .1f, -.015f); Tile(x1, Far, -Half - .1f, Half + .1f, -.015f);
        Tile(plan.Edge(-1, 1).Wall - .4f, plan.Edge(1, 1).Wall + .4f, reach, flat, 0);
        // Round the bed the wheels have left their tracks too.
        const int N = 84; float[] rings = [Roundabout.Rim, 10.4f, 11.5f, 12.5f, 13.5f, 14.6f, 15.6f];
        static Vector2 Polar(float r, int i) { var (sin, cos) = MathF.SinCos(i * MathF.Tau / N); return new Vector2(cos, sin) * r; }
        Vector3 W(Vector2 p, float y = 0) => plan.At(p.X, p.Y, y);
        for (int i = 0; i < N; i++)
        {
            float v0 = i * Roundabout.Way * MathF.Tau / N, v1 = (i + 1) * Roundabout.Way * MathF.Tau / N;
            for (int q = 1; q < rings.Length; q++)
            {
                float a = rings[q - 1], b = rings[q];
                Quad(road, W(Polar(a, i)), W(Polar(b, i)), W(Polar(b, i + 1)), W(Polar(a, i + 1)), new(a - Roundabout.Way, v0), new(b - Roundabout.Way, v0), new(b - Roundabout.Way, v1), new(a - Roundabout.Way, v1), up, new(.85f), new(1, 3, 0, 0), near);
            }
            // Setts, a little higher towards the bed, in a chequer of two greys.
            Vector2 p = Polar(Roundabout.Rim, i), p1 = Polar(Roundabout.Rim, i + 1), m = Polar(Roundabout.Island - .1f, i), m1 = Polar(Roundabout.Island - .1f, i + 1);
            var tint = i % 2 == 0 ? new Vector3(.62f, .60f, .56f) : new Vector3(.30f, .29f, .28f);
            Quad(stone, W(p, .035f), W(p1, .035f), W(m1, .09f), W(m, .09f), new(v0, 0), new(v1, 0), new(v1, 1), new(v0, 1), up, tint, Dull, near);
            var n = plan.Dir(p.X, p.Y) / Roundabout.Rim;
            Quad(stone, W(p), W(p1), W(p1, .035f), W(p, .035f), new(v0, 0), new(v1, 0), new(v1, .05f), new(v0, .05f), n, tint, Dull, near);
        }
        foreach (int side in (int[])[-1, 1])
            foreach (int away in (int[])[-1, 1])
            {
                var kerb = plan.Kerb(side, away); var wall = plan.Walls(side, away);
                // A little into the houses, so that no gap shows at their foot.
                wall = [wall[0] + new Vector2(side * .4f, 0), new(wall[1].X + side * .15f, wall[1].Y + away * .3f), new(wall[2].X + side * .3f, away * Wall)];
                Vector2 On(Vector2[] line, float t)
                {
                    float all = 0; for (int i = 1; i < line.Length; i++) all += Vector2.Distance(line[i - 1], line[i]);
                    float at = t * all;
                    for (int i = 1; i < line.Length; i++) { float l = Vector2.Distance(line[i - 1], line[i]); if (at <= l || i == line.Length - 1) return Vector2.Lerp(line[i - 1], line[i], Math.Clamp(at / Math.Max(l, 1e-4f), 0, 1)); at -= l; }
                    return line[^1];
                }
                // Both lines are cut at each other's corners, or the pavement would reach over the kerb.
                float Length(Vector2[] line, int to) { float all = 0; for (int i = 1; i <= to; i++) all += Vector2.Distance(line[i - 1], line[i]); return all; }
                var cuts = new SortedSet<float> { 0, 1 };
                foreach (var line in (Vector2[][])[kerb, wall]) for (int i = 1; i < line.Length - 1; i++) cuts.Add(MathF.Round(Length(line, i) / Length(line, line.Length - 1), 4));
                var ts = cuts.ToArray();
                for (int i = 1; i < ts.Length; i++)
                {
                    Vector2 a0 = On(kerb, ts[i - 1]), a1 = On(kerb, ts[i]), b0 = On(wall, ts[i - 1]), b1 = On(wall, ts[i]);
                    const int Cuts = 5;
                    for (int q = 0; q < Cuts; q++) Flat(pave, Vector2.Lerp(a0, b0, q / (float)Cuts), Vector2.Lerp(a1, b1, q / (float)Cuts), Vector2.Lerp(a1, b1, (q + 1f) / Cuts), Vector2.Lerp(a0, b0, (q + 1f) / Cuts), K, PaveTint, PaveFx, PaveUv);
                }
                for (int i = 1; i < kerb.Length; i++)
                {
                    Vector2 d = kerb[i] - kerb[i - 1]; if (d.LengthSquared() < 1e-6f) continue;
                    d = Vector2.Normalize(d); var n = side * away > 0 ? new Vector2(d.Y, -d.X) : new Vector2(-d.Y, d.X);
                    int parts = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(kerb[i], kerb[i - 1]) / 2));
                    for (int q = 0; q < parts; q++) Kerb(pave, W(Vector2.Lerp(kerb[i - 1], kerb[i], q / (float)parts)), W(Vector2.Lerp(kerb[i - 1], kerb[i], (q + 1f) / parts)), plan.Dir(n.X, n.Y), near);
                }
                // Along the side road.
                for (float x = Math.Abs(kerb[^1].X); x < Far; x += 1.6f)
                {
                    float e = Math.Min(x + 1.6f, Far); Vector2 a = new(side * x, away * Half), b = new(side * e, away * Half), c = new(side * e, away * Wall), d = new(side * x, away * Wall), m = (a + d) / 2, m1 = (b + c) / 2;
                    Flat(pave, a, b, m1, m, K, PaveTint, PaveFx, PaveUv); Flat(pave, m, m1, c, d, K, PaveTint, PaveFx, PaveUv);
                    Kerb(pave, W(a), W(b), plan.Dir(0, -away), near);
                }
            }
    }

    /// <summary>Two lanterns on one tall post in the middle of the reserve.</summary>
    private void TallLamp(Dictionary<(string, string), List<Vtx>> o, HighwayLamp l, Emitter[] near)
    {
        var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(l.S);
        const float H = StreetLayout.LampHeight;
        for (float y = .8f; y < H; y += 2.425f) Box(steel, f.At(l.X, y + 1.2125f), f.Right, Vector3.UnitY, f.Forward, new(.095f - y * .004f, 1.2125f, .095f - y * .004f), Galvanised, Dull, near);
        foreach (int side in (int[])[-1, 1])
        {
            Vector3 a = f.At(l.X, H - .35f), b = f.At(l.X + side * 2.0f, H), d = Vector3.Normalize(b - a);
            Box(steel, (a + b) / 2, d, Vector3.Cross(f.Forward, d), f.Forward, new(Vector3.Distance(a, b) / 2, .045f, .045f), Galvanised, Dull, near);
            Box(steel, f.At(l.X + side * 2.55f, H + .03f), f.Right, Vector3.UnitY, f.Forward, new(.62f, .075f, .16f), Galvanised, Dull, near);
            Box(steel, f.At(l.X + side * 2.6f, H - .065f), f.Right, Vector3.UnitY, f.Forward, new(.42f, .02f, .12f), Vector3.One, new(7, 0, 0, 1), near);
        }
    }

    /// <summary>A frame of square steel over one carriageway: two posts and a lattice beam.</summary>
    private void Frame(Dictionary<(string, string), List<Vtx>> o, Gantry g, Emitter[] near)
    {
        var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(g.S);
        const float Low = StreetLayout.GantryClear + .35f, High = StreetLayout.GantryClear + 1.65f, Back = .45f;
        foreach (float x in (float[])[g.X0, g.X1]) Box(steel, f.At(x, High / 2, Back), f.Right, Vector3.UnitY, f.Forward, new(.15f, High / 2, .15f), Galvanised, Dull, near);
        float w = g.X1 - g.X0, mid = (g.X0 + g.X1) / 2;
        foreach (float y in (float[])[Low, High]) Box(steel, f.At(mid, y, Back), f.Right, Vector3.UnitY, f.Forward, new(w / 2, .075f, .075f), Galvanised, Dull, near);
        int n = (int)MathF.Round(w / 1.3f);
        for (int i = 0; i < n; i++)
        {
            Vector3 a = f.At(g.X0 + w * i / n, i % 2 == 0 ? Low : High, Back), b = f.At(g.X0 + w * (i + 1) / n, i % 2 == 0 ? High : Low, Back), d = Vector3.Normalize(b - a);
            Box(steel, (a + b) / 2, d, Vector3.Cross(f.Forward, d), f.Forward, new(Vector3.Distance(a, b) / 2, .035f, .035f), Galvanised, Dull, near);
        }
    }

    /// <summary>A sign with its back of grey steel. Lit by its own lamps, so that it can be read from far away.</summary>
    private void Board(Dictionary<(string, string), List<Vtx>> o, Panel p, Emitter[] near)
    {
        var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(p.S);
        bool post = p.Kind is PanelKind.Start or PanelKind.End or PanelKind.Count1 or PanelKind.Count2 or PanelKind.Count3, lamp = p.Kind == PanelKind.Open;
        Vector3 c = f.At(p.X, p.Y + p.H / 2, .20f), half = f.Right * (p.W / 2), up = Vector3.UnitY * (p.H / 2);
        if (post) Box(steel, f.At(p.X, p.Y / 2 + .3f, .30f), f.Right, Vector3.UnitY, f.Forward, new(.045f, p.Y / 2 + .3f, .045f), Galvanised, Dull, near);
        Box(steel, c, f.Right, Vector3.UnitY, f.Forward, new(p.W / 2, p.H / 2, .035f), DarkSteel * 2, Dull, near);
        if (p.Kind == PanelKind.Back) return;
        int cell = RouteSigns.PanelCells(_l).IndexOf(p.Face);
        const int Across = RouteSigns.PanelColumns, Down = RouteSigns.PanelRows;
        float u0 = cell % Across / (float)Across, v0 = cell / Across / (float)Down, u1 = u0 + 1f / Across, v1 = v0 + 1f / Down;
        // Upright signs use the middle of their cell.
        if (p.W < p.H) { float cut = (1 - p.W / p.H * RouteSigns.PanelHigh / RouteSigns.PanelWide) / 2 / Across; u0 += cut; u1 -= cut; }
        var face = c - f.Forward * .06f;
        Quad(List(o, "Sign", "panels"), face - half - up, face + half - up, face + half + up, face - half + up, new(u0, v1), new(u1, v1), new(u1, v0), new(u0, v0), -f.Forward, Vector3.One, new(lamp ? 3.4f : p.Kind == PanelKind.Tunnel ? .8f : post ? .16f : .5f, 0, 0, lamp ? 0 : 1), near);
    }

    /// <summary>Glass against the noise, on steel posts, where bedroom windows are near.</summary>
    private void Screen(Dictionary<(string, string), List<Vtx>> o, Highway h, float from, float to, Func<float, Emitter[]> near)
    {
        for (float s = from; s < to; s += 4)
        {
            var lights = near(s);
            Extrude(List(o, "Pane", "plaster"), s, s + 4, h.DeckLeft, [new(-.20f, 1.24f), new(-.20f, 3.7f)], Vector3.One, lights);
            var steel = List(o, "Surface", "metal");
            Extrude(steel, s, s + 4, h.DeckLeft, [new(-.24f, 3.7f), new(-.24f, 3.78f), new(-.16f, 3.78f), new(-.16f, 3.7f)], new(.10f, .22f, .16f), lights, true);
            for (float q = s; q < s + 4; q += 2) { var f = _l.Path.At(q); Box(steel, f.At(h.DeckLeft(q) - .20f, 2.4f), f.Right, Vector3.UnitY, f.Forward, new(.05f, 1.36f, .05f), new(.10f, .22f, .16f), Dull, lights); }
        }
    }

    private static readonly Vector3 Sprayed = new(.27f, .27f, .25f), Tiled = new(.72f, .74f, .66f), Glow = new(.92f, 1, .86f);

    /// <summary>A flat piece between four corners, cut into cells so that the light has corners to sit on. a to b runs along the way.</summary>
    private void Sheet(List<Vtx> list, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cuts, Vector3 n, Vector3 tint, Vector4 fx, float s, Emitter[] near)
    {
        float along = Vector3.Distance(a, b), up = Vector3.Distance(a, d);
        for (int i = 0; i < cuts; i++)
        {
            float t0 = i / (float)cuts, t1 = (i + 1f) / cuts;
            Quad(list, Vector3.Lerp(a, d, t0), Vector3.Lerp(b, c, t0), Vector3.Lerp(b, c, t1), Vector3.Lerp(a, d, t1), new(s, up * t0), new(s + along, up * t0), new(s + along, up * t1), new(s, up * t1), n, tint, fx, near);
        }
    }

    /// <summary>Cut slopes on both sides, sprayed with concrete, with a ditch at the foot and a step half way up; dark ground above.</summary>
    private void Slopes(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        if (h.InTunnel((s0 + s1) / 2)) return;
        var stone = List(o, "Surface", "concrete");
        Frame f0 = _l.Path.At(s0), f1 = _l.Path.At(s1);
        foreach (int side in (int[])[-1, 1])
        {
            float x0 = StreetLayout.SlopeFoot(h, side, s0), x1 = StreetLayout.SlopeFoot(h, side, s1), u0 = h.Rise(s0), u1 = h.Rise(s1), d0 = h.Under(s0) + .1f, d1 = h.Under(s1) + .1f;
            if (u0 < .05f && u1 < .05f) continue;
            const float Run = StreetLayout.SlopeRun, Step = 1.1f;
            Vector3 P(Frame f, float x, float d, float up, bool past) => f.At(x + side * (up * Run + (past ? Step : 0)), up - d);
            var n = Vector3.Normalize(f0.Right * -side + Vector3.UnitY * Run);
            float half0 = u0 * .55f, half1 = u1 * .55f;
            // From below the road, so that no gap opens where the ground still climbs.
            Sheet(stone, P(f0, x0, d0, 0, false), P(f1, x1, d1, 0, false), P(f1, x1, d1, half1, false), P(f0, x0, d0, half0, false), 3, n, Sprayed, Dull, s0, near);
            Quad(stone, P(f0, x0, d0, half0, false), P(f1, x1, d1, half1, false), P(f1, x1, d1, half1, true), P(f0, x0, d0, half0, true), new(s0, 0), new(s1, 0), new(s1, Step), new(s0, Step), Vector3.UnitY, Sprayed * 1.3f, Dull, near);
            Sheet(stone, P(f0, x0, d0, half0, true), P(f1, x1, d1, half1, true), P(f1, x1, d1, u1, true), P(f0, x0, d0, u0, true), 2, n, Sprayed, Dull, s0, near);
            Vector3 a = P(f0, x0, d0, u0, true), b = P(f1, x1, d1, u1, true);
            Quad(stone, a, b, b + f1.Right * (side * 16) + Vector3.UnitY * 3, a + f0.Right * (side * 16) + Vector3.UnitY * 3, new(s0, 0), new(s1, 0), new(s1, 16), new(s0, 16), Vector3.UnitY, new(.05f, .06f, .035f), Dull, near);
        }
    }

    /// <summary>The raised platform on the left of the bus and the island on its right.</summary>
    private void Platform(Dictionary<(string, string), List<Vtx>> o, Highway h, Func<float, Emitter[]> near)
    {
        var pave = List(o, "Road", "paving");
        const float K = StreetLayout.KerbHeight, Edge = 2.25f;
        float at = h.Interchange;
        void Raised(float s0, float s1, Func<float, float> left, Func<float, float> right, bool leftKerb)
        {
            for (float s = s0; s < s1; s += 2)
            {
                float e = Math.Min(s + 2, s1);
                Frame a = _l.Path.At(s), b = _l.Path.At(e);
                var lights = near(s);
                float l0 = left(s), l1 = left(e), r0 = right(s), r1 = right(e);
                int cuts = Math.Max(1, (int)MathF.Ceiling((r0 - l0) / 1.7f));
                for (int i = 0; i < cuts; i++)
                {
                    float t0 = i / (float)cuts, t1 = (i + 1f) / cuts, p0 = l0 + (r0 - l0) * t0, q0 = l0 + (r0 - l0) * t1, p1 = l1 + (r1 - l1) * t0, q1 = l1 + (r1 - l1) * t1;
                    Quad(pave, a.At(p0, K), a.At(q0, K), b.At(q1, K), b.At(p1, K), new Vector2(p0, s) * PaveUv, new Vector2(q0, s) * PaveUv, new Vector2(q1, e) * PaveUv, new Vector2(p1, e) * PaveUv, Vector3.UnitY, PaveTint, PaveFx, lights);
                }
                Kerb(pave, a.At(r0, 0), b.At(r1, 0), a.Right, lights);
                if (leftKerb) Kerb(pave, a.At(l0, 0), b.At(l1, 0), -a.Right, lights);
            }
            foreach (var (s, way) in ((float, int)[])[(s0, -1), (s1, 1)]) { var f = _l.Path.At(s); Kerb(pave, f.At(left(s), 0), f.At(right(s), 0), f.Forward * way, near(s)); }
        }
        Raised(at - NightBus.Core.Highway.PlatformBefore, at + NightBus.Core.Highway.PlatformAfter, h.DeckLeft, _ => -Edge, false);
        Raised(at - NightBus.Core.Highway.PlatformBefore - 4, at + NightBus.Core.Highway.PlatformAfter + 4, _ => NightBus.Core.Highway.IslandFrom, s => h.NearLeft(s) - .9f, true);
    }

    /// <summary>An island with a booth: a lit cabin, and a yellow and black bollard at its nose.</summary>
    private void Booth(Dictionary<(string, string), List<Vtx>> o, float s, float x, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete"); var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(s);
        void Part(List<Vtx> l, float cx, float y0, float y1, float z, float hx, float hz, Vector3 tint, Vector4 fx) => Box(l, f.At(x + cx, (y0 + y1) / 2, z), f.Right, Vector3.UnitY, f.Forward, new(hx, (y1 - y0) / 2, hz), tint, fx, near);
        Part(stone, 0, -.05f, .20f, 0, .95f, 7.5f, Cast_ * 1.1f, Dull);
        Part(steel, 0, .20f, 1.05f, 0, .62f, 1.25f, new(.30f, .06f, .05f), Dull);
        Part(steel, 0, 1.06f, 2.05f, 0, .58f, 1.21f, new(.60f, .70f, .56f), new(.30f, 0, 0, 0));
        foreach (float z in (float[])[-1.22f, 0, 1.22f]) foreach (int e in (int[])[-1, 1]) Part(steel, e * .60f, 1.05f, 2.06f, z, .035f, .035f, DarkSteel, Dull);
        Part(steel, 0, 2.06f, 2.30f, 0, .72f, 1.36f, new(.50f, .50f, .47f), Dull);
        foreach (int e in (int[])[-1, 1])
        {
            for (int k = 0; k < 5; k++) Part(steel, 0, .20f + k * .17f, .20f + (k + 1) * .17f, e * 6.6f, .16f, .16f, k % 2 == 0 ? new(.62f, .42f, .03f) : new(.03f, .03f, .03f), Dull);
            Part(steel, 0, .20f, StreetLayout.CanopyLow, e * 3.6f, .14f, .14f, Galvanised, Dull);
        }
    }

    private void Canopy(Dictionary<(string, string), List<Vtx>> o, Highway h, Emitter[] near)
    {
        var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(h.TollAt);
        const float Low = StreetLayout.CanopyLow;
        float a = h.NearLeft(h.TollAt) - .6f, b = h.FarRight(h.TollAt) + .6f;
        int n = (int)MathF.Ceiling((b - a) / 3);
        for (int i = 0; i < n; i++)
        {
            float w = (b - a) / n;
            foreach (float z in (float[])[-3.4f, 0, 3.4f]) Box(steel, f.At(a + (i + .5f) * w, Low + .55f, z), f.Right, Vector3.UnitY, f.Forward, new(w / 2, .45f, 1.7f), new(.42f, .43f, .42f), Dull, near);
            foreach (int e in (int[])[-1, 1]) Box(steel, f.At(a + (i + .5f) * w, Low + .55f, e * 5.12f), f.Right, Vector3.UnitY, f.Forward, new(w / 2, .52f, .02f), new(.30f, .06f, .05f), Dull, near);
        }
        foreach (var l in _l.Canopy) Box(steel, _l.Path.At(l.S).At(l.X, Low + .06f), f.Right, Vector3.UnitY, f.Forward, new(.75f, .03f, .10f), Glow, new(5, 0, 0, 0), near);
    }

    /// <summary>Three metres of both bores: tiled walls with a dark band, a plain ceiling with sloping corners, tubes.</summary>
    private void Bores(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        var tile = List(o, "Surface", "tiles"); var stone = List(o, "Surface", "concrete");
        Frame f0 = _l.Path.At(s0), f1 = _l.Path.At(s1);
        const float High = StreetLayout.TunnelHigh, Top = 3.3f, Cut = .9f;
        void Bore(Func<float, float> left, Func<float, float> right)
        {
            foreach (int side in (int[])[-1, 1])
            {
                float x0 = side < 0 ? left(s0) : right(s0), x1 = side < 0 ? left(s1) : right(s1);
                var n = f0.Right * -side;
                Vector3 P(Frame f, float x, float y) => f.At(x, y);
                Sheet(stone, P(f0, x0, 0), P(f1, x1, 0), P(f1, x1, .55f), P(f0, x0, .55f), 1, n, Cast_ * .6f, Dull, s0, near);
                Sheet(tile, P(f0, x0, .55f), P(f1, x1, .55f), P(f1, x1, 2.75f), P(f0, x0, 2.75f), 2, n, Tiled, Dull, s0, near);
                Sheet(tile, P(f0, x0, 2.75f), P(f1, x1, 2.75f), P(f1, x1, Top), P(f0, x0, Top), 1, n, new(.05f, .20f, .16f), Dull, s0, near);
                Sheet(stone, P(f0, x0, Top), P(f1, x1, Top), P(f1, x1, High - Cut), P(f0, x0, High - Cut), 1, n, Cast_ * .7f, Dull, s0, near);
                Sheet(stone, P(f0, x0, High - Cut), P(f1, x1, High - Cut), P(f1, x1 - side * Cut, High), P(f0, x0 - side * Cut, High), 1, Vector3.Normalize(n - Vector3.UnitY), Cast_ * .6f, Dull, s0, near);
                // Cable tray along the wall.
                Box(List(o, "Surface", "metal"), (P(f0, x0 - side * .14f, 4.0f) + P(f1, x1 - side * .14f, 4.0f)) / 2, f0.Right, Vector3.UnitY, f0.Forward, new(.12f, .05f, (s1 - s0) / 2), Galvanised * .7f, Dull, near);
            }
            float a0 = left(s0) + Cut, a1 = left(s1) + Cut, b0 = right(s0) - Cut, b1 = right(s1) - Cut;
            Sheet(stone, f0.At(a0, High), f1.At(a1, High), f1.At(b1, High), f0.At(b0, High), 4, -Vector3.UnitY, Cast_ * .5f, Dull, s0, near);
        }
        Bore(h.DeckLeft, s => h.Middle(s) - .3f);
        Bore(s => h.Middle(s) + .3f, h.DeckRight);
        foreach (var t in _l.Tubes.Where(t => t.S >= s0 && t.S < s1))
        {
            var f = _l.Path.At(t.S);
            Box(List(o, "Surface", "metal"), f.At(t.X, High - .10f), f.Right, Vector3.UnitY, f.Forward, new(.15f, .05f, 1.35f), Galvanised, Dull, near);
            Box(List(o, "Surface", "metal"), f.At(t.X, High - .175f), f.Right, Vector3.UnitY, f.Forward, new(.09f, .018f, 1.3f), Glow, new(5, 0, 0, 0), near);
        }
    }

    /// <summary>The face of the hill with its two openings. way: which way it looks along the route.</summary>
    private void Portal(Dictionary<(string, string), List<Vtx>> o, Highway h, float s, int way, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete"); var tile = List(o, "Surface", "tiles");
        var f = _l.Path.At(s);
        const float High = StreetLayout.TunnelHigh, Top = 10.2f;
        float l = h.DeckLeft(s), m = h.Middle(s), r = h.DeckRight(s), far0 = l - 13, far1 = r + 13;
        var n = f.Forward * way;
        void Face(List<Vtx> list, float x0, float x1, float y0, float y1, float z, Vector3 tint)
        {
            int nx = Math.Max(1, (int)MathF.Ceiling((x1 - x0) / 2)), ny = Math.Max(1, (int)MathF.Ceiling((y1 - y0) / 2));
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < ny; k++)
                {
                    float a = x0 + (x1 - x0) * i / nx, b = x0 + (x1 - x0) * (i + 1) / nx, c = y0 + (y1 - y0) * k / ny, d = y0 + (y1 - y0) * (k + 1) / ny;
                    Quad(list, f.At(a, c, z * way), f.At(b, c, z * way), f.At(b, d, z * way), f.At(a, d, z * way), new(a, c), new(b, c), new(b, d), new(a, d), n, tint, Dull, near);
                }
        }
        Face(stone, far0, l, -.5f, Top + 6, 0, Cast_ * .8f); Face(stone, r, far1, -.5f, Top + 6, 0, Cast_ * .8f);
        Face(tile, l, r, High, Top, 0, new(.40f, .37f, .28f));
        Face(stone, m - .3f, m + .3f, 0, High, 0, Cast_);
        Face(stone, l, r, Top, Top + 6, -.9f, Cast_ * .6f);
        // A lip along the top of the tiles, and a rim round the mouths.
        Box(stone, f.At((l + r) / 2, Top + .15f, -.3f * way), f.Right, Vector3.UnitY, f.Forward, new((r - l) / 2 + .4f, .22f, .75f), Cast_, Dull, near);
        foreach (var (a, b) in ((float, float)[])[(l, m - .3f), (m + .3f, r)]) Box(stone, f.At((a + b) / 2, High + .14f, .12f * way), f.Right, Vector3.UnitY, f.Forward, new((b - a) / 2, .16f, .14f), new(.05f, .20f, .16f), Dull, near);
        // The hill goes on above.
        Vector3 p = f.At(far0 - 20, Top + 6, -.9f * way), q = f.At(far1 + 20, Top + 6, -.9f * way), back = f.Forward * (-way * 24) + Vector3.UnitY * 16;
        Quad(stone, p, q, q + back, p + back, new(0, 0), new(60, 0), new(60, 24), new(0, 24), Vector3.Normalize(n + Vector3.UnitY), new(.04f, .05f, .03f), Dull, near);
    }
}
