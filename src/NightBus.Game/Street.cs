using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;

namespace NightBus.Game;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct Vtx : IVertexType
{
    public Vector3 Pos, Normal;
    public Vector2 Uv;
    public Color Tint;
    public HalfVector4 Light;   // rgb neon, w sodium: kept apart so both sliders work on baked light
    public HalfVector4 Fx;      // meaning depends on the technique, see the shaders

    public static readonly VertexDeclaration Declaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(32, VertexElementFormat.Color, VertexElementUsage.Color, 0),
        new VertexElement(36, VertexElementFormat.HalfVector4, VertexElementUsage.TextureCoordinate, 1),
        new VertexElement(44, VertexElementFormat.HalfVector4, VertexElementUsage.TextureCoordinate, 2));
    readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
}

/// <summary>A light: baked into nearby vertices, streaked on the road and given a halo in the fog.</summary>
public readonly record struct Emitter(Vector3 Pos, Vector3 Normal, Vector3 Neon, float Sodium, float Size, float S);

public sealed record Batch(string Technique, string Texture, VertexBuffer Vb, int Triangles);

/// <summary>Turns a layout into vertex buffers. Everything is static, so light is baked per vertex on the CPU.</summary>
public sealed class Street : IDisposable
{
    public List<Batch> Batches { get; } = [];
    public List<Emitter> Emitters { get; } = [];
    public int Triangles => Batches.Sum(b => b.Triangles);

    private readonly StreetLayout _l;
    private readonly Assets _a;
    private readonly Dictionary<(string Tech, string Tex), List<Vtx>> _out = [];

    // Faded paint colours of the period.
    private static readonly Vector3[] Paint =
    [
        new(.62f, .56f, .44f), new(.42f, .54f, .46f), new(.62f, .44f, .40f), new(.52f, .52f, .50f),
        new(.40f, .48f, .56f), new(.64f, .60f, .52f), new(.55f, .46f, .34f),
    ];

    private static (string Tech, string Tex) Shade(string mat) => mat switch
    {
        "window" => ("Window", "plaster"),
        "shop" => ("Shop", "plaster"),
        "wall" => ("Surface", "plaster"),
        "tile" => ("Surface", "tiles"),
        "shutter" => ("Surface", "shutter"),
        _ => ("Surface", "concrete"),
    };

    public Street(GraphicsDevice gd, StreetLayout layout, Assets assets)
    {
        (_l, _a) = (layout, assets);
        CollectEmitters();
        var bySection = Emitters.ToLookup(e => (int)(e.S / 10));
        Emitter[] Near(float s) => [.. Enumerable.Range((int)(s / 10) - 2, 5).SelectMany(k => bySection[k])];

        // Bake in parallel, then merge in a fixed order.
        var jobs = new List<Action<Dictionary<(string, string), List<Vtx>>>>();
        foreach (var m in _l.Modules) jobs.Add(o => Module(o, m, Near(SectionOf(m.Pos))));
        for (int s = 0; s < StreetLayout.Length - 1; s += 5) { int s0 = s; jobs.Add(o => Ground(o, s0, Near(s0 + 2.5f))); }
        foreach (var p in _l.Plots) jobs.Add(o => PartyWalls(o, p, Near(p.Mid)));
        foreach (var a in _l.Alleys) jobs.Add(o => AlleyWalls(o, a, Near(a.S)));
        foreach (var g in _l.Signs) jobs.Add(o => SignPanel(o, g, Near(g.S)));
        jobs.Add(Wires);
        jobs.Add(Skyline);
        var done = new Dictionary<(string, string), List<Vtx>>[jobs.Count];
        Parallel.For(0, jobs.Count, i => jobs[i](done[i] = []));
        foreach (var d in done)
            foreach (var (k, v) in d)
                (CollectionsMarshal.GetValueRefOrAddDefault(_out, k, out _) ??= []).AddRange(v);

        foreach (var ((tech, tex), v) in _out.OrderBy(x => x.Key.Tech).ThenBy(x => x.Key.Tex))
        {
            var vb = new VertexBuffer(gd, Vtx.Declaration, v.Count, BufferUsage.WriteOnly);
            vb.SetData(v.ToArray());
            Batches.Add(new(tech, tex, vb, v.Count / 3));
        }
        _out.Clear();
    }

    private float SectionOf(Vector3 p)
    {
        // The street is close to straight, so walking the centre line in 5 m steps is precise enough for culling lights.
        float best = 0, bd = float.MaxValue;
        for (int s = 0; s <= StreetLayout.Length; s += 5)
        {
            var c = _l.Path.At(s).Pos;
            float d = (c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z);
            if (d < bd) (bd, best) = (d, s);
        }
        return best;
    }

    private void CollectEmitters()
    {
        foreach (var l in _l.Lamps.Where(l => l.Lit))
            Emitters.Add(new(l.Pos, -Vector3.UnitY, Vector3.Zero, 20, 0.22f, l.S));
        foreach (var g in _l.Signs)
        {
            var info = _a.Signs[g.Vertical ? "vertical" : "horizontal"][g.Cell];
            var c = new Vector3(info.Light[0], info.Light[1], info.Light[2]) * (info.Neon ? 9f : 2.6f);
            float area = g.W * g.H;
            // Tall blades light the wall along their whole height, so split them into two sources.
            if (g.Vertical)
                foreach (float k in (float[])[-.25f, .25f])
                    Emitters.Add(new(g.Centre + Vector3.UnitY * g.H * k, Vector3.Zero, c * area / 2, 0, MathF.Sqrt(area / 2) / 2, g.S));
            else
                Emitters.Add(new(g.Centre + (g.Kind == SignKind.Fascia ? g.Normal * .15f : Vector3.Zero),
                    g.Kind == SignKind.Fascia ? g.Normal : Vector3.Zero, c * area, 0, MathF.Sqrt(area) / 2, g.S));
        }
        foreach (var m in _l.Modules)
        {
            if (m.Module is not ("tl_ground_shop" or "wl_ground_b" or "tl_ground_stair")) continue;
            float k = m.Module == "tl_ground_shop" ? 3.4f : m.Module == "wl_ground_b" ? 1.6f : .7f;
            var c = m.Seed % 100 < 45 ? new Vector3(1, .74f, .44f) : new Vector3(.75f, .95f, .85f);
            Emitters.Add(new(m.Pos + m.Facing * .3f + Vector3.UnitY * 1.7f, m.Facing, c * k, 0, .9f, SectionOf(m.Pos)));
        }
        foreach (var a in _l.Alleys)
        {
            var f = _l.Path.At(a.S);
            float x = StreetLayout.FacadeX(District.Walled);
            Emitters.Add(new(f.At((x + 3.5f) * a.Side, 2.9f), Vector3.Zero, new Vector3(1, .55f, .22f) * 2.2f, 0, .15f, a.S));
            Emitters.Add(new(f.At((x + a.Depth - 1.5f) * a.Side, 3.4f), Vector3.Zero, new Vector3(.45f, 1, .75f) * 3.2f, 0, .2f, a.S));
        }
    }

    private static HalfVector4 Bake(Vector3 p, Vector3 n, Emitter[] near)
    {
        Vector3 rgb = default;
        float sodium = 0;
        foreach (var e in near)
        {
            var d = e.Pos - p;
            float d2 = d.LengthSquared();
            if (d2 > 24 * 24) continue;
            float len = MathF.Sqrt(d2) + 1e-4f;
            float facing = Math.Max(0, Vector3.Dot(n, d) / len * .85f + .15f);
            if (e.Normal != Vector3.Zero) facing *= Math.Clamp(-Vector3.Dot(e.Normal, d) / len * .8f + .25f, 0, 1);
            float edge = 1 - d2 / (24 * 24);
            float w = facing * edge * edge / (d2 + .5f + e.Size * e.Size);
            rgb += e.Neon * w;
            sodium += e.Sodium * w;
        }
        return new HalfVector4(rgb.X * .42f, rgb.Y * .42f, rgb.Z * .42f, sodium);
    }

    private static Color Tint(Vector3 c) => new(c.X, c.Y, c.Z);

    private static List<Vtx> List(Dictionary<(string, string), List<Vtx>> o, string tech, string tex)
        => CollectionsMarshal.GetValueRefOrAddDefault(o, (tech, tex), out _) ??= [];

    private void Module(Dictionary<(string, string), List<Vtx>> o, Placement m, Emitter[] near)
    {
        var across = Vector3.Cross(Vector3.UnitY, m.Facing);
        foreach (var part in _a.Modules[m.Module])
        {
            var (tech, tex) = Shade(part.Material);
            var list = List(o, tech, tex);
            var color = part.Material is "wall" or "tile" ? Paint[m.Palette] : part.Color;
            ulong h = Hash.Mix((ulong)m.Seed * 31 + (ulong)part.Material.Length);
            float seed = h % 1000 / 1000f;
            Vector4 fx = part.Material switch
            {
                // Late at night most homes are dark; tl_floor_c and wl_floor_c share one answer for both panes.
                "window" => new((int)(h / 1000 % 100) < m.LitPercent ? .55f + seed * .5f : 0, seed, 0, 0),
                "shop" => new(m.Module == "tl_ground_stair" ? .35f : m.Module == "wl_ground_b" ? .75f : 1.15f, seed, 0, 0),
                "em_sodium" => new(m.LitPercent > 0 ? 7f : 0, 0, 0, 1),
                "em_white" or "em_warm" => new(4.5f, 0, 0, 0),
                "em_red" => new(5, 0, 0, 0),
                _ => default,
            };
            for (int i = 0; i < part.Pos.Length; i++)
            {
                Vector3 q = part.Pos[i] * m.Scale, n = part.Normal[i];
                var p = m.Pos + across * q.X + Vector3.UnitY * q.Y + m.Facing * q.Z;
                var wn = across * n.X + Vector3.UnitY * n.Y + m.Facing * n.Z;
                list.Add(new Vtx { Pos = p, Normal = wn, Uv = part.Uv[i], Tint = Tint(color), Light = Bake(p, wn, near), Fx = new HalfVector4(fx.X, fx.Y, fx.Z, fx.W) });
            }
        }
    }

    private static void Quad(List<Vtx> list, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud,
        Vector3 n, Vector3 tint, Vector4 fx, Emitter[] near)
    {
        Vtx V(Vector3 p, Vector2 u) => new() { Pos = p, Normal = n, Uv = u, Tint = Tint(tint), Light = Bake(p, n, near), Fx = new HalfVector4(fx.X, fx.Y, fx.Z, fx.W) };
        Vtx va = V(a, ua), vb = V(b, ub), vc = V(c, uc), vd = V(d, ud);
        list.Add(va); list.Add(vb); list.Add(vc); list.Add(va); list.Add(vc); list.Add(vd);
    }

    /// <summary>Carriageway, kerbs and pavements for five metres of street.</summary>
    private void Ground(Dictionary<(string, string), List<Vtx>> o, int from, Emitter[] near)
    {
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "concrete");
        for (int s = from; s < Math.Min(from + 5, StreetLayout.Length - 1); s++)
        {
            Frame f0 = _l.Path.At(s), f1 = _l.Path.At(s + 1);
            float h0 = StreetLayout.RoadHalf(s), h1 = StreetLayout.RoadHalf(s + 1);
            var n = Vector3.Normalize(new Vector3(-f0.Forward.X * f0.Grade, 1, -f0.Forward.Z * f0.Grade));
            void Strip(List<Vtx> list, float a0, float a1, float b0, float b1, float y, Vector3 tint, Vector4 fx) =>
                Quad(list, f0.At(a0, y), f0.At(b0, y), f1.At(b1, y), f1.At(a1, y), new(a0, s), new(b0, s), new(b1, s + 1), new(a1, s + 1), n, tint, fx, near);
            const int N = 6;
            for (int i = 0; i < N; i++)
            {
                float a = i * 2f / N - 1, b = (i + 1) * 2f / N - 1;
                Strip(road, a * h0, a * h1, b * h0, b * h1, 0, new(.85f), new(1, h0, 0, 1));
            }
            float outer = StreetLayout.FacadeX(StreetLayout.DistrictAt(s)) + .6f;
            foreach (int side in (int[])[-1, 1])
            {
                float k = StreetLayout.KerbHeight;
                Quad(pave, f0.At(h0 * side, 0), f1.At(h1 * side, 0), f1.At(h1 * side, k), f0.At(h0 * side, k), new(s, 0), new(s + 1, 0), new(s + 1, k), new(s, k),
                    f0.Right * -side, new(.55f), new(.3f, 99, 0, 0), near);
                for (int i = 0; i < 3; i++)
                {
                    float t0 = i / 3f, t1 = (i + 1) / 3f;
                    Strip(pave, side * (h0 + (outer - h0) * t0), side * (h1 + (outer - h1) * t0), side * (h0 + (outer - h0) * t1), side * (h1 + (outer - h1) * t1), k,
                        new(.30f, .29f, .28f), new(.6f, 99, 0, 0));
                }
            }
        }
    }

    /// <summary>Blank flank walls and roofs, visible wherever a neighbour is lower.</summary>
    private void PartyWalls(Dictionary<(string, string), List<Vtx>> o, Plot p, Emitter[] near)
    {
        const float Depth = 11;
        var list = List(o, "Surface", "concrete");
        var f = _l.Path.At(p.Mid);
        float x = StreetLayout.FacadeX(p.District);
        var tint = Paint[p.Palette] * .7f;
        foreach (int end in (int[])[-1, 1])
        {
            float z = end * (p.Width / 2 - .02f);
            for (float y = p.BaseY - .5f; y < p.Top; y += 3)
            {
                float y1 = Math.Min(y + 3, p.Top);
                Vector3 A = f.At(x * p.Side, 0, z) with { Y = y }, B = f.At((x + Depth) * p.Side, 0, z) with { Y = y };
                Quad(list, A, B, B with { Y = y1 }, A with { Y = y1 }, new(0, y), new(Depth, y), new(Depth, y1), new(0, y1), f.Forward * end, tint, default, near);
            }
        }
        Vector3 a = f.At(x * p.Side, 0, -p.Width / 2) with { Y = p.Top }, b = f.At(x * p.Side, 0, p.Width / 2) with { Y = p.Top };
        Quad(list, a, b, b + f.Right * p.Side * Depth, a + f.Right * p.Side * Depth, new(0, 0), new(p.Width, 0), new(p.Width, Depth), new(0, Depth), Vector3.UnitY, new(.3f), default, near);
    }

    private void AlleyWalls(Dictionary<(string, string), List<Vtx>> o, Alley a, Emitter[] near)
    {
        var list = List(o, "Surface", "concrete");
        var ground = List(o, "Road", "concrete");
        var f = _l.Path.At(a.S);
        float x0 = StreetLayout.FacadeX(District.Walled), h = a.Width / 2;
        for (float d = 0; d < a.Depth; d += 1.5f)
        {
            float d1 = Math.Min(d + 1.5f, a.Depth);
            Vector3 P(float dd, float y, float z) => f.At((x0 + dd) * a.Side, y, z);
            for (float y = -.5f; y < 12; y += 2.5f)
                foreach (int e in (int[])[-1, 1])
                    Quad(list, P(d, y, h * e), P(d1, y, h * e), P(d1, y + 2.5f, h * e), P(d, y + 2.5f, h * e), new(d, y), new(d1, y), new(d1, y + 2.5f), new(d, y + 2.5f),
                        f.Forward * -e, new(.42f, .44f, .40f), default, near);
            Quad(ground, P(d, .14f, -h), P(d1, .14f, -h), P(d1, .14f, h), P(d, .14f, h), new(d, 0), new(d1, 0), new(d1, a.Width), new(d, a.Width), Vector3.UnitY, new(.28f), new(.9f, 99, 0, 0), near);
        }
        var back = f.At((x0 + a.Depth) * a.Side, 0);
        for (float y = -.5f; y < 12; y += 2.5f)
            Quad(list, back + f.Forward * -h + Vector3.UnitY * y, back + f.Forward * h + Vector3.UnitY * y, back + f.Forward * h + Vector3.UnitY * (y + 2.5f), back + f.Forward * -h + Vector3.UnitY * (y + 2.5f),
                new(0, y), new(a.Width, y), new(a.Width, y + 2.5f), new(0, y + 2.5f), f.Right * -a.Side, new(.4f), default, near);
        // The bare bulbs themselves.
        foreach (var e in near.Where(e => e.S == a.S && e.Size is .15f or .2f))
            Box(list, e.Pos, f.Forward, Vector3.UnitY, f.Right, new(.07f, .09f, .07f), e.Neon / 3, new(6, 0, 0, 0), near);
    }

    private static void Box(List<Vtx> list, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, Vector3 half, Vector3 tint, Vector4 fx, Emitter[] near)
    {
        Vector3[] axes = [ax * half.X, ay * half.Y, az * half.Z];
        for (int i = 0; i < 3; i++)
            foreach (int s in (int[])[-1, 1])
            {
                Vector3 n = axes[i] * s, u = axes[(i + 1) % 3], v = axes[(i + 2) % 3];
                Quad(list, c + n - u - v, c + n + u - v, c + n + u + v, c + n - u + v, new(0, 0), new(u.Length() * 2, 0), new(u.Length() * 2, v.Length() * 2), new(0, v.Length() * 2),
                    Vector3.Normalize(n), tint, fx, near);
            }
    }

    private void SignPanel(Dictionary<(string, string), List<Vtx>> o, Sign g, Emitter[] near)
    {
        var info = _a.Signs[g.Vertical ? "vertical" : "horizontal"][g.Cell];
        var list = List(o, "Sign", g.Vertical ? "signs_v" : "signs_h");
        int cols = g.Vertical ? 8 : 2;
        var cell = g.Vertical ? new Vector2(1 / 8f, .5f) : new Vector2(.5f, 1 / 8f);
        var uv = new Vector2(g.Cell % cols, g.Cell / cols) * cell;
        var fx = new Vector4(info.Neon ? 5.5f : 1.35f, g.Cell / 17f + g.S * .01f, g.Flicker ? 1 : 0, 0);
        const float T = .11f;
        foreach (int s in g.Kind == SignKind.Fascia ? (int[])[1] : [1, -1])
        {
            Vector3 c = g.Centre + g.Normal * T * s, u = g.Across * (g.W / 2 * s), v = Vector3.UnitY * (g.H / 2);
            Quad(list, c - u - v, c + u - v, c + u + v, c - u + v, uv + new Vector2(0, cell.Y), uv + cell, uv + new Vector2(cell.X, 0), uv, g.Normal * s, Vector3.One, fx, near);
        }
        var body = List(o, "Surface", "concrete");
        Vector3 dark = new(.10f, .10f, .11f);
        Box(body, g.Centre, g.Across, Vector3.UnitY, g.Normal, new(g.W / 2 + .03f, g.H / 2 + .03f, T * .9f), dark, default, near);
        if (g.Kind == SignKind.Fascia) return;
        // Steel brackets back to the wall, and a stay cable for the long ones.
        float facade = StreetLayout.FacadeX(StreetLayout.DistrictAt(g.S)) * g.Side;
        var f = _l.Path.At(g.S);
        float inner = g.X + g.W / 2 * g.Side, reach = Math.Abs(facade - inner);
        foreach (float k in (float[])[-.4f, .4f])
            Box(body, g.Centre + f.Right * (g.Side * (g.W / 2 + reach / 2)) + Vector3.UnitY * (g.H * k), f.Right, Vector3.UnitY, f.Forward, new(reach / 2, .03f, .03f), dark * 1.5f, default, near);
        if (g.W > 3)
            Line(body, g.Centre + f.Right * (-g.Side * g.W * .4f) + Vector3.UnitY * g.H / 2, f.At(facade, g.Y + 2.2f) with { Y = g.Centre.Y + 2.2f }, .012f, dark);
    }

    private static void Line(List<Vtx> list, Vector3 a, Vector3 b, float r, Vector3 tint)
    {
        var d = Vector3.Normalize(b - a);
        var u = Vector3.Normalize(Vector3.Cross(d, Math.Abs(d.Y) > .9f ? Vector3.UnitX : Vector3.UnitY)) * r;
        var v = Vector3.Cross(d, u);
        foreach (var w in (Vector3[])[u, v])
            Quad(list, a - w, a + w, b + w, b - w, default, default, default, default, Vector3.UnitY, tint, default, []);
    }

    private void Wires(Dictionary<(string, string), List<Vtx>> o)
    {
        var list = List(o, "Surface", "concrete");
        foreach (var w in _l.Wires)
        {
            const int N = 10;
            Vector3 P(int i) { float t = i / (float)N; return Vector3.Lerp(w.A, w.B, t) - Vector3.UnitY * (w.Sag * 4 * t * (1 - t)); }
            for (int i = 0; i < N; i++) Line(list, P(i), P(i + 1), .013f, new(.03f));
        }
    }

    private void Skyline(Dictionary<(string, string), List<Vtx>> o)
    {
        var list = List(o, "Tower", "plaster");
        foreach (var t in _l.Towers)
        {
            float seed = t.Seed / 10000f;
            (Vector3 N, Vector3 U, float W)[] faces =
                [(Vector3.UnitX * t.W / 2, Vector3.UnitZ, t.D), (-Vector3.UnitX * t.W / 2, Vector3.UnitZ, t.D), (Vector3.UnitZ * t.D / 2, Vector3.UnitX, t.W), (-Vector3.UnitZ * t.D / 2, Vector3.UnitX, t.W)];
            foreach (var (n, u, w) in faces)
            {
                Vector3 c = t.Pos + n, h = u * w / 2, y = Vector3.UnitY * t.H;
                Quad(list, c - h, c + h, c + h + y, c - h + y, new(0, 0), new(w, 0), new(w, t.H), new(0, t.H), Vector3.Normalize(n), new(.4f), new(1, seed, 0, 0), []);
            }
        }
    }

    public void Dispose() { foreach (var b in Batches) b.Vb.Dispose(); }
}
