using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XV2 = Microsoft.Xna.Framework.Vector2;
using XV3 = Microsoft.Xna.Framework.Vector3;
using XV4 = Microsoft.Xna.Framework.Vector4;

namespace NightBus.Game;

public readonly record struct View(Vector3 Eye, Vector3 Forward, Vector3 Up, float Fov, bool Inside);
/// <summary>What the bus and the street are doing this frame. Signals is in NightBus.Core.Lens order.</summary>
public readonly record struct BusState(float Doors, int LedRow, float[] Signals, Riders Riders = Riders.All, Livery Livery = Livery.Red, string Blind = "dest", int Cab = -1, BusPose? Roof = null, float ShopDoor = 0, float[]? HingedDoors = null);
public readonly record struct BusPose(Vector3 Pos, Vector3 Right, Vector3 Up, Vector3 Forward, float S, float Speed);

/// <summary>Frame order: street, fog, halos, rain, then (inside) cabin and wet glass, then bloom and grading.</summary>
public sealed partial class Renderer : IDisposable
{
    private const int MaxRoadLights = 32, BloomLevels = 6;

    private readonly GraphicsDevice _gd;
    private readonly Assets _a;
    private readonly Effect _world, _road, _bus, _glow, _post;
    private readonly RainRenderer _rain;
    private readonly Dictionary<string, List<(bool Glass, bool Rider, VertexBuffer Vb, int Tris, string Tex)>> _vehicles = [];
    private readonly VertexPositionTexture[] _screen =
        [new(new(-1, -1, 0), new(0, 1)), new(new(-1, 3, 0), new(0, -1)), new(new(3, -1, 0), new(2, 1))];
    private readonly GlowVertex[] _glowV = new GlowVertex[6 * 1000];
    private readonly XV4[] _lp = new XV4[MaxRoadLights], _lc = new XV4[MaxRoadLights];
    private readonly List<(float Score, Emitter E)> _ranked = [];

    /// <summary>Set once by the player so that the darkest details are just visible on their screen.</summary>
    public float Gamma { get; set; } = 1;
    /// <summary>1 inside a tunnel: no rain falls there.</summary>
    public float Covered { get; set; }
    private RenderTarget2D _scene = null!, _depth = null!, _fogged = null!, _cabin = null!;
    private RenderTarget2D[] _down = [], _up = [], _mirrors = [];
    private const int ShadowW = 2048, ShadowH = 768;
    private readonly RenderTarget2D _shadows;
    private readonly Texture2D _white;
    private readonly CabinLight _light = new(), _otherLight = new();
    private readonly float _tubeScale, _windowScale;
    public RenderTarget2D Output { get; private set; } = null!;
    /// <summary>What the targets were made for: picture size, pixels drawn per pixel shown, and how fine the window reflections are (0 none).</summary>
    public (int W, int H, float Scale, int Mirrors) Size { get; private set; }
    public bool Shadows { get; set; } = true;
    /// <summary>Share of the raindrops in the air that are drawn.</summary>
    public float Drops { get; set; } = 1;
    private bool _shadowsClear;

    private static readonly BlendState Premultiplied = new()
    { ColorSourceBlend = Blend.One, AlphaSourceBlend = Blend.One, ColorDestinationBlend = Blend.InverseSourceAlpha, AlphaDestinationBlend = Blend.InverseSourceAlpha };
    private static readonly RasterizerState Decal = new() { CullMode = CullMode.None, DepthBias = -.000004f, SlopeScaleDepthBias = -1 };
    private static readonly BlendState Add = new()
    { ColorSourceBlend = Blend.One, AlphaSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaDestinationBlend = Blend.One };

    private struct GlowVertex : IVertexType
    {
        public XV3 Pos; public XV4 Corner, Color;
        private static readonly VertexDeclaration D = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(28, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1));
        readonly VertexDeclaration IVertexType.VertexDeclaration => D;
    }

    public Renderer(GraphicsDevice gd, Assets a)
    {
        (_gd, _a) = (gd, a);
        _rain = new(gd, a);
        _white = new(gd, 1, 1); _white.SetData([Color.White]);
        (_world, _road, _bus, _glow, _post) = (a.Effect("World"), a.Effect("Road"), a.Effect("Bus"), a.Effect("Glow"), a.Effect("Post"));
        foreach (string v in (string[])["bus", "bus_door", "taxi", "van", "lorry", "minibus", "taxi_open", "taxi_door", "taxi_in", "taxi_door_in", "taxi_man0", "taxi_man1", "taxi_man2"]) _vehicles[v] = BuildVehicle(v, a.Modules[v]);
        // What is pasted along the sides of a bus is a picture of its own, one of several: see make_pictures.py.
        using (var sheet = System.Text.Json.JsonDocument.Parse(File.ReadAllText(a.Path("textures/ext_sheet.json"))))
        {
            float[] cell = [.. sheet.RootElement.GetProperty("advert").EnumerateArray().Select(v => v.GetSingle())];
            var pasted = a.Modules["bus"].Where(p => p.Material == "ext_sheet").SelectMany(p => Enumerable.Range(0, p.Pos.Length / 3).Where(t => Enumerable.Range(t * 3, 3).All(i => p.Uv[i].Y > cell[1] - .01f && p.Uv[i].Y < cell[3] + .01f)).SelectMany(t => new[] { t * 3, t * 3 + 1, t * 3 + 2 }).Select(i => (p, i))).ToArray();
            // Two posters on the panel of the stairs, where people get on. The wall behind them knows its light already.
            var panel = a.Modules["bus"].Where(p => p.Material == "cabin_wall" && p.Map != null).SelectMany(p => Enumerable.Range(0, p.Pos.Length / 3).Select(t => (P: p, T: t * 3)))
                .Where(q => Enumerable.Range(q.T, 3).All(i => Math.Abs(q.P.Pos[i].X - StairPanel) < .004f) && q.P.Normal[q.T].X < -.9f).ToArray();
            Vector2? Lit(Vector3 at)
            {
                foreach (var (p, t) in panel)
                {
                    Vector2 A = new(p.Pos[t].Z, p.Pos[t].Y), B = new(p.Pos[t + 1].Z, p.Pos[t + 1].Y), C = new(p.Pos[t + 2].Z, p.Pos[t + 2].Y), q = new(at.Z, at.Y);
                    float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
                    float all = Cross(B - A, C - A), b = Cross(q - A, C - A) / all, c = Cross(B - A, q - A) / all;
                    if (b >= -.001f && c >= -.001f && b + c <= 1.001f) return p.Map![t] * (1 - b - c) + p.Map[t + 1] * b + p.Map[t + 2] * c;
                }
                return null;
            }
            for (int k = 0; k < Adverts; k++)
            {
                List<Vector3> pos = []; List<Vector2> uv = [], map = [];
                for (int i = 0; i < 2; i++)
                {
                    // Bus space has the front at -z; whoever looks at the panel from the aisle sees the front on their left.
                    var (z, y, w, h) = i == 0 ? (-2.98f, 1.50f, .40f, .62f) : (-2.46f, 1.32f, .40f, .62f);
                    int cell16 = (k * 5 + i * 7 + 2) % 16;
                    Vector3 Corner(float u, float v) => new(StairPanel - .004f, y + h * (.5f - v), z + w * (u - .5f));
                    foreach (var (u, v) in ((float, float)[])[(0, 1), (1, 1), (1, 0), (0, 1), (1, 0), (0, 0)])
                    {
                        if (Lit(Corner(u, v)) is not { } light) { pos.Clear(); uv.Clear(); map.Clear(); break; }
                        pos.Add(Corner(u, v)); uv.Add(new((cell16 % 4 + .005f + u * .99f) / 4, (cell16 / 4 + .005f + v * .99f) / 4)); map.Add(light);
                    }
                }
                if (pos.Count > 0) _vehicles[$"bus_poster{k}"] = BuildVehicle($"bus_poster{k}", [new("ads", Vector3.One, [.. pos], [.. pos.Select(_ => -Vector3.UnitX)], [.. uv], Map: [.. map])]);
            }
            for (int k = 0; k < Adverts; k++)
                _vehicles[$"bus_ad{k}"] = BuildVehicle($"bus_ad{k}", [new("bus_ads", Vector3.One, [.. pasted.Select(q => q.p.Pos[q.i] + q.p.Normal[q.i] * .002f)], [.. pasted.Select(q => q.p.Normal[q.i])],
                    [.. pasted.Select(q => new Vector2(Math.Clamp((q.p.Uv[q.i].X - cell[0]) / (cell[2] - cell[0]), .001f, .999f), (k + Math.Clamp((q.p.Uv[q.i].Y - cell[1]) / (cell[3] - cell[1]), .012f, .988f)) / Adverts))])]);
        }
        // Private cars have the shape of the taxi in other paint, without the light on the roof.
        Vector3[] paints = [new(.36f, .37f, .38f), new(.018f, .02f, .03f), new(.46f, .46f, .44f), new(.03f, .06f, .15f)];
        for (int i = 0; i < paints.Length; i++) { var paint = paints[i]; _vehicles[$"car{i}"] = BuildVehicle("taxi", a.Modules["taxi"].Where(p => p.Material is not ("em_warm" or "steel")).Select(p => p.Material is "taxi_red" or "taxi_silver" ? p with { Color = paint } : p)); }
        using var scales = System.Text.Json.JsonDocument.Parse(File.ReadAllText(a.Path("textures/cabin.json")));
        _tubeScale = scales.RootElement.GetProperty("tubes").GetSingle(); _windowScale = scales.RootElement.GetProperty("windows").GetSingle();
        _shadows = new(gd, ShadowW * 2, ShadowH * 4, false, SurfaceFormat.Single, DepthFormat.Depth24);
    }

    private const int Adverts = 8;
    private const float StairPanel = .265f;     // as in build_bus.py
    private int _advert, _adsFrom;

    private const int StrideShots = 36;
    private readonly Dictionary<(int, int, bool), List<(VertexBuffer Vb, IndexBuffer Ib, string Tex)>> _walkers = [];

    /// <summary>Someone on the crossing. Each moment of a stride is built once, when first seen, and kept.</summary>
    private void DrawWalker(Vehicle v)
    {
        string who = Cast.Street[v.Person], pose = v.Metres < 0 ? v.Umbrella ? "umbrella" : "stand" : v.Umbrella ? "walk_umbrella" : "walk";
        int shot = v.Metres < 0 ? -1 : (int)(v.Metres / _a.People.Stride(who, pose) * StrideShots) % StrideShots;
        if (!_walkers.TryGetValue((v.Person, shot, v.Umbrella), out var parts))
            _walkers[(v.Person, shot, v.Umbrella)] = parts = [.. _a.People.Shape(who, pose, Math.Max(shot, 0) / (float)StrideShots, v.Umbrella ? v.Person : -1).Select(x =>
            {
                var verts = Vertices("walker", x.Part).ToArray();
                var vb = new VertexBuffer(_gd, Vtx.Declaration, verts.Length, BufferUsage.WriteOnly);
                vb.SetData(verts);
                var ib = new IndexBuffer(_gd, IndexElementSize.SixteenBits, x.Index.Length, BufferUsage.WriteOnly);
                ib.SetData(x.Index.Select(i => (ushort)i).ToArray());
                return (vb, ib, Cloth(x.Part));
            })];
        SetWorld(v.Pose, -1);
        _gd.RasterizerState = RasterizerState.CullNone; _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default;
        foreach (var (vb, ib, tex) in parts)
        {
            Set(_bus, "WhoTex", _a.Textures[tex]);
            Samplers();
            _bus.CurrentTechnique = _bus.Techniques["Body"];
            _bus.CurrentTechnique.Passes[0].Apply();
            _gd.SetVertexBuffer(vb); _gd.Indices = ib;
            _gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, ib.IndexCount / 3);
        }
    }

    /// <summary>The ground is mostly seen at a grazing angle, where four samples are a blur.</summary>
    private static readonly SamplerState Grazing = new() { Filter = TextureFilter.Anisotropic, MaxAnisotropy = 16, AddressU = TextureAddressMode.Wrap, AddressV = TextureAddressMode.Wrap };
    private int _whoSlot = -1;

    /// <summary>Seat cloth, floor and rails repeat. Which slot the compiler gave that texture shows once the effect has been applied.</summary>
    private void Repeat(Texture2D t)
    {
        if (_whoSlot < 0) for (int i = 0; i < 16 && _whoSlot < 0; i++) if (_gd.Textures[i] == t) _whoSlot = i;
        if (_whoSlot >= 0) _gd.SamplerStates[_whoSlot] = SamplerState.AnisotropicWrap;
    }

    private void Samplers() { for (int i = 0; i < 16; i++) _gd.SamplerStates[i] = SamplerState.LinearClamp; }

    /// <summary>Which clothes a part needs bound; anything that is not a person takes whatever is there.</summary>
    private static string Cloth(Part p) => p.Material.StartsWith("who") ? p.Material : p.Material == "cab_dials" ? "cab_sheet" : p.Material == "cab_taxi_lit" ? "cab_taxi" : p.Material.StartsWith("cab_") || p.Material is "ext_sheet" or "bus_ads" or "ads" ? p.Material : "who_" + Cast.Driver;

    private static IEnumerable<Vtx> Vertices(string name, Part p)
    {
        // Inside a taxi the light is known at every corner; its shell is looked at from close by, so it shines like the bus.
        bool room = name is "taxi_in" or "taxi_door_in" || name.StartsWith("taxi_man"), polished = name is "taxi_open" or "taxi_door";
        bool small = !name.StartsWith("bus"), outside = small || p.Material is "bus_paint" or "bus_trim" or "em_head" or "em_tail" or "dest" or "bus_ads" || p.Material.StartsWith("ext_");
        float em = p.Material switch { "em_cabin" => 9, "em_head" => 14, "em_tail" => 3, "em_warm" => 4, "mini_window" => .22f, "cab_dials" => 1.2f, "cab_taxi_lit" => .38f, "em_dome" => -3, _ => 0 };
        bool textured = p.Material.StartsWith("cab_") || p.Material is "ext_sheet" or "bus_ads" or "ads";
        var fx = new Microsoft.Xna.Framework.Graphics.PackedVector.HalfVector4(em, room ? 3 : polished ? 1 : small ? 2 : outside ? 1 : 0, p.Material == "dest" ? 1 : p.Material == "led" ? 2 : p.Material.StartsWith("who") ? 3 : textured ? 4 : 0,
            p.Material switch { "taxi_red" => .50f, "taxi_silver" => .45f, "cab_vinyl" => .4f, "bus_paint" => .55f, "bus_trim" => .56f, "ext_black" => .75f, "ext_chrome" => .95f, "ext_lens" or "ext_amber" => .8f, "ext_grey" => .35f, "ext_sheet" or "bus_ads" => .4f, "ext_tyre" => .08f, "cab_rail" => .6f, "metal_dark" => .6f, "shell" => .45f, "red_box" => .5f, "cab_floor" => .42f, "ledge" => .4f, "bus_black" => .4f, "cab_sheet" => .35f, "cabin_wall" => .3f, "cab_seat" => .22f, _ => 0 });
        for (int i = 0; i < p.Pos.Length; i++)
            yield return new Vtx { Pos = p.Pos[i], Normal = p.Normal[i], Uv = p.Uv[i], Tint = textured ? Color.White : new Color(p.Color.X, p.Color.Y, p.Color.Z), Fx = fx,
                Light = room && p.Light is { } l ? new(l[i].X, l[i].Y, l[i].Z, 0) : p.Map is { } m && m[i].X >= 0 ? new(m[i].X, m[i].Y, 1, 0) : default };
    }

    private List<(bool, bool, VertexBuffer, int, string)> BuildVehicle(string name, IEnumerable<Part> model)
    {
        var parts = new List<(bool Glass, bool Rider, VertexBuffer, int, string)>();
        foreach (var group in model.GroupBy(p => (Glass: p.Material == "glass", Person: p.Material.StartsWith("who"), Tex: Cloth(p))))
            // The passengers of the upper deck apart from everything else: a story can send them away.
            foreach (var half in group.SelectMany(p => Vertices(name, p)).Chunk(3).GroupBy(t => name == "bus" && group.Key.Person && t[0].Pos.Y > Walk.UpperFloor))
            {
                var v = half.SelectMany(t => t).ToArray();
                var vb = new VertexBuffer(_gd, Vtx.Declaration, v.Length, BufferUsage.WriteOnly);
                vb.SetData(v);
                parts.Add((group.Key.Glass, half.Key, vb, v.Length / 3, group.Key.Tex));
            }
        parts.Sort((x, y) => x.Glass.CompareTo(y.Glass));
        return parts;
    }

    /// <summary>Can be called at any time between frames.</summary>
    public void Resize(int w, int h, float scale, int mirrors)
    {
        Size = (w, h, scale, mirrors);
        scale = Math.Min(scale, 8192f / Math.Max(w, h));
        foreach (var t in Targets()) t?.Dispose();
        _things = null;
        int rw = (int)(w * scale), rh = (int)(h * scale);
        RenderTarget2D Hdr(int x, int y, DepthFormat d = DepthFormat.None) => new(_gd, Math.Max(x, 1), Math.Max(y, 1), false, SurfaceFormat.HalfVector4, d);
        _scene = Hdr(rw, rh, DepthFormat.Depth24);
        _depth = new(_gd, rw, rh, false, SurfaceFormat.Single, DepthFormat.None);
        _fogged = Hdr(rw, rh);
        _cabin = Hdr(rw, rh, DepthFormat.Depth24);
        _mirrors = [.. Enumerable.Range(0, 3).Select(_ => mirrors == 0 ? Hdr(1, 1) : Hdr(rw * mirrors / 4, rh * mirrors / 4, DepthFormat.Depth24))];
        if (mirrors == 0) foreach (var m in _mirrors) { _gd.SetRenderTarget(m); _gd.Clear(Color.Transparent); }
        _gd.SetRenderTarget(null);
        _down = [.. Enumerable.Range(1, BloomLevels).Select(i => Hdr(w >> i, h >> i))];
        _up = [.. Enumerable.Range(1, BloomLevels - 1).Select(i => Hdr(w >> i, h >> i))];
        Output = new(_gd, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);     // the words are laid over it later
    }

    private IEnumerable<RenderTarget2D?> Targets() => [_scene, _depth, _fogged, _cabin, .. _mirrors, .. _down, .. _up, _things, Output];

    // MonoGame drops uniforms the compiler optimised away, so a missing name is not an error here.
    private static void Set(Effect e, string n, float v) => e.Parameters[n]?.SetValue(v);
    private static void Set(Effect e, string n, Vector3 v) => e.Parameters[n]?.SetValue(new XV3(v.X, v.Y, v.Z));
    private static void Set(Effect e, string n, XMatrix v) => e.Parameters[n]?.SetValue(v);
    private static void Set(Effect e, string n, Texture2D v) => e.Parameters[n]?.SetValue(v);

    public void Draw(Street street, Preset p, View view, BusPose bus, BusState state, IReadOnlyList<Vehicle> traffic, Weather weather, float time, float fade)
    {
        var eye = view.Eye;
        _adsFrom = (int)(street.Seed % Adverts);
        var right = Vector3.Normalize(Vector3.Cross(view.Forward, view.Up));
        var up = Vector3.Cross(right, view.Forward);
        float aspect = Output.Width / (float)Output.Height, tan = MathF.Tan(view.Fov / 2);
        // Without the place of the eye, which the shaders take off themselves. The street begins further away than the
        // cabin does: what is an arm's length off costs precision at the far end.
        XMatrix From(float near) => XMatrix.CreateLookAt(default, X(view.Forward), X(up)) * XMatrix.CreatePerspectiveFieldOfView(view.Fov, aspect, near, 700);
        XMatrix vp = From(.04f), streetVp = From(view.Inside ? .2f : .1f);
        var sodium = Vector3.Lerp(new(1, .82f, .62f), new(1, .40f, .07f), p.SodiumWarmth) * p.SodiumIntensity;
        float rain = weather.Rain * p.RainAmount * (1 - Covered), fogDensity = p.FogDensity * (1 + p.RainFog * rain);
        var ambient = new Vector3(.020f, .024f, .036f) * p.Ambient;

        foreach (var e in (Effect[])[_world, _road, _bus, _glow, _post, _rain.Effect])
        {
            Set(e, "World", XMatrix.Identity); Set(e, "ViewProj", vp); Set(e, "Eye", eye); Set(e, "Time", time);
            Set(e, "SodiumColor", sodium); Set(e, "NeonIntensity", p.NeonIntensity); Set(e, "WindowIntensity", p.WindowIntensity);
            Set(e, "Ambient", ambient); Set(e, "RainAmount", rain); Set(e, "FogDensity", fogDensity); Set(e, "ViewDistance", p.ViewDistance);
            e.Parameters["SignalOn"]?.SetValue(state.Signals);
            Set(e, "HeadPos", bus.Pos + bus.Forward * 6.1f + bus.Up * .75f);
            Set(e, "HeadDir", Vector3.Normalize(bus.Forward - bus.Up * .10f));
        }
        var haze = RankLights(street, p, eye, view.Forward, sodium, state.Signals);

        // 0. shadows the street lights cast into the bus, and the cabin mirrored in its own windows
        var seat = eye - bus.Pos;
        void OwnBus() { Dress(state.Livery, state.Blind); SetupBus(street, p, bus, sodium, ambient, state.Signals, p.CabinLight, new(Vector3.Dot(seat, bus.Right), view.Inside ? Vector3.Dot(seat, bus.Up) : 3.5f, view.Inside ? Vector3.Dot(seat, bus.Forward) : 0)); }
        OwnBus();
        CastShadows(bus, state);
        if (view.Inside && Size.Mirrors > 0) DrawMirrors(bus, state, eye, vp);

        // Nothing past the night's edge or behind the eye needs drawing.
        float side = MathF.Atan(tan * MathF.Sqrt(1 + aspect * aspect)), sinSide = MathF.Sin(side), cosSide = MathF.Cos(side);
        bool Shows(Vector3 c, float r)
        {
            var d = c - eye;
            float ahead = Vector3.Dot(d, view.Forward), across = MathF.Sqrt(Math.Max(0, d.LengthSquared() - ahead * ahead));
            return d.Length() - r < p.ViewDistance && across * cosSide - ahead * sinSide < r;
        }

        // 1. street
        MixSeen(street);
        foreach (var e in (Effect[])[_world, _road, _bus]) Set(e, "ViewProj", streetVp);
        _gd.SetRenderTargets(_scene, _depth);
        _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new XV4(0, 0, 0, 0), 1, 0);
        Fullscreen("Night", _white);
        _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default; _gd.RasterizerState = RasterizerState.CullNone;
        for (int i = 0; i < 2; i++) _gd.SamplerStates[i] = Grazing;
        _road.Parameters["LightPos"].SetValue(_lp); _road.Parameters["LightCol"].SetValue(_lc);
        Set(_world, "WaterReflection", p.WaterReflection); Set(_world, "CityGlow", p.CityGlow); Set(_world, "GroundY", bus.Pos.Y);
        Set(_road, "Wetness", p.Wetness * weather.Wet); Set(_road, "Puddles", Math.Min(1, p.Puddles * weather.Puddles));
        Set(_bus, "GlassAmount", weather.Glass * p.RainAmount); Set(_bus, "GlassWater", p.GlassWater); Set(_bus, "GlassFlow", weather.GlassFlow);
        Set(_road, "StreakLength", p.StreakLength); Set(_road, "SkyGlow", V(p.FogColor) + haze * .5f);
        Set(_road, "Relief", p.GroundRelief); Set(_road, "Gloss", p.GroundGloss);
        Set(_bus, "LedRow", state.LedRow); Set(_bus, "LedRows", street.Route.Stops.Count); Set(_bus, "LedTex", _a.Textures["led"]);
        var room = street.Unlocked ? street.Furnished : null;
        if (room != null && !(Vector3.Distance(eye, room.Middle) < 45 && Shows(room.Middle, 4))) room = null;
        if (street.FrontDoor is { } door && Vector3.Distance(eye, door.Middle) < 14) DrawRoom(door, p, streetVp, eye, false);
        if (room != null) DrawRoom(room, p, streetVp, eye, true);
        foreach (var b in street.Batches.Where(b => (b.Unlocked ?? street.Unlocked) == street.Unlocked && Shows(b.Centre, b.Radius)).OrderBy(b => b.Technique is "Pane" ? 2 : b.Technique is "Paint" ? 1 : 0))
        {
            bool paint = b.Technique == "Paint";
            // Paint lies on the tarmac: nudge it towards the eye rather than trust 24-bit depth at range.
            _gd.RasterizerState = paint ? Decal : RasterizerState.CullNone;
            if (paint || b.Technique == "Pane") _gd.DepthStencilState = DepthStencilState.DepthRead;
            if (b.Technique == "Pane") _gd.BlendState = Premultiplied;
            var e = b.Technique is "Road" or "Paint" ? _road : _world;
            Set(e, "Tex", _a.Textures[b.Texture]);
            if (e == _road)
            {
                Set(_road, "NormalTex", _a.Textures[b.Texture == "paving" ? "paving_n" : "asphalt_n"]);
                // A tile of asphalt is 1.8 m wide. Paving has 1.5 units of uv to the metre and tiles of 1.55 m.
                Set(_road, "TexScale", b.Texture == "paving" ? 1 / (1.5f * 1.55f) : 1 / 1.8f);
            }
            if (b.Slide != default) Set(_world, "World", XMatrix.CreateTranslation(X(b.Slide * state.ShopDoor)));
            if (b.Hinge is { } hinge) Set(_world, "World", XMatrix.CreateTranslation(X(-hinge)) * XMatrix.CreateRotationY(b.Swing * (b.Door < state.HingedDoors?.Length ? state.HingedDoors[b.Door] : 0)) * XMatrix.CreateTranslation(X(hinge)));
            DrawBuffer(e, b.Technique, b.Vb, b.Triangles);
            if (b.Slide != default || b.Hinge != null) Set(_world, "World", XMatrix.Identity);
        }
        if (room != null) { DrawClear(room, p, streetVp, eye, rain, time); _gd.BlendState = Premultiplied; }
        foreach (var v in street.Parked.Concat(traffic))
        {
            if (!Shows(v.Pose.Pos + Vector3.UnitY * 2, 7)) continue;
            SetupBus(street, p, v.Pose, sodium, ambient, state.Signals, v.Cabin, null, v.Module == "taxi_open");
            Dress(v.Livery, v.Blind);
            if (v.Module == "walker") { DrawWalker(v); continue; }
            if (v.Module == "taxi_open")
            {
                DrawVehicle("taxi_open", v.Pose, "", Premultiplied);
                DrawVehicle("taxi_door", TaxiDoor(v), "", Premultiplied);
                if (v.Person != state.Cab) DrawTaxiInside(v, "GlassOut", Premultiplied);      // from its own seat it comes last, with the rain on its windows
                continue;
            }
            DrawVehicle(v.Module, v.Pose, "GlassOut", Premultiplied);
            if (v.Module == "bus") DrawDoors(v.Pose, v.Door, "GlassOut", Premultiplied);
        }
        OwnBus();
        if (!view.Inside) { DrawVehicle("bus", bus, "GlassOut", Premultiplied, riders: state.Riders == Riders.All); DrawDoors(bus, state.Doors, "GlassOut", Premultiplied); }

        // 2. fog, 3. halos
        Set(_post, "RayFwd", view.Forward); Set(_post, "RayRight", right * tan * aspect); Set(_post, "RayUp", up * tan);
        Set(_post, "FogColor", V(p.FogColor)); Set(_post, "FogTint", haze); Set(_post, "GroundY", bus.Pos.Y);
        Set(_post, "DepthTex", _depth);
        Pass("Fog", _scene, _fogged);
        DrawHalos(street, p, eye, view.Forward, right, up, tan * aspect, tan, sodium, state.Signals);

        (_rain.Drops, _rain.Covered) = (Drops, Covered);
        // It rains nowhere inside the shop one stands in; the shader keeps it out of a box the size of a bus, stretched to fit.
        _rain.Room = state.Roof;
        _rain.Draw(street, p, weather, view, bus, traffic, _depth, _lp, _lc, haze, fogDensity, 2 * tan / _fogged.Height, time, Add);

        // 4. cabin and glass, drawn over the finished street
        var final = _fogged;
        if (view.Inside || state.Cab >= 0)
        {
            Set(_bus, "ViewProj", vp);
            Pass("Down", _fogged, _down[0]); Pass("Down", _down[0], _down[1]); Pass("Down", _down[1], _down[2]); Pass("Up", _down[2], _up[1]);
            _gd.SetRenderTarget(_cabin);
            _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new XV4(0, 0, 0, 1), 1, 0);
            Fullscreen("Copy", _fogged);
            Set(_bus, "SceneTex", _fogged); Set(_bus, "BlurTex", _up[1]);
            Set(_bus, "MirrorL", _mirrors[0]); Set(_bus, "MirrorR", _mirrors[1]); Set(_bus, "MirrorF", _mirrors[2]); Set(_bus, "WindowReflection", Size.Mirrors > 0 ? p.WindowReflection : 0);
            if (view.Inside)
            {
                DrawVehicle("bus", bus, "Glass", BlendState.Opaque, riders: state.Riders == Riders.All);
                DrawDoors(bus, state.Doors, "Glass", BlendState.Opaque);
            }
            else
            {
                var taxi = traffic.First(v => v.Module == "taxi_open" && v.Person == state.Cab);
                SetupBus(street, p, taxi.Pose, sodium, ambient, state.Signals, taxi.Cabin, null, true); Set(_bus, "WindowReflection", 0f);
                DrawTaxiInside(taxi, "Glass", BlendState.Opaque);
            }
            final = _cabin;
        }

        // 5. bloom, 6. grade
        Set(_post, "BloomThreshold", p.BloomThreshold);
        Pass("Bright", final, _down[0]);
        for (int i = 1; i < BloomLevels; i++) Pass("Down", _down[i - 1], _down[i]);
        for (int i = BloomLevels - 2; i >= 0; i--)
        {
            Pass("Up", i == BloomLevels - 2 ? _down[i + 1] : _up[i + 1], _up[i]);
            _gd.BlendState = Add; _gd.SamplerStates[0] = SamplerState.LinearClamp;
            Fullscreen("Copy", _down[i], Add);
        }
        Set(_post, "BloomTex", _up[0]); Set(_post, "BloomAmount", p.BloomAmount / 3f); Set(_post, "Exposure", p.Exposure);
        Set(_post, "Temperature", p.Temperature); Set(_post, "Contrast", p.Contrast); Set(_post, "Grain", p.Grain); Set(_post, "Vignette", p.Vignette); Set(_post, "Fade", fade); Set(_post, "Gamma", Gamma);
        Pass("Final", final, Output);
    }

    /// <summary>Picks the lights that streak on the road. The last ranks fade out so none ever pops.</summary>
    private Vector3 RankLights(Street street, Preset p, Vector3 eye, Vector3 fwd, Vector3 sodium, float[] signals)
    {
        _ranked.Clear();
        Vector3 haze = default;
        foreach (var e in street.AllEmitters)
        {
            if (e.Signal >= 0 && signals[e.Signal] < .5f) continue;
            var d = e.Pos - eye;
            float d2 = d.LengthSquared();
            if (d2 > 130 * 130) continue;
            var c = (e.Neon * p.NeonIntensity + e.Sodium * sodium) * e.Shine;
            float strength = (c.X + c.Y + c.Z) / (d2 + 60);
            haze += c / (d2 + 150);
            if (Vector3.Dot(d, fwd) < -12) continue;
            _ranked.Add((strength, e));
        }
        _ranked.Sort((a, b) => b.Score.CompareTo(a.Score));
        float cut = _ranked.Count > MaxRoadLights ? _ranked[MaxRoadLights].Score : 0;
        for (int i = 0; i < MaxRoadLights; i++)
        {
            if (i >= _ranked.Count) { _lp[i] = new(0, -999, 0, .01f); _lc[i] = default; continue; }
            var (score, e) = _ranked[i];
            var c = (e.Neon * p.NeonIntensity + e.Sodium * sodium) * e.Shine;
            float fade = Math.Clamp((score - cut) / (cut * .6f + 1e-6f), 0, 1) / (4 * e.Size * e.Size + .25f);
            _lp[i] = new(e.Pos.X, e.Pos.Y, e.Pos.Z, e.Size);
            _lc[i] = new(c.X * fade, c.Y * fade, c.Z * fade, 0);
        }
        return haze * .035f;
    }

    private void DrawHalos(Street street, Preset p, Vector3 eye, Vector3 fwd, Vector3 right, Vector3 up, float wide, float high, Vector3 sodium, float[] signals)
    {
        int n = 0;
        foreach (var e in street.AllEmitters)
        {
            if (e.Signal >= 0 && signals[e.Signal] < .5f) continue;
            var d = e.Pos - eye;
            if (n + 6 > _glowV.Length) break;
            if (Vector3.Dot(d, fwd) < .3f || d.LengthSquared() > 150 * 150) continue;
            var c = (e.Neon * p.NeonIntensity * .30f + e.Sodium * sodium * .30f) * e.Shine;
            float r = e.Sodium > 0 ? 7 : 2.2f + e.Size * 2.4f;
            float far = Math.Clamp((d.Length() / (p.ViewDistance * 1.35f) - .3f) / .7f, 0, 1);
            c *= 1 - far * far * (3 - 2 * far);
            // A lamp's halo should not swallow the view while the camera is right beside it.
            c *= Math.Clamp((d.Length() - 1) / 5, 0, 1);
            // Only what is on the screen: Macs lose a piece of a halo that has to be cut off at the edge.
            float ahead = Vector3.Dot(d, fwd), cx = Vector3.Dot(d, right), cy = Vector3.Dot(d, up), w = ahead * wide, h = ahead * high;
            float x0 = Math.Max(-1, (-w - cx) / r), x1 = Math.Min(1, (w - cx) / r), y0 = Math.Max(-1, (-h - cy) / r), y1 = Math.Min(1, (h - cy) / r);
            if (x0 >= x1 || y0 >= y1) continue;
            foreach (var (x, y) in ((float, float)[])[(x0, y0), (x1, y0), (x1, y1), (x0, y0), (x1, y1), (x0, y1)])
                _glowV[n++] = new GlowVertex { Pos = X(e.Pos), Corner = new(x, y, r, e.Size + .15f), Color = new(c.X, c.Y, c.Z, 0) };
        }
        if (n == 0) return;
        Set(_glow, "CamRight", right); Set(_glow, "CamUp", up); Set(_glow, "GlowAmount", p.GlowAmount); Set(_glow, "DepthTex", _depth);
        _gd.BlendState = Add; _gd.DepthStencilState = DepthStencilState.None; _gd.SamplerStates[0] = SamplerState.PointClamp;
        _glow.CurrentTechnique.Passes[0].Apply();
        _gd.DrawUserPrimitives(PrimitiveType.TriangleList, _glowV, 0, n / 3);
    }

    private static readonly Vector4 NoClip = new(0, 0, 0, 1);

    private void Clip(Vector4 plane) { Set(_bus, "ClipN", new Vector3(plane.X, plane.Y, plane.Z)); Set(_bus, "ClipD", plane.W); }

    /// <summary>One depth map per followed light: the bus as that light sees it through one of its faces.</summary>
    private void CastShadows(BusPose bus, BusState state)
    {
        Set(_bus, "ShadowTex", _shadows);
        if (!Shadows && _shadowsClear) return;
        _gd.SetRenderTarget(_shadows);
        _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new XV4(1000, 0, 0, 0), 1, 0);
        // An empty map shades nothing; it is enough to empty it once.
        _shadowsClear = !Shadows;
        for (int i = 0; i < CabinLight.Suns && Shadows; i++)
        {
            var c = _light.SunCol[i];
            if (c.X + c.Y + c.Z <= 0) continue;
            _gd.Viewport = new Viewport(i % 2 * ShadowW, i / 2 * ShadowH, ShadowW, ShadowH);
            _bus.Parameters["CastPos"].SetValue(X(_light.SunPos[i])); Set(_bus, "CastFace", c.W);
            DrawVehicle("bus", bus, "", BlendState.Opaque, "Cast", state.Riders == Riders.All);
            DrawDoors(bus, state.Doors, "", BlendState.Opaque, "Cast");
        }
    }

    /// <summary>The cabin seen in the left, right and front panes: drawn from the eye's mirror image, clipped at the glass.</summary>
    private void DrawMirrors(BusPose bus, BusState state, Vector3 eye, XMatrix vp)
    {
        for (int i = 0; i < 3; i++)
        {
            var inward = i == 0 ? bus.Right : i == 1 ? -bus.Right : -bus.Forward;
            var on = bus.Pos - inward * (i < 2 ? 1.215f : 5.97f);
            float w = -Vector3.Dot(inward, on);
            _gd.SetRenderTarget(_mirrors[i]);
            _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, default(XV4), 1, 0);
            Set(_bus, "ViewProj", XMatrix.CreateReflection(new Microsoft.Xna.Framework.Plane(X(inward), 0)) * vp);      // about the eye, like vp
            Set(_bus, "Eye", eye - inward * (2 * (Vector3.Dot(inward, eye) + w)));
            Clip(new(inward, w - .004f));
            DrawVehicle("bus", bus, "", BlendState.Opaque, riders: state.Riders != Riders.Gone);
            DrawDoors(bus, state.Doors, "", BlendState.Opaque);
        }
        Clip(NoClip); Set(_bus, "ViewProj", vp); Set(_bus, "Eye", eye);
    }

    /// <summary>Below, above and how they meet: 0 as modelled, 1 a skirt, 2 a sweep up the tail, 3 a broad band.</summary>
    private static readonly Dictionary<Livery, (Vector3 Main, Vector3 Second, int Style)> Coats = new()
    {
        [Livery.Red] = (default, default, 0), [Livery.Green] = (new(.035f, .20f, .11f), new(.66f, .60f, .42f), 1), [Livery.Blue] = (new(.05f, .12f, .36f), new(.60f, .62f, .60f), 3),
        [Livery.Yellow] = (new(.62f, .37f, .03f), new(.20f, .05f, .03f), 2), [Livery.White] = (new(.52f, .53f, .52f), new(.34f, .04f, .07f), 2),
    };

    /// <summary>The colours of the next bus to be drawn, and what its blind says.</summary>
    private void Dress(Livery livery, string blind)
    {
        var (main, second, style) = Coats[livery];
        _advert = (_adsFrom + (int)livery * 3) % Adverts;       // no two alike at the terminus, and others on the next street
        Set(_bus, "Coat1", main); Set(_bus, "Coat2", second); Set(_bus, "CoatStyle", style); Set(_bus, "Tex", _a.Textures[blind]);
    }

    private void SetupBus(Street street, Preset p, BusPose bus, Vector3 sodium, Vector3 ambient, float[] signals, float cabin, Vector3? eye, bool low = false)
    {
        var light = eye == null ? _otherLight : _light;
        light.Update(street, p, bus, sodium, ambient, signals, eye);
        Clip(NoClip);
        _bus.Parameters["Zone"].SetValue(light.Zones.Select(X).ToArray());
        _bus.Parameters["SunPos"].SetValue(light.SunPos.Select(X).ToArray()); _bus.Parameters["SunCol"].SetValue(light.SunCol.Select(X).ToArray());
        Set(_bus, "BusPos", bus.Pos); Set(_bus, "BusUp", bus.Up); Set(_bus, "BusFwd", bus.Forward);
        Set(_bus, "TubeLight", Vector3.Lerp(new(.96f, .98f, 1), new(1, .74f, .44f), p.CabinWarmth) * cabin); Set(_bus, "TubeScale", _tubeScale); Set(_bus, "WindowScale", _windowScale);
        Set(_bus, "TubeMap", _a.Textures["cabin_tubes"]);
        for (int i = 0; i < 4; i++) Set(_bus, $"Win{i}", _a.Textures[$"cabin_win{i}"]);

        // Light through the windows, sampled at the camera's part of the street: this is what sweeps across the cabin.
        Vector3 Side(int s)
        {
            Vector3 at = bus.Pos + bus.Right * (s * 1.4f) + bus.Up * (low ? 1.3f : 3.3f) + bus.Forward * (low ? 0 : 3.5f), sum = default;
            foreach (var e in street.Emitters)
            {
                if (Math.Abs(e.S - bus.S - (low ? 0 : 3.5f)) > 16) continue;
                var d = e.Pos - at;
                float d2 = d.LengthSquared();
                float facing = Math.Clamp(Vector3.Dot(d, bus.Right * s) / MathF.Sqrt(d2) * .7f + .3f, 0, 1);
                sum += (e.Neon * p.NeonIntensity * .42f + e.Sodium * sodium) * facing / (d2 + 1.5f);
            }
            return sum;
        }
        Set(_bus, "StreetLeft", Side(-1)); Set(_bus, "StreetRight", Side(1)); Set(_bus, "BusRight", bus.Right);
        Set(_bus, "CabinLight", cabin); Set(_bus, "DropSize", p.DropSize); Set(_bus, "Speed", bus.Speed);
    }

    /// <summary>Two leaves per doorway, swinging into the bus.</summary>
    private void DrawDoors(BusPose bus, float open, string glass, BlendState blend, string body = "Body")
    {
        float angle = open * open * (3 - 2 * open) * 1.45f;
        foreach (var (hinge, dir) in ((float, int)[])[(4.35f, 1), (5.55f, -1), (-.6f, 1), (.6f, -1)])
        {
            var fwd = bus.Forward * (MathF.Cos(angle) * dir) + bus.Right * MathF.Sin(angle);
            var pos = bus.Pos - bus.Right * 1.215f + bus.Forward * hinge;
            DrawVehicle("bus_door", bus with { Pos = pos, Forward = fwd, Right = Vector3.Cross(fwd, bus.Up) }, glass, blend, body);
        }
    }

    /// <summary>The left rear door of a taxi that can be got into, open as far as it says.</summary>
    private static BusPose TaxiDoor(Vehicle v)
    {
        var at = v.Pose;
        float k = Math.Clamp(v.Door, 0, 1), angle = k * k * (3 - 2 * k) * Cab.Swing;
        var fwd = at.Forward * MathF.Cos(angle) + at.Right * MathF.Sin(angle);
        return at with { Pos = at.Pos + at.Right * Cab.Hinge.X + at.Forward * Cab.Hinge.Z, Forward = fwd, Right = Vector3.Cross(fwd, at.Up) };
    }

    private void DrawTaxiInside(Vehicle v, string glass, BlendState blend)
    {
        DrawVehicle($"taxi_man{v.Person % 3}", v.Pose, "", blend);
        DrawVehicle("taxi_door_in", TaxiDoor(v), glass, blend);
        DrawVehicle("taxi_in", v.Pose, glass, blend);
    }

    /// <param name="glass">Technique for the panes, or empty to leave them out.</param>
    /// <param name="riders">With the passengers of the upper deck.</param>
    private void DrawVehicle(string name, BusPose at, string glass, BlendState glassBlend, string body = "Body", bool riders = true)
    {
        SetWorld(at, name.StartsWith("bus") ? 1 : -1);
        _gd.RasterizerState = RasterizerState.CullNone;
        foreach (var (isGlass, rider, vb, tris, tex) in _vehicles[name])
        {
            if (isGlass && glass == "" || rider && !riders) continue;
            _gd.BlendState = isGlass ? glassBlend : BlendState.Opaque;
            _gd.DepthStencilState = isGlass ? DepthStencilState.DepthRead : DepthStencilState.Default;
            Set(_bus, "WhoTex", _a.Textures[tex]);
            Samplers();
            string technique = isGlass ? glass : body;
            _bus.CurrentTechnique = _bus.Techniques[technique];
            _bus.CurrentTechnique.Passes[0].Apply();
            if (technique == "Body") Repeat(_a.Textures[tex]);
            _gd.SetVertexBuffer(vb);
            _gd.DrawPrimitives(PrimitiveType.TriangleList, 0, tris);
        }
        if (name != "bus" || body != "Body") return;
        DrawVehicle($"bus_ad{_advert}", at, "", glassBlend);
        if (_vehicles.ContainsKey($"bus_poster{_advert}")) DrawVehicle($"bus_poster{_advert}", at, "", glassBlend);
    }

    /// <summary>Vehicles face -Z in their own space, like any glTF model; taxis and people were modelled like street furniture, facing +Z (flip -1).</summary>
    private void SetWorld(BusPose at, int flip)
    {
        Vector3 r = at.Right * flip, u = at.Up, b = -at.Forward * flip, t = at.Pos;
        Set(_bus, "World", new XMatrix(r.X, r.Y, r.Z, 0, u.X, u.Y, u.Z, 0, b.X, b.Y, b.Z, 0, t.X, t.Y, t.Z, 1));
    }

    private void DrawBuffer(Effect e, string technique, VertexBuffer vb, int tris)
    {
        e.CurrentTechnique = e.Techniques[technique];
        e.CurrentTechnique.Passes[0].Apply();
        _gd.SetVertexBuffer(vb);
        _gd.DrawPrimitives(PrimitiveType.TriangleList, 0, tris);
    }

    private void Pass(string technique, Texture2D src, RenderTarget2D dst)
    {
        _gd.SetRenderTarget(dst);
        Fullscreen(technique, src);
    }

    private void Fullscreen(string technique, Texture2D src, BlendState? blend = null)
    {
        _gd.BlendState = blend ?? BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.None; _gd.RasterizerState = RasterizerState.CullNone;
        for (int i = 0; i < 3; i++) _gd.SamplerStates[i] = SamplerState.LinearClamp;
        _post.Parameters["Tex"].SetValue(src);
        _post.Parameters["Texel"].SetValue(new XV2(1f / src.Width, 1f / src.Height));
        _post.CurrentTechnique = _post.Techniques[technique];
        _post.CurrentTechnique.Passes[0].Apply();
        _gd.DrawUserPrimitives(PrimitiveType.TriangleList, _screen, 0, 1);
    }

    private static XV3 X(Vector3 v) => new(v.X, v.Y, v.Z);
    private static XV4 X(Vector4 v) => new(v.X, v.Y, v.Z, v.W);
    private static Vector3 V(float[] c) => new(c[0], c[1], c[2]);

    public void Dispose() { _rain.Dispose(); _shadows.Dispose(); _white.Dispose(); foreach (var t in Targets()) t?.Dispose(); }
}
