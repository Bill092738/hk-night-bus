using System.Numerics;
using T = NightBus.Core.Terminus;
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
public readonly record struct Emitter(Vector3 Pos, Vector3 Normal, Vector3 Neon, float Sodium, float Size, float S, int Signal = -1)
{
    /// <summary>How much of it shows as a halo and on the wet road, against the light it throws on walls.</summary>
    public float Shine { get; init; } = 1;
}

/// <summary>A drawn vehicle other than the player's own bus.</summary>
/// <summary>Anything that moves or is lit like the bus. For Module "walker", Person is an index into Cast.Street and Metres how far they have walked, or -1 standing.</summary>
public readonly record struct Vehicle(string Module, BusPose Pose, float Cabin, int Person = 0, float Metres = -1, bool Umbrella = false, Livery Livery = Livery.Red, string Blind = "dest", float Door = 0);

/// <summary>Triangles of one kind within one patch of the street, and the sphere around them.</summary>
public sealed record Batch(string Technique, string Texture, VertexBuffer Vb, int Triangles, Vector3 Centre, float Radius)
{
    /// <summary>For a door that slides: how far it goes, and which way.</summary>
    public Vector3 Slide { get; init; }
    /// <summary>For a door that turns: where its hinge is.</summary>
    public Vector3? Hinge { get; init; }
    /// <summary>Which of the doors on hinges it is, and how far it swings.</summary>
    public int Door { get; init; }
    public float Swing { get; init; }
    /// <summary>Drawn only while the room with the lock is there, or only while it is not.</summary>
    public bool? Unlocked { get; init; }
}

/// <summary>Turns a layout into vertex buffers. Everything is static, so light is baked per vertex on the CPU.</summary>
public sealed partial class Street : IDisposable
{
    public List<Batch> Batches { get; } = [];
    public List<Emitter> Emitters { get; } = [];
    /// <summary>Moving lights, refilled every frame. They streak and glow but are never baked.</summary>
    public List<Emitter> Moving { get; } = [];
    public IEnumerable<Emitter> AllEmitters => Emitters.Concat(Moving);
    public List<Vehicle> Parked { get; } = [];
    public ulong Seed => _l.Seed;
    public Frame Origin => _l.Path.At(0);
    /// <summary>Roof and awning edges that drip.</summary>
    public List<(Vector3 A, Vector3 B)> Eaves { get; } = [];
    public StreetPath Path => _l.Path;
    public Route Route => _l.Route;
    public int Triangles => Batches.Sum(b => b.Triangles);

    private readonly StreetLayout _l;
    private readonly Assets _a;
    private const float Patch = 32;
    private readonly Placement[] _stairs;
    private readonly Dictionary<(string Tech, string Tex, int X, int Z), List<Vtx>> _out = [];

    // Faded paint colours of the period.
    private static readonly Vector3[] Paints =
    [
        new(.62f, .56f, .44f), new(.42f, .54f, .46f), new(.62f, .44f, .40f), new(.52f, .52f, .50f),
        new(.40f, .48f, .56f), new(.64f, .60f, .52f), new(.55f, .46f, .34f),
    ];

    private static (string Tech, string Tex) Shade(string mat) => Materials.Of(mat);

    /// <summary>Runs on any thread; the buffers are filled by the loader's jobs, so the street can be drawn once those are done.</summary>
    public Street(GraphicsDevice gd, StreetLayout layout, Assets assets, Loader loader)
    {
        (_l, _a) = (layout, assets);
        CollectEmitters();
        CollectParked();
        _stairs = [.. _l.Modules.Where(m => Stairway.Is(m.Module))];
        var bySection = Emitters.Where(e => e.Signal < 0).ToLookup(e => (int)(e.S / 10));
        Emitter[] Near(float s) => [.. Enumerable.Range((int)(s / 10) - 2, 5).SelectMany(k => bySection[k])];

        // Twice in parallel: once for the shapes, which then block the light of the second round. Merged in a fixed order.
        var jobs = new List<Action<Dictionary<(string, string), List<Vtx>>>>();
        // The front of the locked room can be taken away: it casts its shadow with the others, but is drawn by itself.
        foreach (var m in _l.Modules) { bool apart = _l.Flats.Any(f => f.Plan.Keyed && f.Shut == m); jobs.Add(o => { if (!apart || _blockers == null) Module(o, m, Near(SectionOf(m.Pos))); }); }
        for (int s = Route.SeafrontTo; s < _l.Route.Length - 1; s += 4) { int s0 = s; jobs.Add(o => Ground(o, s0, Near(s0 + 2.5f))); }
        foreach (var j in _l.Route.Junctions)
            if (j.Turn != Turn.None) jobs.Add(o => Crossroads(o, j, Near(j.S)));
            else
                foreach (int side in (int[])[-1, 1])
                    if (j.Opens(side)) jobs.Add(o => SideStreet(o, j, side, Near(j.S)));
        jobs.Add(o => Terminus(o, Near));
        foreach (var p in StreetLayout.Passages) jobs.Add(o => LaneGround(o, p, Near((p.Y0 + p.Y1) / 2)));
        foreach (var b in _l.Bulbs) jobs.Add(o => WallLamp(o, b, Near(SectionOf(b.Pos))));
        if (_l.Route.Highway is { } way) Highway(jobs, way, Near);
        Bridges(jobs, Near);
        foreach (var m in _l.Markings) jobs.Add(o => Paint(o, m, Near(m.On is { } f ? SectionOf(f.At(m.X, 0, m.S)) : m.S)));
        foreach (var m in _l.Masses) jobs.Add(o => Building(o, m, Near(SectionOf((m.A + m.B) / 2))));
        foreach (var a in _l.Alleys) jobs.Add(o => AlleyWalls(o, a, Near(a.S)));
        foreach (var g in _l.Signs) jobs.Add(o => SignPanel(o, g, Near(g.S)));
        jobs.Add(Wires);
        jobs.Add(Skyline);
        var done = new Dictionary<(string, string), List<Vtx>>[jobs.Count];
        Parallel.For(0, jobs.Count, i => jobs[i](done[i] = []));
        _blockers = new([.. done.SelectMany(d => d).Where(x => x.Key.Item1 is "Surface" or "Window" or "Shop" || x.Key.Item2.StartsWith("who_"))
            .SelectMany(x => x.Value.Chunk(3)).Where(t => t[0].Fx.ToVector4().X <= 2).SelectMany(t => t).Select(v => v.Pos)]);
        Array.Clear(done); Loader.Tidy();        // the first pass was only for the shadows
        Parallel.For(0, jobs.Count, i => jobs[i](done[i] = []));
        foreach (var (leaf, slide) in _l.Doors) Apart(loader, gd, leaf, Near(SectionOf(leaf.Pos)), b => b with { Slide = slide });
        for (int i = 0; i < _l.Flats.Count; i++)
        {
            var f = _l.Flats[i]; int flat = i; var near = Near(SectionOf(f.Door.Pos));
            if (f.Plan.Keyed) { var front = new Room(gd, _a, f.Rooms, f.Rooms.Module + "_door", ["landing"], loader); Life = RoomLife.Read(_a.Path($"modules/{f.Rooms.Module}.json")); loader.Gpu(() => FrontDoor = front); }
            else Apart(loader, gd, f.Door, near, b => b with { Hinge = f.Door.Pos, Door = flat, Swing = Flat.Swing });
            if (f.Plan.Keyed) { Apart(loader, gd, f.Shut, near, b => b with { Unlocked = false }); Apart(loader, gd, f.Clear, near, b => b with { Unlocked = true }); }
        }
        _blockers = null;
        for (int job = 0; job < done.Length; job++)
        {
            foreach (var ((tech, tex), v) in done[job])
                for (int i = 0; i < v.Count;)
                {
                    // Runs of triangles in the same patch move together.
                    (int, int) At(int k) => ((int)MathF.Floor(v[k].Pos.X / Patch), (int)MathF.Floor(v[k].Pos.Z / Patch));
                    var (x, z) = At(i);
                    int end = i + 3;
                    while (end < v.Count && At(end) == (x, z)) end += 3;
                    (CollectionsMarshal.GetValueRefOrAddDefault(_out, (tech, tex, x, z), out _) ??= []).AddRange(CollectionsMarshal.AsSpan(v)[i..end]);
                    i = end;
                }
            done[job] = null!;                   // hundreds of megabytes on a long route
        }

        Loader.Tidy();
        foreach (var ((tech, tex, _, _), v) in _out.OrderBy(x => x.Key.Tech, StringComparer.Ordinal).ThenBy(x => x.Key.Tex, StringComparer.Ordinal))
        {
            var data = v.ToArray();
            Vector3 lo = v.Aggregate(new Vector3(float.MaxValue), (a, x) => Vector3.Min(a, x.Pos)), hi = v.Aggregate(new Vector3(float.MinValue), (a, x) => Vector3.Max(a, x.Pos));
            v.Clear(); v.TrimExcess();
            loader.Gpu(() =>
            {
                var vb = new VertexBuffer(gd, Vtx.Declaration, data.Length, BufferUsage.WriteOnly);
                vb.SetData(data);
                Batches.Add(new(tech, tex, vb, data.Length / 3, (lo + hi) / 2, (hi - lo).Length() / 2));
            });
        }
        _out.Clear();
    }

    /// <summary>Batches for one module alone.</summary>
    private void Apart(Loader loader, GraphicsDevice gd, Placement m, Emitter[] near, Func<Batch, Batch> how, List<Part>? model = null)
    {
        var parts = new Dictionary<(string, string), List<Vtx>>();
        Module(parts, m, near, model);
        foreach (var ((tech, tex), v) in parts)
        {
            var data = v.ToArray();
            Vector3 lo = v.Aggregate(new Vector3(float.MaxValue), (a, x) => Vector3.Min(a, x.Pos)), hi = v.Aggregate(new Vector3(float.MinValue), (a, x) => Vector3.Max(a, x.Pos));
            // A door may stand anywhere round its hinge.
            loader.Gpu(() => { var vb = new VertexBuffer(gd, Vtx.Declaration, data.Length, BufferUsage.WriteOnly); vb.SetData(data); Batches.Add(how(new(tech, tex, vb, data.Length / 3, (lo + hi) / 2, (hi - lo).Length() / 2 + 1.5f))); });
        }
    }

    /// <summary>The room with the lock is there, and its window is one.</summary>
    public bool Unlocked { get; private set; }
    public Room? Furnished { get; private set; }
    /// <summary>Its door can be seen before it is opened, so it is there from the beginning.</summary>
    public Room? FrontDoor { get; private set; }
    public RoomLife? Life { get; private set; }

    /// <summary>Read that room; any thread, while the street is being drawn. Its light is baked, so it needs nothing of the street.</summary>
    public void Unlock(Loader loader, GraphicsDevice gd)
    {
        foreach (var f in _l.Flats.Where(f => f.Plan.Keyed))
        {
            var room = new Room(gd, _a, f.Rooms, f.Rooms.Module, ["light0", "light1", "light2", "light3", .. Enumerable.Range(0, 8).Select(i => $"seen{i}")], loader);
            loader.Gpu(() => Furnished = room);
        }
        loader.Gpu(() => Unlocked = true);
    }

    /// <summary>Metres along the street nearest to a point, to a few centimetres.</summary>
    public float SectionAt(Vector3 p)
    {
        float s = SectionOf(p);
        for (int i = 0; i < 2; i++) { var f = _l.Path.At(s); s = Math.Clamp(s + Vector3.Dot(p - f.Pos, f.Forward), 0, _l.Route.Length); }
        return s;
    }

    private float SectionOf(Vector3 p)
    {
        // The street is close to straight, so walking the centre line in 5 m steps is precise enough for culling lights.
        float best = 0, bd = float.MaxValue;
        for (int s = 0; s <= _l.Route.Length; s += 5)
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
            Emitters.Add(new(l.Pos, -Vector3.UnitY, Vector3.Zero, 20 * l.Power, 0.22f, l.S));
        BridgeLights();
        foreach (var b in _l.Bulbs) Emitters.Add(new(b.Pos + b.Out * .08f - Vector3.UnitY * .1f, Vector3.Zero, b.Cold ? new Vector3(.62f, 1, .84f) * 3.4f : new Vector3(1, .56f, .22f) * 3.6f, 0, .15f, SectionOf(b.Pos)));
        foreach (var c in _l.Canopy) Emitters.Add(new(_l.Path.At(c.S).At(c.X, StreetLayout.CanopyLow - .1f), -Vector3.UnitY, Glow * 16, 0, .5f, c.S) { Shine = .4f });
        foreach (var t in _l.Tubes) Emitters.Add(new(_l.Path.At(t.S).At(t.X, StreetLayout.TunnelHigh - .3f), -Vector3.UnitY, Glow * 38, 0, .5f, t.S) { Shine = .14f });
        foreach (var g in _l.Signs.Where(g => !_l.Route.Dark(g.S)))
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
            var edge = m.Module switch { "tl_ground_shop" => new Vector3(1.45f, 2.38f, .96f), "shelter" => new(3, 2.42f, .10f), _ => default };
            if (edge.X > 0)
            {
                var w = Vector3.Cross(Vector3.UnitY, m.Facing) * edge.X;
                var lip = m.Pos + Vector3.UnitY * edge.Y + m.Facing * edge.Z;
                Eaves.Add((lip - w, lip + w));
            }
            if (m.Module == "shelter")
                Emitters.Add(new(m.Pos - m.Facing * .48f + Vector3.UnitY * 2.35f, -Vector3.UnitY, new Vector3(1, .86f, .66f) * 3.0f, 0, .8f, SectionOf(m.Pos)));
            if (_l.Route.Happenings.Count > 0 && _l.Route.Dark(SectionOf(m.Pos))) continue;
            if (m.Module == "works_barrier") Emitters.Add(new(m.Pos + Vector3.UnitY * 1.13f + Vector3.Cross(Vector3.UnitY, m.Facing) * .6f, Vector3.Zero, new Vector3(1, .5f, .08f) * .7f, 0, .1f, SectionOf(m.Pos)));
            foreach (var l in _a.Lights.GetValueOrDefault(m.Module, []))
            {
                var across = Vector3.Cross(Vector3.UnitY, m.Facing);
                Vector3 W(Vector3 v) => across * v.X + Vector3.UnitY * v.Y + m.Facing * v.Z;
                Emitters.Add(new(m.Pos + W(l.Pos), W(l.Normal), l.Color, 0, l.Size, SectionOf(m.Pos)));
            }
            if (m.Module == "signal_main")
                for (int lamp = 0; lamp < 3; lamp++)
                    Emitters.Add(new(m.Pos + m.Facing * .3f + Vector3.UnitY * (3.34f - .32f * lamp), m.Facing, SignalColors[lamp] * 1.5f, 0, .12f, SectionOf(m.Pos), lamp));
            if (m.Module is not ("tl_ground_shop" or "wl_ground_b" or "tl_ground_stair")) continue;
            float k = m.Module == "tl_ground_shop" ? 3.4f : m.Module == "wl_ground_b" ? 1.6f : .7f;
            var c = m.Seed % 100 < 45 ? new Vector3(1, .74f, .44f) : new Vector3(.95f, .92f, .74f);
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

    private static readonly Vector3[] SignalColors = [new(1, .07f, .03f), new(1, .48f, .04f), new(.05f, 1, .55f)];
    private static readonly string[] Lenses = ["sig_main_r", "sig_main_a", "sig_main_g", "sig_side_r", "sig_side_a", "sig_side_g", "sig_ped_r", "sig_ped_g"];

    private void CollectParked()
    {
        BusPose Pose(float s, float x, float z, Func<Frame, Vector3> fwd)
        {
            var f = _l.Path.At(s);
            var d = fwd(f);
            return new(f.At(x, 0, z), Vector3.Cross(d, Vector3.UnitY), Vector3.UnitY, d, s, 0);
        }
        // The taxis have doors that open: the game places them, see NightBusGame.Taxi.cs.
        foreach (var (_, x, s, _) in StreetLayout.Waiting.Where(w => w.Module == "bus")) Parked.Add(new("bus", Pose(0, x, s, f => f.Forward), .02f, Livery: s > 34 ? Livery.White : Livery.Red, Blind: "dest_none"));
        foreach (var j in _l.Route.Junctions.Where(j => !j.Signals))
            foreach (float x in (float[])[14, 20, 33]) Parked.Add(new("taxi", Pose(j.S, j.Right ? x : -x, j.Right ? -2.55f : 2.55f, f => j.Right ? f.Right : -f.Right), 0));
    }

    private Blockers? _blockers;
    /// <summary>What a shadow still gets, off the walls and the wet road.</summary>
    private const float Bounced = .14f;
    private static int HashOf(Vector3 p, Vector3 n) { var h = p * 9973.7f + n * 311.3f; return ((int)h.X * 73856093 ^ (int)h.Y * 19349663 ^ (int)h.Z * 83492791) * 1540483477 >> 9; }
    [ThreadStatic] private static (Vector3 P, Vector3 N, Emitter[]? Near, HalfVector4 Light)[]? _last;

    private HalfVector4 Bake(Vector3 p, Vector3 n, Emitter[] near)
    {
        if (_blockers == null) return default;
        // Triangles share corners; most of them have been worked out a moment ago.
        var last = _last ??= new (Vector3, Vector3, Emitter[]?, HalfVector4)[8192];
        ref var slot = ref last[(uint)HashOf(p, n) % 8192];
        if (slot.Near == near && slot.P == p && slot.N == n) return slot.Light;
        Vector3 rgb = default, from = p + n * .04f;
        float sodium = 0;
        foreach (var e in near)
        {
            var d = e.Pos - p;
            float d2 = d.LengthSquared();
            // Tall lamps reach further.
            float reach = e.Sodium > 25 ? 34 : 24;
            if (d2 > reach * reach) continue;
            float len = MathF.Sqrt(d2) + 1e-4f;
            float facing = Math.Max(0, Vector3.Dot(n, d) / len * .85f + .15f);
            if (e.Normal != Vector3.Zero) facing *= Math.Clamp(-Vector3.Dot(e.Normal, d) / len * .8f + .25f, 0, 1);
            float edge = 1 - d2 / (reach * reach);
            float w = facing * edge * edge / (d2 + .5f + e.Size * e.Size);
            // Faint contributions are not worth a ray. The last stretch belongs to the lamp's own housing.
            if (w * (e.Neon.X + e.Neon.Y + e.Neon.Z + e.Sodium) > .005f && _blockers.Between(from, d / len, len - e.Size - .4f)) w *= Bounced;
            rgb += e.Neon * w;
            sodium += e.Sodium * w;
        }
        var light = new HalfVector4(rgb.X * .42f, rgb.Y * .42f, rgb.Z * .42f, sodium);
        slot = (p, n, near, light);
        return light;
    }

    /// <summary>On a person some of the light falling on the wet ground comes back up, so a face under a lamp is not black.</summary>
    private HalfVector4 Lit(Vector3 p, Vector3 n, Emitter[] near) => new(Bake(p, n, near).ToVector4() + Bake(p, Vector3.UnitY, near).ToVector4() * (.30f - .10f * n.Y));

    private static HalfVector4 Baked(Vector3 l) => new(l.X, l.Y, l.Z, 0);

    private static Color Tint(Vector3 c) => new(c.X, c.Y, c.Z);

    private static List<Vtx> List(Dictionary<(string, string), List<Vtx>> o, string tech, string tex)
        => CollectionsMarshal.GetValueRefOrAddDefault(o, (tech, tex), out _) ??= [];

    private void Module(Dictionary<(string, string), List<Vtx>> o, Placement m, Emitter[] near, List<Part>? model = null)
    {
        var across = Vector3.Cross(Vector3.UnitY, m.Facing);
        // No current: nothing in this module shines, and what light was baked into a shop is gone.
        bool dark = _l.Route.Happenings.Count > 0 && m.LitPercent > 0 && _l.Route.Dark(SectionOf(m.Pos));
        foreach (var part in model ?? _a.Modules[m.Module is "ped" or "ped_umbrella" ? $"{m.Module}_{m.Palette}" : m.Module])
        {
            var (tech, tex) = Shade(part.Material);
            if (part.Light != null && tech == "Person") tech = "Interior";      // people in a shop are lit by its baked light
            var list = List(o, tech, tex);
            var color = part.Material is "wall" or "tile" ? Paints[m.Palette] : part.Color;
            ulong h = Hash.Mix((ulong)m.Seed * 31 + (ulong)part.Material.Length);
            float seed = h % 1000 / 1000f;
            Vector4 fx = part.Material switch
            {
                // Late at night most homes are dark; tl_floor_c and wl_floor_c share one answer for both panes.
                "window" => new((int)(h / 1000 % 100) < m.LitPercent ? .55f + seed * .5f : 0, seed, 0, 0),
                "shop" => new(m.Module == "tl_ground_stair" ? .35f : m.Module == "wl_ground_b" ? .75f : 1.15f, seed, 0, m.Module == "tl_ground_stair" ? 17 : m.Goods),      // 17: the picture of a stairway
                "em_sodium" => new(m.LitPercent > 0 ? 7f : 0, 0, 0, 1),
                "em_white" or "em_warm" => new(m.Module.StartsWith("works") ? 3 : 4.5f, 0, 0, 0),
                "em_red" => new(5, 0, 0, 0),
                "flag" => new(.10f, 0, 0, 1),
                "plate" or "dt_paint" => new(.05f, 0, 0, 1),
                "dt_lit" => new(1.3f, 0, 0, 0),
                "bay" or "board" or "kiosk" => new(1.1f, 0, 0, 0),
                "wayf" or "wayb" => new(1.3f, 0, 0, 0),
                "ad" => new(1.5f, 0, 0, 0),
                "inxe" => new(m.Module == "shop_iza" ? 1.7f : 1.5f, 0, 0, 0),
                "ine_tube" or "ine_warm" => new(4, 0, 0, 0),
                "ine_shade" => new(1.5f, 0, 0, 0),
                "ine_coal" or "ine_green" => new(2.2f, 0, 0, 0),
                _ when part.Material.StartsWith("sig_") => new(7, 0, 2 + Array.IndexOf(Lenses, part.Material), 0),
                _ => default,
            };
            if (dark && !part.Material.StartsWith("flag")) fx.X = 0;
            Vector2 Uv(Vector2 u) => part.Material switch
            {
                "flag" => new((u.X + m.Seed) / _l.Route.Stops.Count, u.Y),
                "ad" => new((u.X * .99f + .005f + m.Seed % 4) / 4, (u.Y * .99f + .005f + m.Seed / 4 % 4) / 4),      // sixteen of them, see make_pictures.py
                "bay" => new((u.X + m.Palette) / T.Bays, u.Y),
                "wayf" => new(u.X, (u.Y + m.Palette) / 8),
                "wayb" => new(u.X, (u.Y + m.Seed) / 8),
                "plate" => new(u.X, (u.Y + m.Seed) / (_l.Route.Junctions.Count + StreetLayout.LaneNames.Length)),
                _ when part.Material.StartsWith("in_") || part.Material.StartsWith("ine_") => new(2016 / 2048f),   // the atlas's white cell
                _ when part.Material.StartsWith("tex_") => u * 2,          // the surface shader halves metre UVs
                _ => u,
            };
            for (int i = 0; i < part.Pos.Length; i++)
            {
                Vector3 q = part.Pos[i] * m.Scale, n = part.Normal[i];
                var p = m.Pos + across * q.X + Vector3.UnitY * q.Y + m.Facing * q.Z;
                var wn = across * n.X + Vector3.UnitY * n.Y + m.Facing * n.Z;
                list.Add(new Vtx { Pos = p, Normal = wn, Uv = Uv(part.Uv[i]), Tint = Tint(color), Light = tech == "Interior" ? Baked(part.Light![i] * (dark ? .02f : 1)) : tech == "Person" ? Lit(p, wn, near) : Bake(p, wn, near), Fx = new HalfVector4(fx.X, fx.Y, fx.Z, fx.W) });
            }
        }
    }

    private void Quad(List<Vtx> list, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud,
        Vector3 n, Vector3 tint, Vector4 fx, Emitter[] near)
    {
        Vtx V(Vector3 p, Vector2 u) => new() { Pos = p, Normal = n, Uv = u, Tint = Tint(tint), Light = Bake(p, n, near), Fx = new HalfVector4(fx.X, fx.Y, fx.Z, fx.W) };
        Vtx va = V(a, ua), vb = V(b, ub), vc = V(c, uc), vd = V(d, ud);
        list.Add(va); list.Add(vb); list.Add(vc); list.Add(va); list.Add(vc); list.Add(vd);
    }

    /// <summary>Carriageway, kerbs and pavements for four metres of street.</summary>
    private void Ground(Dictionary<(string, string), List<Vtx>> o, int from, Emitter[] near)
    {
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        for (int s = from; s < Math.Min(from + 4, _l.Route.Length - 1); s++)
        {
            if (_l.Route.Highway?.Has(s + .5f) == true) continue;
            Frame f0 = _l.Path.At(s), f1 = _l.Path.At(s + 1);
            float h0 = _l.Route.RoadHalf(s), h1 = _l.Route.RoadHalf(s + 1);
            var n = Vector3.Normalize(new Vector3(-f0.Forward.X * f0.Grade, 1, -f0.Forward.Z * f0.Grade));
            void Strip(List<Vtx> list, Frame f0, Frame f1, float a0, float a1, float b0, float b1, float y, Vector3 tint, Vector4 fx, float uv) =>
                Quad(list, f0.At(a0, y), f0.At(b0, y), f1.At(b1, y), f1.At(a1, y), new(a0 * uv, s * uv), new(b0 * uv, s * uv), new(b1 * uv, (s + 1) * uv), new(a1 * uv, (s + 1) * uv), n, tint, fx, near);
            // No yellow lines across a junction or a crossing.
            bool lines = !_l.Route.Junctions.Any(j => s + .5f > (j.Signals ? j.StopLine : j.S - j.Extent) && s + .5f < (j.Signals ? j.FarCrossing + Junction.CrossingWidth : j.S + j.Extent));
            // Nor along the box of a bus stop, which is on the left and says more than they do.
            bool box = _l.Route.Stops.Skip(1).Any(b => s + .5f > b.S - 2.5f && s + .5f < b.S + 5.5f);
            const int N = 6;
            for (int i = 0; i < N; i++)
            {
                float a = i * 2f / N - 1, b = (i + 1) * 2f / N - 1;
                Strip(road, f0, f1, a * h0, a * h1, b * h0, b * h1, 0, new(.85f), new(1, h0, 0, lines && !(box && i < N / 2) ? 1 : 0), 1);
            }
            float outer = StreetLayout.FacadeX(_l.Route.DistrictAt(s)) + .6f, k = StreetLayout.KerbHeight;
            foreach (int side in (int[])[-1, 1])
            {
                if (_l.Route.Opening(s + .5f, side)) continue;
                Frame b0 = _l.Path.Beside(s, side), b1 = _l.Path.Beside(s + 1, side);
                Kerb(pave, b0.At(h0 * side, 0), b1.At(h1 * side, 0), b0.Right * -side, near);
                for (int i = 0; i < 3; i++)
                {
                    float t0 = i / 3f, t1 = (i + 1) / 3f;
                    Strip(pave, b0, b1, side * (h0 + (outer - h0) * t0), side * (h1 + (outer - h1) * t0), side * (h0 + (outer - h0) * t1), side * (h1 + (outer - h1) * t1), k, PaveTint, PaveFx, PaveUv);
                }
            }
        }
    }

    private static readonly Vector3 PaveTint = new(.62f, .60f, .58f);
    private static readonly Vector4 PaveFx = new(.62f, 99, 0, 0);
    private const float PaveUv = 1.5f;

    private void Kerb(List<Vtx> list, Vector3 a, Vector3 b, Vector3 normal, Emitter[] near)
    {
        var up = Vector3.UnitY * StreetLayout.KerbHeight;
        Quad(list, a, b, b + up, a + up, new(0, 0), new(.4f, 0), new(.4f, .1f), new(0, .1f), normal, new(.8f), new(.3f, 99, 0, 0), near);
    }

    /// <summary>Side carriageway, its pavements, and the two rounded corners where they meet the main street.</summary>
    private void SideStreet(Dictionary<(string, string), List<Vtx>> o, Junction j, int side, Emitter[] near)
    {
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        const float R = Junction.RoadHalf, H = Junction.Half;
        float x0 = _l.Route.RoadHalf(j.S), fx = StreetLayout.FacadeX(District.OldTown), x1 = StreetLayout.SideStreetTo + .3f;
        Vector3 P(float x, float lat, float y = 0) => _l.Path.At(j.S + lat).At(x * side, y);
        var right = _l.Path.At(j.S).Right * side;
        var fwd = _l.Path.At(j.S).Forward;
        for (float x = x0; x < x1; x += 1.5f)
        {
            float x2 = Math.Min(x + 1.5f, x1);
            float wide = x < fx ? H : R;                    // tarmac also runs under the corner pavements
            const int N = 8;
            for (int i = 0; i < N; i++)
            {
                float a = (i * 2f / N - 1) * wide, b = ((i + 1) * 2f / N - 1) * wide;
                Quad(road, P(x, a), P(x2, a), P(x2, b), P(x, b), new(a, x * side), new(a, x2 * side), new(b, x2 * side), new(b, x * side), Vector3.UnitY, new(.85f), new(1, R, 0, x > fx + 4.2f ? 1 : 0), near);
            }
        }
        float k = StreetLayout.KerbHeight;
        foreach (int e in (int[])[-1, 1])
        {
            for (float x = fx; x < x1; x += 1.5f)
            {
                float x2 = Math.Min(x + 1.5f, x1);
                Kerb(pave, P(x, R * e), P(x2, R * e), fwd * -e, near);
                for (int i = 0; i < 2; i++)
                {
                    float a = (R + i * 1.4f) * e, b = (R + (i + 1) * 1.4f) * e;
                    Quad(pave, P(x, a, k), P(x2, a, k), P(x2, b, k), P(x, b, k), new Vector2(x, a) * PaveUv, new Vector2(x2, a) * PaveUv, new Vector2(x2, b) * PaveUv, new Vector2(x, b) * PaveUv, Vector3.UnitY, PaveTint, PaveFx, near);
                }
            }
            const float Radius = 2.2f;
            Vector2 c = new(x0 + Radius, R + Radius), hub = new(fx, H);
            List<Vector2> rim = [new(fx, R)];
            for (int i = 0; i <= 8; i++) { float t = MathF.PI / 2 * i / 8; rim.Add(c - new Vector2(MathF.Sin(t), MathF.Cos(t)) * Radius); }
            rim.Add(new(x0, H));
            for (int i = 1; i < rim.Count; i++)
            {
                Vector2 a = rim[i - 1], b = rim[i];
                Vector3 A = P(a.X, a.Y * e, k), B = P(b.X, b.Y * e, k), C = P(hub.X, hub.Y * e, k);
                Quad(pave, A, B, C, C, a * PaveUv, b * PaveUv, hub * PaveUv, hub * PaveUv, Vector3.UnitY, PaveTint, PaveFx, near);
                var mid = (a + b) / 2 - c;
                Kerb(pave, P(a.X, a.Y * e), P(b.X, b.Y * e), Vector3.Normalize(right * mid.X + fwd * (mid.Y * e)), near);
            }
        }
    }

    /// <summary>The ground of a turn that the bus's own way does not cover: the open middle, the two other streets and the three outer corners.</summary>
    private void Crossroads(Dictionary<(string, string), List<Vtx>> o, Junction j, Emitter[] near)
    {
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        var c = _l.Path.Crossing(j);
        const float H = Junction.TurnArmHalf, R = Junction.RoadHalf, Reach = H + StreetLayout.FlankDepth + 42.3f, Arc = Junction.ArcRadius;
        float main = _l.Route.RoadHalf(j.S), wall = StreetLayout.FacadeX(District.OldTown), k = StreetLayout.KerbHeight;
        Vector3 on = c.Forward, to = c.Right * j.Way, off = -to, up = Vector3.UnitY;
        Vector3 At(Vector3 a, float x, Vector3 b, float z, float y = 0) => c.Pos + a * x + b * z + up * y;
        void Tile(List<Vtx> list, Vector3 a, float x0, float x1, Vector3 b, float z0, float z1, float y, float cell, Vector3 tint, Func<float, float, Vector4> fx, float uv)
        {
            int nx = Math.Max(1, (int)MathF.Ceiling((x1 - x0) / cell)), nz = Math.Max(1, (int)MathF.Ceiling((z1 - z0) / cell));
            for (int i = 0; i < nx; i++)
                for (int q = 0; q < nz; q++)
                {
                    float p0 = x0 + (x1 - x0) * i / nx, p1 = x0 + (x1 - x0) * (i + 1) / nx, q0 = z0 + (z1 - z0) * q / nz, q1 = z0 + (z1 - z0) * (q + 1) / nz;
                    Quad(list, At(a, p0, b, q0, y), At(a, p1, b, q0, y), At(a, p1, b, q1, y), At(a, p0, b, q1, y), new Vector2(q0, p0) * uv, new Vector2(q0, p1) * uv, new Vector2(q1, p1) * uv, new Vector2(q1, p0) * uv, up, tint, fx(p0, q0), near);
                }
        }
        // A hand's breadth lower than the carriageway laid over it, too little to see.
        Tile(road, to, -H, Arc, on, -Arc, H, -.015f, 1.6f, new(.85f), (_, _) => new(1, 99, 0, 0), 1);
        foreach (var (arm, beside) in ((Vector3, Vector3)[])[(off, -on), (on, to)])
        {
            Tile(road, arm, H, Reach, beside, -R, R, 0, 1.5f, new(.85f), (x, _) => new(1, R, 0, x > H + 6 ? 1 : 0), 1);
            // On the side of the main street the pavement starts at its wall, on the other at the corner block.
            foreach (var (e, from) in ((int, float)[])[(1, wall), (-1, H)])
            {
                Tile(pave, arm, from, Reach, beside * e, R, H + .1f, k, 1.45f, PaveTint, (_, _) => PaveFx, PaveUv);
                for (float x = from; x < Reach; x += 1.5f) Kerb(pave, At(arm, x, beside, R * e), At(arm, Math.Min(x + 1.5f, Reach), beside, R * e), beside * -e, near);
            }
        }
        // Corners: a wall runs off along a, another along b, and the kerb goes round between them.
        void Corner(Vector3 v, Vector3 a, float wa, Vector3 b, float wb)
        {
            const float Radius = 2.2f;
            Vector3 hub = v + up * k, bend = v - b * wa - a * wb, mid = bend + (a + b) * Radius;
            var rim = new List<Vector3> { v - b * wa };
            for (int i = 0; i <= 8; i++) { var (sin, cos) = MathF.SinCos(MathF.PI / 2 * i / 8); rim.Add(mid - b * (Radius * cos) - a * (Radius * sin)); }
            rim.Add(v - a * wb);
            for (int i = 1; i < rim.Count; i++)
            {
                Vector3 p = rim[i - 1], q = rim[i];
                Vector2 U(Vector3 x) => new Vector2(Vector3.Dot(x - c.Pos, a), Vector3.Dot(x - c.Pos, b)) * PaveUv;
                Quad(pave, p + up * k, q + up * k, hub, hub, U(p), U(q), U(hub), U(hub), up, PaveTint, PaveFx, near);
                if ((q - p).LengthSquared() > 1e-4f) Kerb(pave, p, q, Vector3.Normalize((p + q) / 2 - mid), near);
            }
        }
        Corner(At(off, wall, on, -H), -on, wall - main, off, H - R);
        Corner(At(off, H, on, H), off, H - R, on, H - R);
        Corner(At(to, H, on, wall), on, H - R, to, wall - main);
    }

    private void Terminus(Dictionary<(string, string), List<Vtx>> o, Func<float, Emitter[]> near)
    {
        var road = List(o, "Road", "asphalt");
        var pave = List(o, "Road", "paving");
        var wall = List(o, "Surface", "concrete");
        var f = _l.Path.At(0);
        const float To = Route.SeafrontTo, Back = StreetLayout.TerminusBack, Left = StreetLayout.TerminusLeft, Quay = StreetLayout.QuayX, QuayS = StreetLayout.QuayS, End = 76;
        float half = _l.Route.RoadHalf(0), k = StreetLayout.KerbHeight;
        void Rect(List<Vtx> list, float x0, float x1, float s0, float s1, float y, float cell, Vector3 tint, Vector4 fx, float uv)
        {
            int nx = (int)MathF.Ceiling((x1 - x0) / cell), ns = (int)MathF.Ceiling((s1 - s0) / cell);
            float dx = (x1 - x0) / nx, ds = (s1 - s0) / ns;
            for (int j = 0; j < ns; j++)
            {
                float a = s0 + j * ds, b = a + ds;
                var lights = near(Math.Max((a + b) / 2, 0));
                for (int i = 0; i < nx; i++)
                {
                    float p = x0 + i * dx, q = p + dx;
                    Quad(list, f.At(p, y, a), f.At(q, y, a), f.At(q, y, b), f.At(p, y, b), new Vector2(p, a) * uv, new Vector2(q, a) * uv, new Vector2(q, b) * uv, new Vector2(p, b) * uv, Vector3.UnitY, tint, fx, lights);
                }
            }
        }
        void Edge(float x0, float s0, float x1, float s1, Vector3 n)
        {
            int c = (int)MathF.Ceiling((Math.Abs(x1 - x0) + Math.Abs(s1 - s0)) / 3);
            for (int i = 0; i < c; i++)
            {
                float t0 = i / (float)c, t1 = (i + 1f) / c, a = s0 + (s1 - s0) * t0;
                Kerb(pave, f.At(x0 + (x1 - x0) * t0, 0, a), f.At(x0 + (x1 - x0) * t1, 0, s0 + (s1 - s0) * t1), n, near(Math.Max(a, 0)));
            }
        }
        Vector4 wet = new(1, 99, 0, 0);
        Rect(road, Left, StreetLayout.PromenadeFrom, Back, To + .1f, 0, 1.6f, new(.85f), wet, 1);
        Rect(road, StreetLayout.PromenadeFrom, End, QuayS + 4, To + .1f, 0, 1.6f, new(.85f), wet, 1);
        for (int i = 0; i < T.Bays; i++)
        {
            float edge = T.Kerb(i), inner = T.Rear(i), a = T.From(i), b = T.To(i);
            bool last = i == T.Bays - 1;       // runs along the houses and on into the forecourt
            Rect(pave, inner, edge, a, b, k, 1.5f, PaveTint, PaveFx, PaveUv);
            Edge(edge, a, edge, b, f.Right);
            if (last) continue;
            Edge(inner, a, inner, b, -f.Right); Edge(inner, a, edge, a, -f.Forward); Edge(inner, b, edge, b, f.Forward);
        }
        // The forecourt, in strips whose right end follows the way out.
        const float Front = T.Front;
        float first = T.To(T.Bays - 1);
        int strips = (int)MathF.Ceiling((Front - first) / 1.5f);
        for (int i = 0; i < strips; i++)
        {
            float a = first + (Front - first) * i / strips, b = first + (Front - first) * (i + 1) / strips, ra = T.Forecourt(a), rb = T.Forecourt(b);
            var lights = near((a + b) / 2);
            int nx = (int)MathF.Ceiling((Math.Max(ra, rb) - Left) / 1.5f);
            for (int q = 0; q < nx; q++)
            {
                float t0 = q / (float)nx, t1 = (q + 1f) / nx;
                Vector2 A = new(Left + (ra - Left) * t0, a), B = new(Left + (ra - Left) * t1, a), C = new(Left + (rb - Left) * t1, b), D = new(Left + (rb - Left) * t0, b);
                Quad(pave, f.At(A.X, k, A.Y), f.At(B.X, k, B.Y), f.At(C.X, k, C.Y), f.At(D.X, k, D.Y), A * PaveUv, B * PaveUv, C * PaveUv, D * PaveUv, Vector3.UnitY, PaveTint, PaveFx, lights);
            }
            Kerb(pave, f.At(ra, 0, a), f.At(rb, 0, b), Vector3.Normalize(f.Right * (b - a) - f.Forward * (rb - ra)), lights);
        }
        Edge(Left, Front, T.Forecourt(Front), Front, f.Forward);
        // The way in, from the street behind.
        const float In = T.EntryX, Half = 3.6f, Wall = T.EntryHalf, Far = T.EntryTo;
        Rect(road, In - Half, In + Half, Far, Back, 0, 1.6f, new(.85f), wet, 1);
        foreach (int side in (int[])[-1, 1])
        {
            float a = side < 0 ? In - Wall - .5f : In + Half, b = side < 0 ? In - Half : In + Wall + .5f;
            Rect(pave, a, b, Far, Back, k, 1.5f, PaveTint, PaveFx, PaveUv);
            Edge(In + side * Half, Far, In + side * Half, Back, f.Right * -side);
        }
        Rect(pave, StreetLayout.PromenadeFrom, Quay, Back, QuayS + 4, k, 2, PaveTint, PaveFx, PaveUv);
        Rect(pave, Quay, End, QuayS, QuayS + 4, k, 2, PaveTint, PaveFx, PaveUv);
        Edge(StreetLayout.PromenadeFrom, Back, StreetLayout.PromenadeFrom, QuayS + 4, -f.Right); Edge(StreetLayout.PromenadeFrom, QuayS + 4, End, QuayS + 4, f.Forward);
        foreach (int side in (int[])[-1, 1])
        {
            float a = side < 0 ? Left : StreetLayout.FacadeX(District.OldTown) - 1.6f, b = side < 0 ? -StreetLayout.FacadeX(District.OldTown) + 1.6f : End;
            Rect(pave, a, b, To - 2.4f, To + .4f, k, 1.5f, PaveTint, PaveFx, PaveUv);
            Edge(a, To - 2.4f, b, To - 2.4f, -f.Forward);
            float x = side < 0 ? b : a;
            Edge(x, To - 2.4f, x, To + .4f, f.Right * -side);
        }
        // Round the block behind the platforms, from its walls to the kerb, and across the road behind it.
        Vector2[] kerb = T.BlockKerb, walls = [T.BlockWalls[0], T.BlockWalls[1], T.BlockTip[0], (T.BlockTip[0] + T.BlockTip[1]) / 2, T.BlockTip[1], T.BlockWalls[3]];
        for (int i = 0; i < kerb.Length; i++)
        {
            Vector2 a = kerb[i], b = kerb[(i + 1) % kerb.Length], c = walls[(i + 1) % kerb.Length], d = walls[i], n = Vector2.Normalize(new(a.Y - b.Y, b.X - a.X));
            int cuts = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) / 1.5f));
            for (int q = 0; q < cuts; q++)
            {
                Vector2 a0 = Vector2.Lerp(a, b, q / (float)cuts), b0 = Vector2.Lerp(a, b, (q + 1f) / cuts), c0 = Vector2.Lerp(d, c, (q + 1f) / cuts), d0 = Vector2.Lerp(d, c, q / (float)cuts);
                var lights = near(Math.Max(a0.Y, 0));
                Quad(pave, f.At(a0.X, k, a0.Y), f.At(b0.X, k, b0.Y), f.At(c0.X, k, c0.Y), f.At(d0.X, k, d0.Y), a0 * PaveUv, b0 * PaveUv, c0 * PaveUv, d0 * PaveUv, Vector3.UnitY, PaveTint, PaveFx, lights);
                Kerb(pave, f.At(a0.X, 0, a0.Y), f.At(b0.X, 0, b0.Y), f.Right * n.X + f.Forward * n.Y, lights);
            }
        }
        {
            Vector2 a = T.BlockTip[0], b = T.BlockTip[1]; var n = Vector3.Normalize(f.Right * (a.Y - b.Y) + f.Forward * (b.X - a.X)); float l = Vector2.Distance(a, b);
            var plain = List(o, "Surface", "plaster"); var lights = near(0);
            for (float y = 0; y < T.BlockTipTop; y += 1.2f)
                for (int i = 0; i < 2; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / 2f), q = Vector2.Lerp(a, b, (i + 1) / 2f); float y1 = Math.Min(y + 1.2f, T.BlockTipTop);
                    Quad(plain, f.At(p.X, y, p.Y), f.At(q.X, y, q.Y), f.At(q.X, y1, q.Y), f.At(p.X, y1, p.Y), new(i * l / 2, y), new((i + 1) * l / 2, y), new((i + 1) * l / 2, y1), new(i * l / 2, y1), n, y < 3.4f ? new(.30f, .33f, .29f) : new(.50f, .46f, .38f), Dull, lights);
                }
        }
        Rect(pave, T.BackFrom, StreetLayout.PromenadeFrom, Back, T.BackKerb, k, 1.5f, PaveTint, PaveFx, PaveUv);
        Edge(T.BackFrom, T.BackKerb, StreetLayout.PromenadeFrom, T.BackKerb, f.Forward); Edge(T.BackFrom, Back, T.BackFrom, T.BackKerb, -f.Right);
        // Sea wall and harbour.
        const float Sea = -2.6f;
        Vector4 none = default;
        for (float s = Back; s < QuayS; s += 4)
            Quad(wall, f.At(Quay, k, s), f.At(Quay, k, s + 4), f.At(Quay, Sea - 1, s + 4), f.At(Quay, Sea - 1, s), new(s, 0), new(s + 4, 0), new(s + 4, 3), new(s, 3), f.Right, new(.3f), none, near(Math.Max(s, 0)));
        for (float x = Quay; x < End; x += 4)
            Quad(wall, f.At(x, k, QuayS), f.At(x + 4, k, QuayS), f.At(x + 4, Sea - 1, QuayS), f.At(x, Sea - 1, QuayS), new(x, 0), new(x + 4, 0), new(x + 4, 3), new(x, 3), -f.Forward, new(.3f), none, near(QuayS));
        var water = List(o, "Water", "concrete");
        Quad(water, f.At(Quay, Sea, -400), f.At(420, Sea, -400), f.At(420, Sea, QuayS), f.At(Quay, Sea, QuayS), default, default, default, default, Vector3.UnitY, Vector3.One, new(1, 0, 0, 0), []);
        Quad(water, f.At(End, Sea, QuayS), f.At(420, Sea, QuayS), f.At(420, Sea, Footprint.HarbourTo), f.At(End, Sea, Footprint.HarbourTo), default, default, default, default, Vector3.UnitY, Vector3.One, new(1, 0, 0, 0), []);
    }

    /// <summary>The ground of the back lanes: worn concrete, always wet, with a gutter down the middle.</summary>
    private void LaneGround(Dictionary<(string, string), List<Vtx>> o, StreetLayout.Passage p, Emitter[] near)
    {
        var list = List(o, "Road", "concrete"); var f = _l.Path.At(0);
        const float K = StreetLayout.KerbHeight;
        int nx = (int)MathF.Ceiling((p.X1 - p.X0) / 1.2f), ny = (int)MathF.Ceiling((p.Y1 - p.Y0) / 1.2f);
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < ny; k++)
            {
                float a = p.X0 + (p.X1 - p.X0) * i / nx, b = p.X0 + (p.X1 - p.X0) * (i + 1) / nx, c = p.Y0 + (p.Y1 - p.Y0) * k / ny, d = p.Y0 + (p.Y1 - p.Y0) * (k + 1) / ny;
                Quad(list, f.At(a, K, c), f.At(b, K, c), f.At(b, K, d), f.At(a, K, d), new(a, c), new(b, c), new(b, d), new(a, d), Vector3.UnitY, new(.30f), new(.9f, 99, 0, 0), near);
            }
        bool along = p.X1 - p.X0 > p.Y1 - p.Y0; float x = (p.X0 + p.X1) / 2, y = (p.Y0 + p.Y1) / 2, l = MathF.Max(p.X1 - p.X0, p.Y1 - p.Y0) / 2;
        for (float d = -l; d < l; d += 1) Box(List(o, "Surface", "metal"), f.At(along ? x + d + .5f : x, K - .004f, along ? y : y + d + .5f), f.Right, Vector3.UnitY, f.Forward, along ? new(.47f, .016f, .07f) : new(.07f, .016f, .47f), new(.17f, .17f, .16f), Dull, near);
    }

    private void WallLamp(Dictionary<(string, string), List<Vtx>> o, Bulb b, Emitter[] near)
    {
        var steel = List(o, "Surface", "metal"); var across = Vector3.Cross(Vector3.UnitY, b.Out);
        Box(steel, b.Pos - b.Out * .17f + Vector3.UnitY * .1f, across, Vector3.UnitY, b.Out, new(.02f, .02f, .17f), DarkSteel, Dull, near);
        if (b.Cold) { Box(steel, b.Pos + Vector3.UnitY * .05f, across, Vector3.UnitY, b.Out, new(.34f, .035f, .05f), Galvanised, Dull, near); Box(steel, b.Pos, across, Vector3.UnitY, b.Out, new(.30f, .018f, .018f), Glow, new(5, 0, 0, 0), near); }
        else { Box(steel, b.Pos + Vector3.UnitY * .07f, across, Vector3.UnitY, b.Out, new(.11f, .025f, .11f), DarkSteel, Dull, near); Box(steel, b.Pos, across, Vector3.UnitY, b.Out, new(.045f, .06f, .045f), new(1, .56f, .22f), new(6, 0, 0, 0), near); }
    }

    private void Paint(Dictionary<(string, string), List<Vtx>> o, Marking m, Emitter[] near)
    {
        var list = List(o, "Paint", m.Kind >= Mark.Ahead ? "yard" : "marks");
        // Atlas cells: left, top, right, bottom. The far end of the marking is the top of its picture.
        (float L, float T, float R, float B) c = m.Kind switch
        {
            Mark.BusStop => (128, 0, 512, 1024), Mark.LookRight => (512, 0, 1024, 256), Mark.LookLeft => (512, 256, 1024, 512),
            Mark.Box => (512, 512, 1024, 1024), Mark.TurnLeft => (0, 160, 128, 500), Mark.TurnRight => (128, 160, 0, 500),
            Mark.Ahead => (0, 0, 256, 512), Mark.In => (256, 0, 512, 512), Mark.Out => (512, 0, 768, 512), Mark.Slow => (768, 0, 1024, 512),
            >= Mark.Letter => ((m.Kind - Mark.Letter) * 200, 536, (m.Kind - Mark.Letter) * 200 + 200, 988), _ => (32, 32, 96, 96),
        };
        // The look-right boxes are read from the kerb, so they lie across the direction of traffic.
        bool turned = m.Kind is Mark.LookRight or Mark.LookLeft;
        int kerb = m.X < 0 ? 1 : -1;
        var tint = m.Colour ?? (m.Yellow ? new Vector3(.62f, .40f, .04f) : new Vector3(.62f, .62f, .60f));
        int n = Math.Max(1, (int)MathF.Ceiling(m.L));
        Vector2 Uv(float u, float v) => new Vector2(c.L + (c.R - c.L) * u, c.B + (c.T - c.B) * v) / 1024;
        Vector2 At(float across, float along) => turned ? Uv(kerb > 0 ? 1 - along : along, kerb > 0 ? across : 1 - across) : Uv(across, along);
        for (int i = 0; i < n; i++)
        {
            float t0 = i / (float)n, t1 = (i + 1f) / n;
            Frame On(float s) => m.On is { } f ? f with { Pos = f.Pos + f.Forward * s } : _l.Path.At(Math.Max(s, 0));
            Frame a = On(m.S + (t0 - .5f) * m.L), b = On(m.S + (t1 - .5f) * m.L);
            float Y = m.Y + .012f;
            float xa = m.X + (t0 - .5f) * m.Drift, xb = m.X + (t1 - .5f) * m.Drift;
            Quad(list, a.At(xa - m.W / 2, Y), a.At(xa + m.W / 2, Y), b.At(xb + m.W / 2, Y), b.At(xb - m.W / 2, Y), At(0, t0), At(1, t0), At(1, t1), At(0, t1), Vector3.UnitY, tint, new(1, 0, 0, 0), near);
        }
    }

    /// <summary>Blank flanks and roof, visible wherever a neighbour is lower.</summary>
    private void Building(Dictionary<(string, string), List<Vtx>> o, Mass m, Emitter[] near)
    {
        var list = List(o, "Surface", "concrete");
        var tint = Paints[m.Palette] * .7f;
        var along = Vector3.Normalize(m.B - m.A);
        int way = m.Hollow ? -1 : 1;
        foreach (var (p, n, open, cover, gap) in ((Vector3, Vector3, bool, float, (float Deep, float Low, float High))[])[(m.A + along * .02f, -along * way, m.OpenA, m.CoverA, m.GapA), (m.B - along * .02f, along * way, m.OpenB, m.CoverB, m.GapB)])
            for (float y = Math.Max(cover, open ? m.Bottom + 3.4f : m.Raised ? m.Bottom : m.Bottom - .5f); y < m.Top - .01f; y += 3)
            {
                float y1 = Math.Min(y + 3, m.Top);
                void Piece(float d0, float d1, float a, float b)
                {
                    if (d1 - d0 < .001f || b - a < .001f) return;
                    Vector3 P(float d, float h) => (p + m.Inward * d) with { Y = h };
                    Quad(list, P(d0, a), P(d1, a), P(d1, b), P(d0, b), new(d0, a), new(d1, a), new(d1, b), new(d0, b), n, tint, default, near);
                }
                if (gap.Deep <= 0 || gap.High <= y || gap.Low >= y1) { Piece(0, m.Depth, y, y1); continue; }
                float low = Math.Clamp(gap.Low, y, y1), high = Math.Clamp(gap.High, y, y1);
                Piece(0, m.Depth, y, low); Piece(gap.Deep, m.Depth, low, high); Piece(0, m.Depth, high, y1);
            }
        float w = Vector3.Distance(m.A, m.B);
        Slab(m.Top, m.Depth, Vector3.UnitY * way, new(.3f));
        // Only as much of the underside as can be seen from the street.
        if (m.Raised) Slab(m.Bottom, Math.Min(m.Depth, 2.2f), -Vector3.UnitY * way, tint);

        void Slab(float y, float deep, Vector3 n, Vector3 colour)
        {
            void Piece(float x0, float x1, float z0, float z1)
            {
                if (x1 - x0 < .001f || z1 - z0 < .001f) return;
                Vector3 P(float x, float z) => m.A with { Y = y } + along * x + m.Inward * z;
                Quad(list, P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1), new(x0, z0), new(x1, z0), new(x1, z1), new(x0, z1), n, colour, default, near);
            }
            // Where stairs lead up, the floor has a hole.
            float from = 0;
            foreach (var (x, z, side) in _stairs.Where(s => Math.Abs(s.Pos.Y + StreetLayout.GroundHeight - y) < .3f && Vector3.Dot(s.Facing, m.Inward) < -.9f).Select(s => (X: Vector3.Dot(s.Pos - m.A, along), Z: Vector3.Dot(s.Pos - m.A, m.Inward), Way: Vector3.Dot(Vector3.Cross(Vector3.UnitY, s.Facing), along))).Where(s => s.X > 0 && s.X < w && s.Z > -.1f && s.Z < 2).OrderBy(s => s.X))
            {
                float a = x + side * (Stairway.Left - .02f), b = x + side * (Stairway.Half + .02f), x0 = Math.Min(a, b), x1 = Math.Max(a, b);
                Piece(from, x0, 0, deep);
                Piece(x0, x1, 0, Math.Min(z + Stairway.End - .02f, deep)); Piece(x0, x1, z + Stairway.Deep + .02f, deep);
                from = x1;
            }
            Piece(from, w, 0, deep);
        }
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

    private void Box(List<Vtx> list, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, Vector3 half, Vector3 tint, Vector4 fx, Emitter[] near)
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
        var fx = new Vector4(_l.Route.Dark(g.S) ? .02f : info.Neon ? 5.5f : 1.35f, g.Cell / 17f + g.S * .01f, g.Flicker ? 1 : 0, 0);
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
        if (g.Side == 0)
        {
            foreach (float k in (float[])[-.4f, .4f]) Box(body, g.Centre + Vector3.UnitY * (g.H * k), g.Across, Vector3.UnitY, g.Normal, new(g.W / 2 + .36f, .03f, .03f), dark * 1.5f, default, near);
            return;
        }
        // Steel brackets back to the wall, and a stay cable for the long ones.
        float facade = StreetLayout.FacadeX(_l.Route.DistrictAt(g.S)) * g.Side;
        var f = _l.Path.Beside(g.S, g.Side);
        float inner = g.X + g.W / 2 * g.Side, reach = Math.Abs(facade - inner);
        foreach (float k in (float[])[-.4f, .4f])
            Box(body, g.Centre + f.Right * (g.Side * (g.W / 2 + reach / 2)) + Vector3.UnitY * (g.H * k), f.Right, Vector3.UnitY, f.Forward, new(reach / 2, .03f, .03f), dark * 1.5f, default, near);
        if (g.W > 3)
            Line(body, g.Centre + f.Right * (-g.Side * g.W * .4f) + Vector3.UnitY * g.H / 2, f.At(facade, g.Y + 2.2f) with { Y = g.Centre.Y + 2.2f }, .012f, dark);
    }

    private void Line(List<Vtx> list, Vector3 a, Vector3 b, float r, Vector3 tint)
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

    private static readonly Vector3[] Crowns = [new(1, .10f, .06f), new(.10f, .55f, 1), new(1, .55f, .12f), new(.15f, 1, .45f)];

    private void Skyline(Dictionary<(string, string), List<Vtx>> o)
    {
        var list = List(o, "Tower", "plaster");
        foreach (var t in _l.Towers)
        {
            float seed = t.Seed / 10000f;
            (Vector3 N, Vector3 U, float W)[] faces =
                [(Vector3.UnitX * t.W / 2, Vector3.UnitZ, t.D), (-Vector3.UnitX * t.W / 2, Vector3.UnitZ, t.D), (Vector3.UnitZ * t.D / 2, Vector3.UnitX, t.W), (-Vector3.UnitZ * t.D / 2, Vector3.UnitX, t.W)];
            // Most estates have flats on arms round a core, some are plain slabs.
            bool arms = t.Crown == 0 && t.D > 11 && t.Seed % 4 != 0;
            foreach (var (n, u, w) in faces)
                foreach (var (from, to, back) in arms ? (ReadOnlySpan<(float, float, float)>)[(-.5f, -.22f, .22f), (-.22f, .22f, 0), (.22f, .5f, .22f)] : [(-.5f, .5f, 0)])
                {
                    Vector3 c = t.Pos + n * (1 - 2 * back), y = Vector3.UnitY * t.H, a = c + u * (w * from), b = c + u * (w * to), front = Vector3.Normalize(n);
                    Quad(list, a, b, b + y, a + y, new(w * from, 0), new(w * to, 0), new(w * to, t.H), new(w * from, t.H), front, new(.4f), new(1, seed, 0, 0), []);
                    // The cheeks between an arm and the notch beside it.
                    if (!arms || back != 0) continue;
                    foreach (var (e, way) in ((Vector3, int)[])[(a, -1), (b, 1)])
                    {
                        var into = -n * .44f;
                        float deep = into.Length();
                        Quad(list, e, e + into, e + into + y, e + y, new(0, 0), new(deep, 0), new(deep, t.H), new(0, t.H), u * way, new(.4f), new(1, seed + .37f, 0, 0), []);
                    }
                }
            if (t.Crown == 0) continue;
            // Rooftop neon across the water: a plain bar of light is all that survives at 300 m.
            var glow = List(o, "Surface", "plaster");
            Vector3 top = t.Pos + new Vector3(-t.W / 2 - .3f, t.H - 1, 0), side = Vector3.UnitZ * (t.D * .42f), up = Vector3.UnitY * 4;
            Quad(glow, top - side, top + side, top + side + up, top - side + up, default, Vector2.UnitX, Vector2.One, Vector2.UnitY, -Vector3.UnitX, Crowns[t.Crown - 1], new(5, 0, 0, 0), []);
        }
    }

    public void Dispose() { foreach (var b in Batches) b.Vb.Dispose(); Furnished?.Dispose(); FrontDoor?.Dispose(); }
}
