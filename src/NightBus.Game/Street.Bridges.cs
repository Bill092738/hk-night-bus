using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>What crosses over ordinary streets, and the pavements of the trunk roads.</summary>
public sealed partial class Street
{
    // Municipal paint: cream, green, blue, and bare concrete grey.
    private static readonly Vector3[] BridgePaint = [new(.50f, .46f, .34f), new(.20f, .34f, .26f), new(.24f, .32f, .42f), new(.42f, .42f, .40f)];

    private void Bridges(List<Action<Dictionary<(string, string), List<Vtx>>>> jobs, Func<float, Emitter[]> near)
    {
        foreach (var b in _l.Footbridges) jobs.Add(o => Footbridge(o, b, near(b.S)));
        foreach (var j in _l.Route.Junctions.Where(j => j.Flyover)) jobs.Add(o => Flyover(o, j, near(j.S)));
    }

    private const float BridgeRoof = 2.55f, Girder = .78f;

    private void BridgeLights()
    {
        foreach (var b in _l.Footbridges)
        {
            var f = _l.Path.At(b.S);
            for (int side = -1; side <= 1; side += 2) Eaves.Add((f.At(b.Left, b.Y + BridgeRoof, side * 1.75f), f.At(b.Right, b.Y + BridgeRoof, side * 1.75f)));
            if (_l.Route.Dark(b.S)) continue;
            foreach (float x in BridgeTubes(b)) Emitters.Add(new(f.At(x, b.Y + BridgeRoof - .15f), -Vector3.UnitY, Glow * 4.5f, 0, .6f, b.S) { Shine = .35f });
        }
        foreach (var j in _l.Route.Junctions.Where(j => j.Flyover))
        {
            var f = _l.Path.At(j.S);
            for (int side = -1; side <= 1; side += 2) Eaves.Add((f.At(-7, StreetLayout.FlyoverLow, side * 3.7f), f.At(7, StreetLayout.FlyoverLow, side * 3.7f)));
        }
    }

    private static IEnumerable<float> BridgeTubes(Footbridge b)
    {
        int n = Math.Max(2, (int)MathF.Round((b.Right - b.Left) / 3.2f));
        for (int i = 0; i < n; i++) yield return b.Left + (b.Right - b.Left) * (i + .5f) / n;
    }

    /// <summary>A roofed footbridge with open sides, a lit ceiling and as a rule an advert on its girder.</summary>
    private void Footbridge(Dictionary<(string, string), List<Vtx>> o, Footbridge b, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete"); var steel = List(o, "Surface", "metal");
        var f = _l.Path.At(b.S);
        var paint = BridgePaint[b.Seed % BridgePaint.Length];
        const float Half = Route.BridgeHalf;
        void Part(List<Vtx> l, float x, float y, float z, float hx, float hy, float hz, Vector3 tint, float glow = 0) => Box(l, f.At(x, b.Y + y, z), f.Right, Vector3.UnitY, f.Forward, new(hx, hy, hz), tint, new(glow, 0, 0, 0), near);
        int n = Math.Max(1, (int)MathF.Round((b.Right - b.Left) / 2));
        float step = (b.Right - b.Left) / n;
        for (int i = 0; i < n; i++)
        {
            float x = b.Left + (i + .5f) * step;
            Part(stone, x, -.14f, 0, step / 2, .13f, Half - .1f, Cast_ * .8f);
            Part(steel, x, BridgeRoof + .06f, 0, step / 2, .07f, Half + .28f, new(.30f, .31f, .30f));
            foreach (int side in (int[])[-1, 1])
            {
                Part(stone, x, -Girder / 2 + .06f, side * Half, step / 2, Girder / 2 + .06f, .09f, paint);
                Part(steel, x, .60f, side * Half, step / 2, .40f, .03f, paint * .85f);
                Part(steel, x, 1.12f, side * Half, step / 2, .035f, .045f, Galvanised);
                Part(steel, x - step / 2, 1.25f, side * Half, .04f, BridgeRoof / 2, .04f, Galvanised);
            }
        }
        foreach (float x in BridgeTubes(b)) Part(steel, x, BridgeRoof - .06f, 0, .6f, .03f, .06f, Glow, _l.Route.Dark(b.S) ? 0 : 4);
        // What pays for the paint: the strip from the side of a bus fits the girder. It looks at whoever comes along the street.
        if (b.Seed % 10 < 7)
        {
            float mid = b.Stairs ? -.6f + b.Seed / 10 % 3 * .9f : 0, row = b.Seed / 7 % 8;
            Vector3 c = f.At(mid, b.Y - Girder / 2 + .06f, -Half - .125f), w = f.Right * 2.3f, h = Vector3.UnitY * .36f;
            Quad(List(o, "Sign", "bus_ads"), c - w - h, c + w - h, c + w + h, c - w + h, new(.002f, (row + .98f) / 8), new(.998f, (row + .98f) / 8), new(.998f, (row + .02f) / 8), new(.002f, (row + .02f) / 8), -f.Forward, Vector3.One, new(.62f, 0, 0, 1), near);
        }
        if (!b.Stairs) return;
        if (_l.Route.Highway is { } road)
        {
            float mid = road.Middle(b.S);
            Part(stone, mid, -Girder / 2 - b.Y / 2, 0, .32f, b.Y / 2 - Girder / 2, .55f, Cast_);
            foreach (float x in (float[])[road.DeckLeft(b.S) - .75f, road.DeckRight(b.S) + .75f]) Part(stone, x, -Girder / 2 - b.Y / 2, 0, .26f, b.Y / 2 - Girder / 2, .40f, Cast_);
        }
        foreach (int side in (int[])[-1, 1]) Stairs(o, b, side, paint, near);
    }

    /// <summary>Down along the pavement in two flights with a landing half way.</summary>
    private void Stairs(Dictionary<(string, string), List<Vtx>> o, Footbridge b, int side, Vector3 paint, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete"); var steel = List(o, "Surface", "metal");
        const float Wide = StreetLayout.StairWidth, Landing = 1.3f, K = StreetLayout.KerbHeight;
        const int Steps = 19;
        float x = side < 0 ? b.Left + Wide / 2 : b.Right - Wide / 2, rise = (b.Y - K) / (2 * Steps), tread = rise * StreetLayout.StairRun, z0 = Route.BridgeHalf;
        var foot = _l.Path.At(b.S);
        // Along the street from the bridge; it is level here and all but straight.
        Vector3 At(float ax, float y, float z) => foot.At(ax, y, z * b.Way);
        var ahead = foot.Forward * b.Way;
        for (int flight = 0; flight < 2; flight++)
        {
            float top = b.Y - flight * Steps * rise, from = z0 + flight * (Steps * tread + Landing), l = Steps * tread, d = Steps * rise;
            for (int i = 0; i < Steps; i++) Box(stone, At(x, top - (i + 1) * rise + rise / 2 - .02f, from + (i + .5f) * tread), foot.Right, Vector3.UnitY, foot.Forward, new(Wide / 2, rise / 2 + .02f, tread / 2 + .015f), Cast_ * (i % 2 == 0 ? 1 : .9f), Dull, near);
            var slope = Vector3.Normalize(ahead * l - Vector3.UnitY * d); var up = Vector3.Normalize(Vector3.UnitY * l + ahead * d);
            float half = MathF.Sqrt(l * l + d * d) / 2;
            var mid = At(x, top - d / 2, from + l / 2);
            Box(stone, mid - up * .30f, foot.Right, up, slope, new(Wide / 2 - .1f, .10f, half), Cast_ * .7f, Dull, near);
            foreach (int e in (int[])[-1, 1])
            {
                Box(steel, mid + foot.Right * (e * Wide / 2) + up * .38f, foot.Right, up, slope, new(.03f, .44f, half), paint * .85f, Dull, near);
                Box(steel, mid + foot.Right * (e * Wide / 2) + up * .90f, foot.Right, up, slope, new(.045f, .035f, half), Galvanised, Dull, near);
            }
            float flat = top - d;
            if (flight == 1) continue;
            Box(stone, At(x, flat - .1f, from + l + Landing / 2), foot.Right, Vector3.UnitY, foot.Forward, new(Wide / 2, .1f, Landing / 2 + .02f), Cast_, Dull, near);
            Box(stone, At(x, flat / 2 - .1f, from + l + Landing / 2), foot.Right, Vector3.UnitY, foot.Forward, new(.22f, flat / 2 - .1f, .22f), Cast_ * .9f, Dull, near);
            foreach (int e in (int[])[-1, 1]) Box(steel, At(x + e * Wide / 2, flat + .5f, from + l + Landing / 2), foot.Right, Vector3.UnitY, foot.Forward, new(.03f, .5f, Landing / 2 + .05f), paint * .85f, Dull, near);
        }
        // The open end of the bridge beyond the head of the stairs.
        Box(steel, foot.At(side < 0 ? b.Left : b.Right, b.Y + .6f), foot.Right, Vector3.UnitY, foot.Forward, new(.03f, .5f, Route.BridgeHalf), paint * .85f, Dull, near);
        Box(stone, foot.At(x, (b.Y - Girder) / 2), foot.Right, Vector3.UnitY, foot.Forward, new(.25f, (b.Y - Girder) / 2, .25f), Cast_ * .9f, Dull, near);
    }

    /// <summary>A road on a flyover along the side streets: a box of concrete on single piers, stained by thirty years of rain.</summary>
    private void Flyover(Dictionary<(string, string), List<Vtx>> o, Junction j, Emitter[] near)
    {
        var stone = List(o, "Surface", "concrete"); var steel = List(o, "Surface", "metal"); var road = List(o, "Road", "asphalt");
        var f = _l.Path.At(j.S);
        const float Top = StreetLayout.FlyoverTop, Low = StreetLayout.FlyoverLow, Half = StreetLayout.FlyoverHalf, Far = StreetLayout.FlyoverFar;
        for (float x = -Far; x < Far; x += 2)
        {
            Vector3 P(float a, float y, float z) => f.At(a, y, z);
            float e = x + 2;
            void Side(List<Vtx> l, float y0, float z0, float y1, float z1, Vector3 n, Vector3 tint) => Quad(l, P(x, y0, z0), P(e, y0, z0), P(e, y1, z1), P(x, y1, z1), new(x, y0 + z0), new(e, y0 + z0), new(e, y1 + z1), new(x, y1 + z1), n, tint, Dull, near);
            Side(stone, Low, -2.1f, Low, 0, -Vector3.UnitY, Cast_ * .62f); Side(stone, Low, 0, Low, 2.1f, -Vector3.UnitY, Cast_ * .62f);
            Quad(road, P(x, Top, -Half + .3f), P(e, Top, -Half + .3f), P(e, Top, Half - .3f), P(x, Top, Half - .3f), new(-Half, x), new(-Half, e), new(Half, e), new(Half, x), Vector3.UnitY, new(.8f), new(1, 99, 0, 0), near);
            foreach (int s in (int[])[-1, 1])
            {
                var n = f.Forward * s;
                // The web of the box, the underside of the deck that sticks out, the parapet with a drip mould and a rail.
                Side(stone, Low, 2.1f * s, Top - .42f, 2.5f * s, Vector3.Normalize(n - Vector3.UnitY * .3f), Cast_ * .72f);
                Side(stone, Top - .42f, 2.5f * s, Top - .30f, Half * s, -Vector3.UnitY, Cast_ * .6f);
                Side(stone, Top - .30f, Half * s, Top + .85f, Half * s, n, Cast_ * (.86f + .06f * MathF.Sin(x * 1.7f)));
                Side(stone, Top, (Half - .3f) * s, Top + .85f, (Half - .3f) * s, -n, Cast_ * .8f); Side(stone, Top + .85f, (Half - .3f) * s, Top + .85f, Half * s, Vector3.UnitY, Cast_);
                Box(steel, f.At(x + 1, Top + 1.12f, (Half - .15f) * s), f.Right, Vector3.UnitY, f.Forward, new(1, .045f, .045f), Galvanised, Dull, near);
                Box(steel, f.At(x, Top + .98f, (Half - .15f) * s), f.Right, Vector3.UnitY, f.Forward, new(.035f, .14f, .035f), Galvanised, Dull, near);
            }
        }
        // Between the lanes of the side streets, and well clear of the corners.
        foreach (float x in (float[])[-72, -52, -32, -13.5f, 13.5f, 32, 52, 72])
        {
            for (float y = -.4f; y < Low - .6f; y += 1.6f) { float to = Math.Min(y + 1.6f, Low - .6f); Box(stone, f.At(x, (y + to) / 2), f.Right, Vector3.UnitY, f.Forward, new(.75f, (to - y) / 2, .48f), Cast_ * .8f, Dull, near); }
            Box(stone, f.At(x, Low - .3f), f.Right, Vector3.UnitY, f.Forward, new(.8f, .31f, 1.7f), Cast_ * .75f, Dull, near);
            // Black and yellow at the height of a car.
            for (int k = 0; k < 4; k++) Box(steel, f.At(x, .35f + k * .28f), f.Right, Vector3.UnitY, f.Forward, new(.77f, .14f, .50f), k % 2 == 0 ? new(.55f, .38f, .03f) : new(.03f, .03f, .03f), Dull, near);
        }
        foreach (float x in StreetLayout.FlyoverLamps)
        {
            Box(steel, f.At(x, Low - .05f), f.Right, Vector3.UnitY, f.Forward, new(.42f, .06f, .17f), Galvanised, Dull, near);
            Box(steel, f.At(x, Low - .125f), f.Right, Vector3.UnitY, f.Forward, new(.34f, .02f, .12f), Vector3.One, new(5, 0, 0, 1), near);
        }
        int row = (int)j.S / 3 % 8;
        Vector3 c = f.At(0, Top + .30f, -Half - .04f), w = f.Right * 2.6f, h = Vector3.UnitY * .407f;
        Box(steel, c + f.Forward * .02f, f.Right, Vector3.UnitY, f.Forward, new(2.66f, .45f, .012f), DarkSteel, Dull, near);
        Quad(List(o, "Sign", "bus_ads"), c - w - h, c + w - h, c + w + h, c - w + h, new(.002f, (row + .98f) / 8), new(.998f, (row + .98f) / 8), new(.998f, (row + .02f) / 8), new(.002f, (row + .02f) / 8), -f.Forward, Vector3.One, new(.62f, 0, 0, 1), near);
    }

    /// <summary>Beside and between the lanes of a trunk road: pavements up to the houses or the foot of the hill, and a planted strip in the middle.</summary>
    private void Kerbs(Dictionary<(string, string), List<Vtx>> o, Highway h, float s0, float s1, Emitter[] near)
    {
        const float Cross = NightBus.Core.Highway.Cross, K = StreetLayout.KerbHeight;
        s0 = Math.Max(s0, h.From + Cross); s1 = Math.Min(s1, h.To - Cross);
        if (s1 <= s0 || h.InTunnel((s0 + s1) / 2)) return;
        var pave = List(o, "Road", "paving");
        Frame a = _l.Path.At(s0), b = _l.Path.At(s1);
        foreach (int side in (int[])[-1, 1])
        {
            Func<float, float> kerb = side < 0 ? h.DeckLeft : h.DeckRight;
            float Outer(float s) => h.OnLand(s) > 0 ? h.SlopeFoot(side, s) + side * .3f : h.Wall(side, s) + side * .4f;
            float k0 = kerb(s0), k1 = kerb(s1), w0 = Outer(s0), w1 = Outer(s1);
            // At the platforms of an interchange there is no pavement of its own.
            if (side < 0 && h.ByPlatform((s0 + s1) / 2) > .5f) continue;
            int cuts = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(w0 - k0) / 1.6f));
            for (int i = 0; i < cuts; i++)
            {
                float t0 = i / (float)cuts, t1 = (i + 1f) / cuts, p0 = k0 + (w0 - k0) * t0, q0 = k0 + (w0 - k0) * t1, p1 = k1 + (w1 - k1) * t0, q1 = k1 + (w1 - k1) * t1;
                Quad(pave, a.At(p0, K), a.At(q0, K), b.At(q1, K), b.At(p1, K), new Vector2(p0, s0) * PaveUv, new Vector2(q0, s0) * PaveUv, new Vector2(q1, s1) * PaveUv, new Vector2(p1, s1) * PaveUv, Vector3.UnitY, PaveTint, PaveFx, near);
            }
            Kerb(pave, a.At(k0, 0), b.At(k1, 0), a.Right * -side, near);
        }
        const float Apron = NightBus.Core.Highway.Apron;
        if (s0 < h.From + Apron || s1 > h.To - Apron) return;
        var stone = List(o, "Surface", "concrete"); var steel = List(o, "Surface", "metal");
        Extrude(stone, s0, s1, h.Middle, [new(-1.0f, 0), new(-1.0f, .32f), new(-.82f, .32f), new(-.82f, .24f), new(.82f, .24f), new(.82f, .32f), new(1.0f, .32f), new(1.0f, 0)], Cast_ * 1.05f, near);
        // A clipped hedge, not quite level and with gaps where it has died; a fence keeps people from crossing.
        for (float s = s0; s < s1; s += 1)
        {
            var r = Rand.For(_l.Seed, Layer.Bridge, 900, (int)s);
            var f = _l.Path.At(s + .5f);
            if (_l.HighwayLamps.Any(q => Math.Abs(q.S - s - .5f) < .8f) || _l.Route.Bridged(s, -.4f)) continue;
            if (!r.Percent(8)) Box(stone, f.At(h.Middle(s) + r.Range(-.04f, .04f), .24f + r.Range(.36f, .44f)), f.Right, Vector3.UnitY, f.Forward, new(r.Range(.40f, .48f), r.Range(.34f, .44f), .52f), new(.030f + r.Unit() * .02f, .062f + r.Unit() * .03f, .026f), Dull, near);
        }
        foreach (float y in (float[])[.55f, 1.35f]) Extrude(steel, s0, s1, s => h.Middle(s) - .72f, [new(-.02f, y - .02f), new(-.02f, y + .02f), new(.02f, y + .02f), new(.02f, y - .02f)], Galvanised, near, true);
        for (float s = s0; s < s1; s += .5f) { var f = _l.Path.At(s); float thick = s % 2 < .1f ? .035f : .012f; Box(steel, f.At(h.Middle(s) - .72f, .82f), f.Right, Vector3.UnitY, f.Forward, new(thick, .56f, thick), Galvanised, Dull, near); }
    }
}
