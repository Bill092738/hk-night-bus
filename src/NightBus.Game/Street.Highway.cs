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
            jobs.Add(o => { for (float q = a; q < b; q += 2) Deck(o, h, q, Math.Min(q + 2, b), near(q)); Sides(o, h, a, b, near(a)); });
        }
        for (float s = h.From; s < h.To; s += 6) { float a = s; jobs.Add(o => Below(o, h, a, Math.Min(a + 6, h.To), near(a))); }
        jobs.Add(o => FootRoad(o, h, true, near(h.From + 6)));
        jobs.Add(o => FootRoad(o, h, false, near(h.To - 6)));
        foreach (var l in _l.HighwayLamps) jobs.Add(o => TallLamp(o, l, near(l.S)));
        foreach (var g in _l.Gantries) jobs.Add(o => Frame(o, g, near(g.S)));
        foreach (var p in _l.Panels) jobs.Add(o => Board(o, p, near(p.S)));
        foreach (var (from, to) in _l.Screens) jobs.Add(o => Screen(o, h, from, to, near));
        for (float s = h.From + 40; s < h.To - 40; s += 28) { float a = s; if (h.Under(s) > 3.4f) jobs.Add(o => Pier(o, h, a, near(a))); }
    }

    /// <summary>Two metres of the surface, in strips: hard shoulder, the lane of the bus, lanes, reserve, lanes, hard shoulder.</summary>
    private void Deck(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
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
        // On level ground at the foot the whole width is tarmac, drawn by FootRoad.
        if (s0 < h.From + NightBus.Core.Highway.Apron || s1 > h.To - NightBus.Core.Highway.Apron) return;
        bool apart = h.ByPlatform(s0) > 0 || h.ByPlatform(s1) > 0;
        Strip(h.DeckLeft, _ => -Half, 5, h.ByPlatform(s0) > .5f ? 3 : 1, false);
        if (apart)
        {
            Strip(_ => -Half, s => Math.Min(Half, h.NearLeft(s)), 0, 2, h.NearLeft(s0) > Half);
            Strip(_ => Half, s => Math.Max(Half, h.NearLeft(s)), 6, 3, false);
        }
        for (int i = 0; i < h.Lanes; i++) { int k = i; Strip(s => h.NearLeft(s) + k * NightBus.Core.Highway.LaneWidth, s => h.NearLeft(s) + (k + 1) * NightBus.Core.Highway.LaneWidth, i, 2, true); }
        Strip(h.NearRight, h.FarLeft, 7, 2, false);
        for (int i = 0; i < h.Lanes; i++) { int k = i; Strip(s => h.FarLeft(s) + k * NightBus.Core.Highway.LaneWidth, s => h.FarLeft(s) + (k + 1) * NightBus.Core.Highway.LaneWidth, i + 9, 2, true); }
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
        const float P = NightBus.Core.Highway.Parapet, Apron = NightBus.Core.Highway.Apron;
        if (s0 < h.From + Apron || s1 > h.To - Apron) return;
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
        const float Apron = NightBus.Core.Highway.Apron, Cross = NightBus.Core.Highway.Cross;
        s0 = Math.Max(s0, h.From + Cross); s1 = Math.Min(s1, h.To - Cross);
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
            var ahead = f.Forward * way;
            // Along the houses at the mouth of the street, and along those beside the ramp.
            Walk(street, Far, 0, Mid - R);
            Edge(street, Far, Mid - R, ahead);
            Kerb(pave, At(street * side, 0), At(street * side, Mid - R), f.Right * -side, near);
            float corner = w - 1.9f;
            Walk(corner, Far, Mid + R, Cross + .1f);
            Edge(corner, Far, Mid + R, -ahead);
            Kerb(pave, At(corner * side, Mid + R), At(corner * side, Cross + .1f), f.Right * -side, near);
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
        bool post = p.Kind is PanelKind.Start or PanelKind.End or PanelKind.Count1 or PanelKind.Count2 or PanelKind.Count3;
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
        Quad(List(o, "Sign", "panels"), face - half - up, face + half - up, face + half + up, face - half + up, new(u0, v1), new(u1, v1), new(u1, v0), new(u0, v0), -f.Forward, Vector3.One, new(post ? .16f : .5f, 0, 0, 1), near);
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
}
