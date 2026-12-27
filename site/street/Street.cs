using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using NightBus.Core;

namespace NightBus.Site;

/// <summary>
/// Builds a street exactly as the game does and hands it to the page: what there is to know about it, and every surface
/// as a parallelogram. view.ts draws them; the kinds are the same numbers there.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("browser")]
public static partial class Street
{
    private enum Kind { Plain, Floor, Shop, Shutter, Door, Road, Pavement, BladeSign, WideSign, Glow, Tower, Umbrella, Water }

    // As in the game's Street.cs.
    private static readonly Vector3[] Paints =
    [
        new(.62f, .56f, .44f), new(.42f, .54f, .46f), new(.62f, .44f, .40f), new(.52f, .52f, .50f),
        new(.40f, .48f, .56f), new(.64f, .60f, .52f), new(.55f, .46f, .34f),
    ];

    private static readonly List<float> Faces = [], Lights = [], Way = [];

    public static void Main() { }

    /// <summary>Works out the street of a seed and returns the facts as JSON.</summary>
    [JSExport]
    internal static string Make(int seed)
    {
        var l = new StreetLayout((ulong)seed, RouteMaker.Make((ulong)seed));
        Faces.Clear(); Lights.Clear(); Way.Clear();
        var level = new Level(l);
        Ground(l);
        foreach (var m in l.Modules) Module(l, m, level.At(m.Pos));
        foreach (var m in l.Masses) Mass(m, level.At((m.A + m.B) / 2));
        foreach (var g in l.Signs) Sign(l, g, level.At(g.Centre));
        if (l.Route.Highway is { } way) Expressway(l, way);
        Bridges(l);
        foreach (var t in l.Towers) Tower(t);
        foreach (var p in l.Lamps.Where(p => p.Lit)) Light(p.Pos - Vector3.UnitY * level.At(p.Pos), 0, 1, 0);
        for (int s = 0; s <= l.Route.Length; s++)
        {
            var f = l.Path.At(s);
            Way.AddRange([f.Pos.X, f.Pos.Z, f.Forward.X, f.Forward.Z]);
        }
        return Facts(l);
    }

    /// <summary>16 floats for each face: a corner, the two edges from it, a colour, the kind, and three numbers whose meaning depends on it.</summary>
    [JSExport] internal static byte[] GetFaces() => Bytes(Faces);

    /// <summary>6 floats for each light: place, kind (0 lamp, 1 and 2 signs, 3 shop, 4 shelter, 5 tunnel), size, cell.</summary>
    [JSExport] internal static byte[] GetLights() => Bytes(Lights);

    /// <summary>The way of the bus, metre by metre: x, z and the direction.</summary>
    [JSExport] internal static byte[] GetWay() => Bytes(Way);

    private static byte[] Bytes(List<float> l) => MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(l)).ToArray();

    private static void Face(Vector3 o, Vector3 u, Vector3 v, Vector3 rgb, Kind kind, float a = 0, float b = 0, float c = 0)
        => Faces.AddRange([o.X, o.Y, o.Z, u.X, u.Y, u.Z, v.X, v.Y, v.Z, rgb.X, rgb.Y, rgb.Z, (float)kind, a, b, c]);

    private static void Light(Vector3 at, float kind, float size, float cell) => Lights.AddRange([at.X, at.Y, at.Z, kind, size, cell]);

    /// <summary>The view is flat, because its reflections need one level for all water: takes the hills out of the street.</summary>
    private sealed class Level(StreetLayout l)
    {
        private const int Step = 12;
        private readonly Vector3[] _way = [.. Enumerable.Range(0, l.Route.Length + 1).Select(s => l.Path.At(s).Pos)];

        public float At(Vector3 p)
        {
            float D(int s) => (_way[s].X - p.X) * (_way[s].X - p.X) + (_way[s].Z - p.Z) * (_way[s].Z - p.Z);
            int best = 0;
            for (int s = Step; s < _way.Length; s += Step) if (D(s) < D(best)) best = s;
            int from = Math.Max(0, best - Step), to = Math.Min(_way.Length - 1, best + Step);
            for (int s = from; s <= to; s++) if (D(s) < D(best)) best = s;
            return _way[best].Y;
        }
    }

    private static void Ground(StreetLayout l)
    {
        Vector3 road = new(.075f), pave = new(.12f, .115f, .11f);
        static Vector3 Flat(Vector3 p) => p with { Y = 0 };
        void Strip(Frame a, Frame b, float a0, float a1, float b0, float b1, float y, Vector3 rgb, Kind kind, float half = 0, float lines = 0, float route = 0)
        {
            Vector3 p = Flat(a.At(a0, 0)), q = Flat(a.At(a1, 0)), r = Flat(b.At(b0, 0));
            Face(p + Vector3.UnitY * y, q - p, r - p, rgb, kind, half, lines, route);
        }
        for (int s = Route.SeafrontTo; s < l.Route.Length - 2; s += 2)
        {
            if (l.Route.Highway?.Has(s + 1) == true) continue;
            Frame a = l.Path.At(s), b = l.Path.At(s + 2.05f);
            float h = l.Route.RoadHalf(s), wide = StreetLayout.FacadeX(l.Route.DistrictAt(s)) + .6f;
            bool lines = !l.Route.Junctions.Any(j => Math.Abs(s + 1 - j.S) < j.Extent + 4);
            Strip(a, b, -h, h, -h, h, .01f, road, Kind.Road, h, lines ? 1 : 0, 1);
            foreach (int side in (int[])[-1, 1])
            {
                if (l.Route.Opening(s + 1, side)) continue;
                Frame c = l.Path.Beside(s, side), d = l.Path.Beside(s + 2.05f, side);
                Strip(c, d, h * side, wide * side, h * side, wide * side, StreetLayout.KerbHeight, pave, Kind.Pavement);
            }
        }
        for (int s = 40; s < Route.SeafrontTo; s += 4) Strip(l.Path.At(s), l.Path.At(s + 4.1f), -2.25f, 2.25f, -2.25f, 2.25f, .012f, road, Kind.Road, 2.25f, 0, 1);
        foreach (var j in l.Route.Junctions)
        {
            var f = l.Path.At(j.S);
            const float Far = 64;
            Vector3 mid = Flat(f.Pos), right = Flat(f.Right), ahead = Flat(f.Forward);
            foreach (int side in (int[])[-1, 1])
                if (j.Opens(side) || j.Turn != Turn.None)
                    Face(mid + right * (side * 2) - ahead * Junction.RoadHalf + Vector3.UnitY * .006f, right * (side * Far), ahead * (2 * Junction.RoadHalf), road, Kind.Road, Junction.RoadHalf);
        }
        // The terminus: tarmac with its platforms, the promenade, and the harbour.
        var o = l.Path.At(0);
        void Area(float x0, float x1, float s0, float s1, float y, Vector3 rgb, Kind kind) => Face(Flat(o.At(x0, 0, s0)) + Vector3.UnitY * y, Flat(o.Right) * (x1 - x0), Flat(o.Forward) * (s1 - s0), rgb, kind);
        Area(StreetLayout.TerminusLeft, StreetLayout.PromenadeFrom, StreetLayout.TerminusBack, Route.SeafrontTo, .004f, road, Kind.Road);
        Area(-60, 80, StreetLayout.QuayS + 4, Route.SeafrontTo, .002f, road, Kind.Road);
        for (int i = 0; i < Terminus.Bays; i++) Area(Terminus.Rear(i), Terminus.Kerb(i), Terminus.From(i), Terminus.To(i), StreetLayout.KerbHeight, pave, Kind.Pavement);
        for (float s = Terminus.To(Terminus.Bays - 1); s < Terminus.Front; s += 2) Area(StreetLayout.TerminusLeft, Terminus.Forecourt(s), s, s + 2, StreetLayout.KerbHeight, pave, Kind.Pavement);
        // Round the block behind the platforms.
        Vector2[] w = Terminus.BlockWalls, k = Terminus.BlockKerb;
        void Side(Vector2 a, Vector2 b, Vector2 c) { Vector3 P(Vector2 q) => Flat(o.At(q.X, 0, q.Y)) + Vector3.UnitY * StreetLayout.KerbHeight; Face(P(a), P(b) - P(a), P(c) - P(a), pave, Kind.Pavement); }
        Side(k[0], new(k[0].X, k[1].Y), new(w[0].X, k[0].Y)); Side(w[1], w[2], k[1]); Side(k[5], new(k[5].X, w[2].Y), new(w[3].X, k[5].Y)); Side(k[0], k[5], new(k[0].X, w[0].Y));
        foreach (var p in StreetLayout.Passages) Area(p.X0, p.X1, p.Y0, p.Y1, StreetLayout.KerbHeight, pave, Kind.Pavement);
        Area(StreetLayout.PromenadeFrom, StreetLayout.QuayX, StreetLayout.TerminusBack, StreetLayout.QuayS + 4, StreetLayout.KerbHeight, pave, Kind.Pavement);
        Area(StreetLayout.QuayX, 300, -260, StreetLayout.QuayS, -.4f, new(.02f, .03f, .045f), Kind.Water);
    }

    private static void Module(StreetLayout l, Placement m, float ground)
    {
        var at = m.Pos - Vector3.UnitY * ground;
        var across = Vector3.Cross(Vector3.UnitY, m.Facing);
        string n = m.Module;
        bool dark = l.Route.Happenings.Count > 0 && l.Route.Happenings.Any(h => h.Kind == HappeningKind.Dark && Vector3.Distance(l.Path.At(h.S).Pos, m.Pos) < Happening.DarkHalf);
        void Front(Kind kind, float height, Vector3 rgb, float a = 0, float b = 0, float c = 0)
            => Face(at - across * (StreetLayout.BayWidth / 2 * m.Scale.X), across * (StreetLayout.BayWidth * m.Scale.X), Vector3.UnitY * (height * m.Scale.Y), rgb, kind, a, b, c);
        void Box(Vector3 centre, float x, float y, float z, Vector3 rgb, Kind kind = Kind.Plain, float a = 0)
        {
            Vector3 i = across * x, j = Vector3.UnitY * y, k = m.Facing * z;
            Face(centre - i - j + k, 2 * i, 2 * j, rgb, kind, a); Face(centre - i - j - k, 2 * i, 2 * j, rgb, kind, a);
            Face(centre - i - j - k, 2 * k, 2 * j, rgb, kind, a); Face(centre + i - j - k, 2 * k, 2 * j, rgb, kind, a);
            Face(centre - i + j - k, 2 * i, 2 * k, rgb, kind, a);
        }
        if (n.StartsWith("tl_floor") || n.StartsWith("wl_floor") || n is "tl_oriel" or "tl_stair_tower")
        {
            // Whoever is at home here is at home in the game: the same sum over the seed of the module.
            ulong h = Hash.Mix((ulong)m.Seed * 31 + 6);
            bool lit = !dark && (int)(h / 1000 % 100) < m.LitPercent;
            float style = n switch { "tl_floor_b" or "tl_floor_b_clear" or "wl_floor_b" or "wl_floor_b_clear" => 1, "tl_floor_d" => 2, "tl_floor_e" => 3, "tl_floor_f" => 4, "tl_stair_tower" => 5, _ => 0 };
            Front(Kind.Floor, 3.2f, Paints[m.Palette], style, lit ? 1 : 0, h % 1000 / 1000f);
        }
        else if (n is "tl_ground_shop" or "wl_ground_b" || n.StartsWith("shop_") && n != "shop_conv_door")
        {
            float bays = n == "shop_conv" ? 2 : 1;
            var across2 = across * (StreetLayout.BayWidth * bays);
            Face(at - across2 / 2, across2, Vector3.UnitY * StreetLayout.GroundHeight, new(.42f, .36f, .30f), Kind.Shop, bays, dark ? 0 : 1, m.Seed % 1000 / 1000f);
            if (!dark) Light(at + m.Facing * .8f + Vector3.UnitY * 1.7f, 3, bays, m.Seed % 100 < 45 ? 0 : 1);
            if (n == "tl_ground_shop") Face(at - across * 1.45f + Vector3.UnitY * 2.78f, across * 2.9f, m.Facing * .95f - Vector3.UnitY * .28f, new(.34f, .06f, .045f), Kind.Plain);
        }
        else if (n is "tl_ground_shutter" or "wl_ground_a") Front(Kind.Shutter, StreetLayout.GroundHeight, new(.30f, .31f, .32f));
        else if (n == "tl_ground_stair" || Stairway.Is(n)) Front(Kind.Door, StreetLayout.GroundHeight, Paints[m.Palette] * .8f, 0, dark ? 0 : 1);
        else if (n == "tl_canopy") Box(at + m.Facing * .7f + Vector3.UnitY * 3.45f, 1.5f, .08f, .7f, new(.22f, .21f, .20f));
        else if (n is "tl_roof_hut" or "tl_roof_tank") Box(at - m.Facing * 2.4f + Vector3.UnitY * 1.2f, 1.1f, 1.2f, 1.1f, new(.25f, .24f, .23f));
        else if (n == "lamp")
        {
            Box(at + Vector3.UnitY * 3.4f, .05f, 3.4f, .05f, new(.10f, .10f, .10f));
            Box(at + m.Facing * .6f + Vector3.UnitY * 6.95f, .04f, .04f, .7f, new(.10f, .10f, .10f));
            if (m.LitPercent > 0 && !dark) Box(at + m.Facing * 1.25f + Vector3.UnitY * 6.9f, .12f, .05f, .30f, new(1, .52f, .14f), Kind.Glow, 9);
        }
        else if (n == "shelter")
        {
            Box(at - m.Facing * .52f + Vector3.UnitY * 2.54f, 3, .06f, .58f, new(.08f, .16f, .13f));
            Face(at - across * 2.7f - m.Facing * .52f + Vector3.UnitY * 2.44f, across * 5.4f, m.Facing * .08f, new(1, .86f, .66f), Kind.Glow, 5);
            Face(at - across * 2.28f - m.Facing * .9f + Vector3.UnitY * .4f, across * 1.2f, Vector3.UnitY * 1.8f, m.Seed / 6 % 2 == 0 ? new(.06f, .42f, .36f) : new(.18f, .16f, .52f), Kind.Glow, .8f);
            Light(at - m.Facing * .4f + Vector3.UnitY * 2.3f, 4, 1, 0);
        }
        else if (n.StartsWith("bed_"))
        {
            // The white wall of a flower bed, and what grows in it.
            var (hx, hz) = n switch { "bed_long" => (3.2f, 1.15f), "bed_round" => (1.45f, 1.45f), _ => (1.2f, .75f) };
            Box(at + Vector3.UnitY * .23f, hx * m.Scale.X, .23f, hz * m.Scale.X, new(.36f, .36f, .34f)); Box(at + Vector3.UnitY * .6f, (hx - .35f) * m.Scale.X, .16f, (hz - .35f) * m.Scale.X, new(.022f, .045f, .022f));
            foreach (float x in n == "bed_long" ? (float[])[-1.6f, 1.7f] : [0])
                foreach (var d in (Vector3[])[across, m.Facing, Vector3.Normalize(across + m.Facing), Vector3.Normalize(across - m.Facing)])
                    Face(at + across * x + Vector3.UnitY * 2.6f, d * 1.2f + Vector3.UnitY * 1.3f, -d * 1.2f + Vector3.UnitY * 1.3f, new(.022f, .050f, .022f), Kind.Plain);
        }
        else if (n == "st_tree")
        {
            // Crossed diamonds for the crown: enough at the distance of a passing bus.
            foreach (var (y, w, h) in ((float, float, float)[])[(2.5f, 1.7f, 2.2f), (3.5f, 1.2f, 1.9f)])
                foreach (var d in (Vector3[])[across, m.Facing, Vector3.Normalize(across + m.Facing), Vector3.Normalize(across - m.Facing)])
                    Face(at + Vector3.UnitY * y * m.Scale.Y, d * (w * m.Scale.X / 2) + Vector3.UnitY * (h / 2), -d * (w * m.Scale.X / 2) + Vector3.UnitY * (h / 2), new(.022f, .050f, .022f), Kind.Plain);
        }
        else if (n.StartsWith("ped"))
        {
            var cloth = Paints[m.Seed % 7] * (.18f + m.Seed % 5 * .06f);
            Box(at + Vector3.UnitY * .8f, .19f, .8f, .12f, cloth); Box(at + Vector3.UnitY * 1.64f, .09f, .1f, .09f, new(.30f, .20f, .15f));
            if (n.StartsWith("ped_umbrella")) Face(at + new Vector3(-.6f, 2.02f, -.6f), new(1.2f, 0, 0), new(0, 0, 1.2f), Paints[m.Seed / 7 % 7] * .35f, Kind.Umbrella);
        }
        else if (n == "works_barrier") Box(at + Vector3.UnitY * .5f, .75f, .46f, .05f, new(.5f, .06f, .04f));
        else if (n is "queue_rail" or "kerb_rail" or "quay_rail") Box(at + Vector3.UnitY * .98f, n == "kerb_rail" ? 1 : 1.5f, .03f, .03f, new(.22f, .23f, .23f));
        else if (n.StartsWith("signal")) Box(at + Vector3.UnitY * 1.9f, .06f, 1.9f, .06f, new(.12f, .12f, .12f));
    }

    private static void Mass(Mass m, float ground)
    {
        var tint = Paints[m.Palette] * .55f;
        Vector3 back = m.Inward * m.Depth, a = m.A with { Y = m.Bottom - ground }, b = m.B with { Y = m.Bottom - ground }, up = Vector3.UnitY * (m.Top - m.Bottom);
        if (!m.OpenA) Face(a, back, up, tint, Kind.Plain);
        if (!m.OpenB) Face(b, back, up, tint, Kind.Plain);
        Face(a + up, b - a, back, new(.10f, .10f, .10f), Kind.Plain);
        Face(a + back, b - a, up, tint * .6f, Kind.Plain);
    }

    private static void Sign(StreetLayout l, Sign g, float ground)
    {
        bool dark = l.Route.Dark(g.S);
        var c = g.Centre - Vector3.UnitY * ground;
        foreach (int side in g.Kind == SignKind.Fascia ? (int[])[1] : [1, -1])
        {
            Vector3 u = g.Across * (g.W * side), v = Vector3.UnitY * g.H;
            Face(c + g.Normal * (.11f * side) - u / 2 - v / 2, u, v, Vector3.One, g.Vertical ? Kind.BladeSign : Kind.WideSign, g.Cell, dark ? .02f : 1, g.Flicker ? 1 : 0);
        }
        Vector3 w = g.Across * (g.W + .06f), t = Vector3.UnitY * (g.H + .06f), body = new(.035f, .035f, .04f);
        Face(c - w / 2 - t / 2, w, t, body, Kind.Plain, 1); Face(c - w / 2 + t / 2 - g.Normal * .1f, w, g.Normal * .2f, body, Kind.Plain, 1); Face(c - w / 2 - t / 2 - g.Normal * .1f, g.Normal * .2f, t, body, Kind.Plain, 1);
        if (!dark) Light(c + (g.Kind == SignKind.Fascia ? g.Normal * .6f : Vector3.Zero), g.Vertical ? 1 : 2, g.W * g.H, g.Cell);
    }

    private static void Tower(Tower t)
    {
        Vector3 up = Vector3.UnitY * t.H, x = Vector3.UnitX * t.W, z = Vector3.UnitZ * t.D, o = t.Pos with { Y = 0 } - x / 2 - z / 2;
        foreach (var (p, u) in ((Vector3, Vector3)[])[(o, x), (o + z, x), (o, z), (o + x, z)]) Face(p, u, up, new(.05f, .05f, .06f), Kind.Tower, t.Seed / 10000f);
        Face(o + up, x, z, new(.03f), Kind.Plain);
    }

    private static string Facts(StreetLayout l)
    {
        var j = new StringBuilder();
        void Text(string s) => j.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
        j.Append("{\"seed\":").Append(l.Seed).Append(",\"number\":"); Text(l.Route.Number);
        j.Append(",\"destination\":"); Text(l.Route.Destination);
        j.Append(",\"length\":").Append(l.Route.Length).Append(",\"houses\":").Append(l.Plots.Count).Append(",\"signs\":").Append(l.Signs.Count).Append(",\"shops\":").Append(l.Shops.Count);
        j.Append(",\"turns\":").Append(l.Route.Junctions.Count(x => x.Turn != Turn.None)).Append(",\"print\":"); Text(l.Fingerprint().ToString());
        if (l.Route.Highway is { HasTunnel: true } h) j.Append(",\"tunnel\":[").Append(h.TunnelFrom).Append(',').Append(h.TunnelTo).Append(']');
        j.Append(",\"stops\":[").AppendJoin(',', l.Route.Stops.Select(s => $"{{\"at\":{(int)s.S},\"name\":\"{s.Name}\",\"english\":\"{s.English}\"}}")).Append(']');
        j.Append(",\"events\":[").AppendJoin(',', l.Route.Happenings.Select(h => $"{{\"at\":{(int)h.S},\"kind\":\"{h.Kind}\"}}")).Append("]}");
        return j.ToString();
    }
}
