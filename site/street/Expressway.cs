using System.Numerics;
using NightBus.Core;

namespace NightBus.Site;

/// <summary>The expressway of a route, in few faces: deck, lines, walls, lamps, signs, slopes, toll plaza and tunnel. Like everything on the page it lies flat.</summary>
public static partial class Street
{
    /// <summary>A roundabout: tarmac between the houses, pavement at the four corners, the bed as a disc of wedges.</summary>
    private static void Round(StreetLayout l, Highway h, bool start, Vector3 road, Vector3 white)
    {
        var plan = Roundabout.Of(h, l.Path, l.Route, start);
        Vector3 P(Vector2 q, float y) => plan.At(q.X, q.Y) with { Y = y };
        // Everything on the page is a parallelogram; a thin one between two points of a line and two of another is near enough.
        void Sheet(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y, Vector3 rgb, Kind kind, float w = 0) { Vector3 p = P(a, y); Face(p, P(b, y) - p, P(d, y) - p, rgb, kind, w); if (Vector2.Distance(a + c, b + d) > .2f) { p = P(c, y); Face(p, P(d, y) - p, P(b, y) - p, rgb, kind, w); } }
        float reach = Roundabout.Reach, flat = reach + Highway.Apron - Highway.Cross, half = Roundabout.ArmHalf;
        float x0 = Math.Min(-24, plan.Edge(-1, 1).Kerb - 1), x1 = Math.Max(24, plan.Edge(1, 1).Kerb + 1);
        Sheet(new(x0, -reach), new(x1, -reach), new(x1, reach), new(x0, reach), .006f, road, Kind.Road, 99);
        Sheet(new(plan.Edge(-1, 1).Wall, reach), new(plan.Edge(1, 1).Wall, reach), new(plan.Edge(1, 1).Wall, flat), new(plan.Edge(-1, 1).Wall, flat), .006f, road, Kind.Road, 99);
        Sheet(new(-78, -half), new(x0, -half), new(x0, half), new(-78, half), .006f, road, Kind.Road, half); Sheet(new(x1, -half), new(78, -half), new(78, half), new(x1, half), .006f, road, Kind.Road, half);
        foreach (int side in (int[])[-1, 1])
            foreach (int away in (int[])[-1, 1])
            {
                var kerb = plan.Kerb(side, away); var wall = plan.Walls(side, away);
                for (int i = 1; i < kerb.Length; i++)
                {
                    Vector2 W(float t) { float a = Vector2.Distance(wall[0], wall[1]), b = Vector2.Distance(wall[1], wall[2]), d = t * (a + b); return d < a ? Vector2.Lerp(wall[0], wall[1], d / a) : Vector2.Lerp(wall[1], wall[2], (d - a) / b); }
                    float n = kerb.Length - 1; Sheet(kerb[i - 1], kerb[i], W(i / n), W((i - 1) / n), StreetLayout.KerbHeight, new(.12f, .115f, .11f), Kind.Pavement);
                }
            }
        const int N = 28;
        for (int i = 0; i < N; i++)
        {
            Vector2 Q(float r, int k) { var (sin, cos) = MathF.SinCos(k * MathF.Tau / N); return new Vector2(cos, sin) * r; }
            Sheet(Q(Roundabout.Island, i), Q(Roundabout.Island, i + 1), Q(Roundabout.Rim, i + 1), Q(Roundabout.Rim, i), .05f, i % 2 == 0 ? new(.20f) : new(.10f), Kind.Plain);
            Sheet(Q(4.3f, i), Q(4.3f, i + 1), Q(Roundabout.Island, i + 1), Q(Roundabout.Island, i), .44f, new(.020f, .045f, .018f), Kind.Plain);
            Sheet(Q(.05f, i), Q(.05f, i + 1), Q(4.3f, i + 1), Q(4.3f, i), .46f, new(.022f, .050f, .020f), Kind.Plain);
            Vector3 a = P(Q(Roundabout.Island, i), 0); Face(a, P(Q(Roundabout.Island, i + 1), 0) - a, Vector3.UnitY * .44f, new(.30f, .30f, .27f), Kind.Plain);
        }
    }

    private static void Expressway(StreetLayout l, Highway h)
    {
        Vector3 road = new(.075f), stone = new(.20f, .195f, .185f), white = new(.62f, .62f, .60f), steel = new(.14f, .145f, .15f), hill = new(.11f, .11f, .10f), up = Vector3.UnitY;
        Vector3 At(float s, float x, float y) { var f = l.Path.At(s); return f.At(x, 0) with { Y = y }; }
        // A strip along the way between two places, across it from x0 to x1 and from y0 to y1.
        void Strip(float s0, float s1, Func<float, float> x0, Func<float, float> x1, float y0, float y1, Vector3 rgb, Kind kind = Kind.Plain, float a = 0)
        {
            Vector3 p = At(s0, x0(s0), y0);
            Face(p, At(s1 + .05f, x0(s1), y0) - p, At(s0, x1(s0), y1) - p, rgb, kind, a);
        }
        void Post(float s, float x, float y0, float y1, float r, Vector3 rgb)
        {
            var f = l.Path.At(s); Vector3 c = f.At(x, 0) with { Y = y0 }, i = f.Right * r, j = (f.Forward * r) with { Y = 0 };
            Face(c - i - j, 2 * i, up * (y1 - y0), rgb, Kind.Plain); Face(c - i, 2 * j, up * (y1 - y0), rgb, Kind.Plain); Face(c + i, 2 * j, up * (y1 - y0), rgb, Kind.Plain);
        }
        // The lane of the bus once more, as the streets have it: seen from above this is the line of the route.
        for (float s = h.From; s < h.To; s += 2)
        {
            Vector3 p = At(s, -1.8f, .014f);
            Face(p, At(s, 1.8f, .014f) - p, At(Math.Min(s + 2.05f, h.To), -1.8f, .014f) - p, road, Kind.Road, 99, -1, 1);      // -1: only on the map
        }
        // Level ground at both ends, with the road that crosses there.
        foreach (float s in (float[])[h.From, h.To - Highway.Apron])
        {
            if (s == h.From ? h.RoundFrom : h.RoundTo) { Round(l, h, s == h.From, road, white); continue; }
            for (float q = s; q < s + Highway.Apron; q += 2) Strip(q, q + 2, z => h.Wall(-1, z), z => h.Wall(1, z), .008f, .008f, road, Kind.Road, 99);
            float mid = s == h.From ? h.From + Highway.Cross / 2 : h.To - Highway.Cross / 2;
            var f = l.Path.At(mid);
            Face((f.Pos - f.Right * 76 - f.Forward * 3.5f) with { Y = .006f }, f.Right * 152, f.Forward * 7, road, Kind.Road, Junction.RoadHalf);
        }
        for (float s = h.From + h.Flat(true); s < h.To - h.Flat(false); s += 2)
        {
            float e = Math.Min(s + 2, h.To - h.Flat(false));
            bool inside = h.InTunnel(s + 1);
            Strip(s, e, h.DeckLeft, h.DeckRight, .01f, .01f, road, Kind.Road, 99);
            foreach (var x in (Func<float, float>[])[h.NearLeft, h.NearRight, h.FarLeft, h.FarRight]) Strip(s, e, z => x(z) - .08f, z => x(z) + .08f, .02f, .02f, white);
            if ((int)((s - h.From) / 2) % 4 == 0)
                for (int lane = 1; lane < h.Lanes; lane++)
                {
                    int k = lane;
                    Strip(s, e, z => h.NearLeft(z) + k * h.Pitch(z) - .06f, z => h.NearLeft(z) + k * h.Pitch(z) + .06f, .02f, .02f, white);
                    Strip(s, e, z => h.FarLeft(z) + k * h.Pitch(z) - .06f, z => h.FarLeft(z) + k * h.Pitch(z) + .06f, .02f, .02f, white);
                }
            if (h.ByPlatform(s) > .99f)
            {
                Strip(s, e, h.DeckLeft, _ => -2.25f, StreetLayout.KerbHeight, StreetLayout.KerbHeight, new(.12f, .115f, .11f), Kind.Pavement);
                Strip(s, e, _ => Highway.IslandFrom, z => h.NearLeft(z) - .9f, StreetLayout.KerbHeight, StreetLayout.KerbHeight, new(.12f, .115f, .11f), Kind.Pavement);
            }
            if (inside)
            {
                foreach (var x in (Func<float, float>[])[h.DeckLeft, h.Middle, h.DeckRight]) { Strip(s, e, x, x, 0, 2.75f, new(.42f, .44f, .38f)); Strip(s, e, x, x, 2.75f, 3.3f, new(.03f, .15f, .12f)); Strip(s, e, x, x, 3.3f, StreetLayout.TunnelHigh, stone * .6f); }
                Strip(s, e, h.DeckLeft, h.DeckRight, StreetLayout.TunnelHigh, StreetLayout.TunnelHigh, stone * .4f);
                continue;
            }
            if (h.Level)
            {
                // A trunk road: pavements up to the houses or the hill, a hedge in the middle.
                foreach (int side in (int[])[-1, 1])
                    if (side > 0 || h.ByPlatform(s) < .5f) Strip(s, e, side < 0 ? z => h.OnLand(z) > 0 ? h.SlopeFoot(-1, z) : h.Wall(-1, z) - .4f : h.DeckRight, side < 0 ? h.DeckLeft : z => h.OnLand(z) > 0 ? h.SlopeFoot(1, z) : h.Wall(1, z) + .4f, StreetLayout.KerbHeight, StreetLayout.KerbHeight, new(.12f, .115f, .11f), Kind.Pavement);
                foreach (int side in (int[])[-1, 1]) Strip(s, e, z => h.Middle(z) + side * .45f, z => h.Middle(z) + side * .45f, 0, .95f, new(.018f, .035f, .016f));
                Strip(s, e, z => h.Middle(z) - .45f, z => h.Middle(z) + .45f, .95f, .95f, new(.022f, .045f, .02f));
            }
            else foreach (var x in (Func<float, float>[])[h.DeckLeft, h.DeckRight, h.Middle]) Strip(s, e, x, x, 0, .9f, stone);
            foreach (int side in (int[])[-1, 1])
                if (h.Rise(s) > .3f)
                {
                    // Its foot and its top both rise and fall along the way: two faces, each true to one of them, overlap.
                    Vector3 Low(float z) => At(z, StreetLayout.SlopeFoot(h, side, z), -h.Under(z)); Vector3 High(float z) => At(z, StreetLayout.SlopeFoot(h, side, z) + side * h.Rise(z) * StreetLayout.SlopeRun, h.Rise(z) - h.Under(z));
                    Vector3 a = Low(s), b = High(s), c = Low(e), d = High(e);
                    Face(a, c - a, b - a, hill, Kind.Plain); Face(b, d - b, a - b, hill, Kind.Plain);
                }
        }
        foreach (var t in l.Tubes) Strip(t.S - 1.3f, t.S + 1.3f, _ => t.X - .1f, _ => t.X + .1f, StreetLayout.TunnelHigh - .1f, StreetLayout.TunnelHigh - .1f, new(.92f, 1, .86f), Kind.Glow, 5);
        for (float s = h.TunnelFrom + 4; s < h.TunnelTo; s += 9) foreach (float x in (float[])[h.Lane(0, s), h.FarLane(h.Lanes - 1, s)]) Light(At(s, x, 4.6f), 5, 1, 0);
        foreach (var p in l.HighwayLamps)
        {
            Post(p.S, p.X, 0, StreetLayout.LampHeight, .08f, steel);
            foreach (int side in (int[])[-1, 1])
            {
                Strip(p.S - .04f, p.S + .04f, _ => p.X, _ => p.X + side * 2.2f, StreetLayout.LampHeight, StreetLayout.LampHeight, steel);
                Strip(p.S - .14f, p.S + .14f, _ => p.X + side * 2.1f, _ => p.X + side * 3.0f, StreetLayout.LampHeight - .1f, StreetLayout.LampHeight - .1f, new(1, .52f, .14f), Kind.Glow, 9);
            }
        }
        foreach (var g in l.Gantries)
        {
            Post(g.S, g.X0, 0, 7.4f, .14f, steel); Post(g.S, g.X1, 0, 7.4f, .14f, steel);
            foreach (float y in (float[])[6.0f, 7.3f]) { Vector3 a = At(g.S, g.X0, y); Face(a, At(g.S, g.X1, y) - a, up * .15f, steel, Kind.Plain); }
        }
        foreach (var p in l.Panels)
        {
            Vector3 a = At(p.S - .1f, p.X - p.W / 2, p.Y), wide = At(p.S - .1f, p.X + p.W / 2, p.Y) - a, back = (l.Path.At(p.S).Forward * .05f) with { Y = 0 };
            Vector3 green = p.Kind switch { PanelKind.Back => steel, PanelKind.Tunnel => stone * 1.6f, PanelKind.Open => new(.05f, .8f, .3f), _ => h.Level ? new(.01f, .07f, .24f) : new(.01f, .16f, .09f) };
            Face(a, wide, up * p.H, green, p.Kind == PanelKind.Open ? Kind.Glow : Kind.Plain, 1.5f);
            if (p.Kind is PanelKind.Ahead or PanelKind.Exit or PanelKind.Interchange) foreach (var (y, height, part) in ((float, float, float)[])[(.25f, .35f, .2f), (.85f, .55f, .6f), (1.6f, .22f, .5f)]) Face(a + wide * ((1 - part) / 2) + up * y - back, wide * part, up * height, white, Kind.Plain);
        }
        foreach (var (s, x) in l.Booths)
        {
            Post(s, x, 0, 1.05f, .62f, new(.24f, .05f, .04f)); Post(s - 3.6f, x, 0, StreetLayout.CanopyLow, .14f, steel); Post(s + 3.6f, x, 0, StreetLayout.CanopyLow, .14f, steel);
            foreach (float e in (float[])[-.6f, .6f]) { Vector3 a = At(s - 1.2f, x + e, 1.05f); Face(a, At(s + 1.2f, x + e, 1.05f) - a, up, new(.62f, .74f, .62f), Kind.Glow, 1.2f); }
        }
        if (h.HasToll) foreach (float y in (float[])[StreetLayout.CanopyLow, StreetLayout.CanopyLow + 1]) Strip(h.TollAt - 5.1f, h.TollAt + 5.1f, z => h.NearLeft(z) - .6f, z => h.FarRight(z) + .6f, y, y, new(.15f, .155f, .15f));
        foreach (var c in l.Canopy) Strip(c.S - .1f, c.S + .1f, _ => c.X - .7f, _ => c.X + .7f, StreetLayout.CanopyLow - .05f, StreetLayout.CanopyLow - .05f, new(.92f, 1, .86f), Kind.Glow, 5);
        // The hill round both mouths of the tunnel.
        if (h.HasTunnel)
            foreach (float s in (float[])[h.TunnelFrom, h.TunnelTo])
            {
                float x0 = h.DeckLeft(s), x1 = h.DeckRight(s);
                void Wall(float a, float b, float y0, float y1) { Vector3 p = At(s, a, y0); Face(p, At(s, b, y0) - p, up * (y1 - y0), stone * .8f, Kind.Plain); }
                Wall(x0 - 14, x0, 0, 16); Wall(x1, x1 + 14, 0, 16); Wall(x0, x1, StreetLayout.TunnelHigh, 16);
            }
    }
}
