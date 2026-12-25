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
public readonly record struct BusState(float Doors, int LedRow, float[] Signals);
public readonly record struct BusPose(Vector3 Pos, Vector3 Right, Vector3 Up, Vector3 Forward, float S, float Speed);

/// <summary>Frame order: street, fog, halos, rain, then (inside) cabin and wet glass, then bloom and grading.</summary>
public sealed class Renderer : IDisposable
{
    private const int MaxRoadLights = 32, BloomLevels = 6;

    private readonly GraphicsDevice _gd;
    private readonly Assets _a;
    private readonly Effect _world, _road, _bus, _glow, _post;
    private readonly RainRenderer _rain;
    private readonly Dictionary<string, List<(bool Glass, VertexBuffer Vb, int Tris, string Tex)>> _vehicles = [];
    private readonly VertexPositionTexture[] _screen =
        [new(new(-1, -1, 0), new(0, 1)), new(new(-1, 3, 0), new(0, -1)), new(new(3, -1, 0), new(2, 1))];
    private readonly GlowVertex[] _glowV = new GlowVertex[6 * 1000];
    private readonly XV4[] _lp = new XV4[MaxRoadLights], _lc = new XV4[MaxRoadLights];
    private readonly List<(float Score, Emitter E)> _ranked = [];

    private RenderTarget2D _scene = null!, _depth = null!, _fogged = null!, _cabin = null!;
    private RenderTarget2D[] _down = [], _up = [];
    public RenderTarget2D Output { get; private set; } = null!;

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
        (_world, _road, _bus, _glow, _post) = (a.Effect("World"), a.Effect("Road"), a.Effect("Bus"), a.Effect("Glow"), a.Effect("Post"));
        var seats = Seat.Load(a.Path("seats.json"));
        foreach (string v in (string[])["bus", "bus_door", "taxi"]) _vehicles[v] = BuildVehicle(v, v == "bus" ? [.. a.Modules[v], .. Riders(seats)] : a.Modules[v]);
    }

    /// <summary>The driver and the passengers, sitting in the bus's own space (front at -Z).</summary>
    private IEnumerable<Part> Riders(List<Seat> seats)
    {
        IEnumerable<Part> Sit(string who, string pose, Vector3 at) => _a.People.Figure(who, pose).Select(p => p with
        {
            Pos = [.. p.Pos.Select(q => new Vector3(at.X - q.X, at.Y + q.Y, -at.Z - q.Z))], Normal = [.. p.Normal.Select(n => new Vector3(-n.X, n.Y, -n.Z))],
        });
        return seats.Where(s => s.Occupied).SelectMany((s, i) => Sit(Cast.Street[(i * 5 + 2) % Cast.Street.Length], "sit", new(s.X, s.Y + .46f, s.Z - .02f))).Concat(Sit(Cast.Driver, "table", new(.7f, 1.0f, 4.5f)));
    }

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

    private void Samplers() { for (int i = 0; i < 6; i++) _gd.SamplerStates[i] = SamplerState.LinearClamp; }

    /// <summary>Which clothes a part needs bound; anything that is not a person takes whatever is there.</summary>
    private static string Cloth(Part p) => p.Material.StartsWith("who") ? p.Material : "who_" + Cast.Driver;

    private static IEnumerable<Vtx> Vertices(string name, Part p)
    {
        bool outside = name is "taxi" or "walker" || p.Material is "bus_paint" or "bus_trim" or "em_head" or "em_tail" or "dest";
        float em = p.Material switch { "em_cabin" => 9, "em_head" => 14, "em_tail" => 3, "em_warm" => 4, _ => 0 };
        var fx = new Microsoft.Xna.Framework.Graphics.PackedVector.HalfVector4(em, outside ? 1 : 0, p.Material == "dest" ? 1 : p.Material == "led" ? 2 : p.Material.StartsWith("who") ? 3 : 0, 0);
        for (int i = 0; i < p.Pos.Length; i++)
            yield return new Vtx { Pos = p.Pos[i], Normal = p.Normal[i], Uv = p.Uv[i], Tint = new Color(p.Color.X, p.Color.Y, p.Color.Z), Fx = fx };
    }

    private List<(bool, VertexBuffer, int, string)> BuildVehicle(string name, IEnumerable<Part> model)
    {
        var parts = new List<(bool Glass, VertexBuffer, int, string)>();
        foreach (var group in model.GroupBy(p => (Glass: p.Material == "glass", Tex: Cloth(p))))
        {
            var v = group.SelectMany(p => Vertices(name, p)).ToArray();
            var vb = new VertexBuffer(_gd, Vtx.Declaration, v.Length, BufferUsage.WriteOnly);
            vb.SetData(v);
            parts.Add((group.Key.Glass, vb, v.Length / 3, group.Key.Tex));
        }
        parts.Sort((x, y) => x.Glass.CompareTo(y.Glass));
        return parts;
    }

    public void Resize(int w, int h, float scale)
    {
        foreach (var t in Targets()) t?.Dispose();
        int rw = (int)(w * scale), rh = (int)(h * scale);
        RenderTarget2D Hdr(int x, int y, DepthFormat d = DepthFormat.None) => new(_gd, Math.Max(x, 1), Math.Max(y, 1), false, SurfaceFormat.HalfVector4, d);
        _scene = Hdr(rw, rh, DepthFormat.Depth24);
        _depth = new(_gd, rw, rh, false, SurfaceFormat.Single, DepthFormat.None);
        _fogged = Hdr(rw, rh);
        _cabin = Hdr(rw, rh, DepthFormat.Depth24);
        _down = [.. Enumerable.Range(1, BloomLevels).Select(i => Hdr(w >> i, h >> i))];
        _up = [.. Enumerable.Range(1, BloomLevels - 1).Select(i => Hdr(w >> i, h >> i))];
        Output = new(_gd, w, h, false, SurfaceFormat.Color, DepthFormat.None);
    }

    private IEnumerable<RenderTarget2D?> Targets() => [_scene, _depth, _fogged, _cabin, .. _down, .. _up, Output];

    // MonoGame drops uniforms the compiler optimised away, so a missing name is not an error here.
    private static void Set(Effect e, string n, float v) => e.Parameters[n]?.SetValue(v);
    private static void Set(Effect e, string n, Vector3 v) => e.Parameters[n]?.SetValue(new XV3(v.X, v.Y, v.Z));
    private static void Set(Effect e, string n, XMatrix v) => e.Parameters[n]?.SetValue(v);
    private static void Set(Effect e, string n, Texture2D v) => e.Parameters[n]?.SetValue(v);

    public void Draw(Street street, Preset p, View view, BusPose bus, BusState state, IReadOnlyList<Vehicle> traffic, Weather weather, float time, float fade)
    {
        var eye = view.Eye;
        var right = Vector3.Normalize(Vector3.Cross(view.Forward, view.Up));
        var up = Vector3.Cross(right, view.Forward);
        float aspect = Output.Width / (float)Output.Height, tan = MathF.Tan(view.Fov / 2);
        var vp = XMatrix.CreateLookAt(X(eye), X(eye + view.Forward), X(up)) * XMatrix.CreatePerspectiveFieldOfView(view.Fov, aspect, .04f, 700);
        var sodium = Vector3.Lerp(new(1, .82f, .62f), new(1, .40f, .07f), p.SodiumWarmth) * p.SodiumIntensity;
        float rain = weather.Rain * p.RainAmount, fogDensity = p.FogDensity * (1 + p.RainFog * rain);
        var ambient = new Vector3(.020f, .024f, .036f) * p.Ambient;

        foreach (var e in (Effect[])[_world, _road, _bus, _glow, _post, _rain.Effect])
        {
            Set(e, "World", XMatrix.Identity); Set(e, "ViewProj", vp); Set(e, "Eye", eye); Set(e, "Time", time);
            Set(e, "SodiumColor", sodium); Set(e, "NeonIntensity", p.NeonIntensity); Set(e, "WindowIntensity", p.WindowIntensity);
            Set(e, "Ambient", ambient); Set(e, "RainAmount", rain); Set(e, "FogDensity", fogDensity);
            e.Parameters["SignalOn"]?.SetValue(state.Signals);
            Set(e, "HeadPos", bus.Pos + bus.Forward * 6.1f + bus.Up * .75f);
            Set(e, "HeadDir", Vector3.Normalize(bus.Forward - bus.Up * .10f));
        }
        var haze = RankLights(street, p, eye, view.Forward, sodium, state.Signals);

        // 1. street
        _gd.SetRenderTargets(_scene, _depth);
        _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new XV4(0, 0, 0, 0), 1, 0);
        _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default; _gd.RasterizerState = RasterizerState.CullNone;
        for (int i = 0; i < 2; i++) _gd.SamplerStates[i] = SamplerState.AnisotropicWrap;
        _road.Parameters["LightPos"].SetValue(_lp); _road.Parameters["LightCol"].SetValue(_lc);
        Set(_world, "WaterReflection", p.WaterReflection);
        Set(_road, "Wetness", p.Wetness * weather.Wet); Set(_road, "Puddles", Math.Min(1, p.Puddles * weather.Puddles));
        Set(_bus, "GlassAmount", weather.Glass * p.RainAmount); Set(_bus, "GlassWater", p.GlassWater); Set(_bus, "GlassFlow", weather.GlassFlow);
        Set(_road, "StreakLength", p.StreakLength); Set(_road, "SkyGlow", V(p.FogColor) + haze * .5f);
        Set(_road, "NormalTex", _a.Textures["asphalt_n"]);
        Set(_bus, "LedRow", state.LedRow); Set(_bus, "LedTex", _a.Textures["led"]);
        foreach (var b in street.Batches.OrderBy(b => b.Technique is "Pane" ? 2 : b.Technique is "Paint" ? 1 : 0))
        {
            bool paint = b.Technique == "Paint";
            // Paint lies on the tarmac: nudge it towards the eye rather than trust 24-bit depth at range.
            _gd.RasterizerState = paint ? Decal : RasterizerState.CullNone;
            if (paint || b.Technique == "Pane") _gd.DepthStencilState = DepthStencilState.DepthRead;
            if (b.Technique == "Pane") _gd.BlendState = Premultiplied;
            var e = b.Technique is "Road" or "Paint" ? _road : _world;
            Set(e, "Tex", _a.Textures[b.Texture]);
            DrawBuffer(e, b.Technique, b.Vb, b.Triangles);
        }
        foreach (var v in street.Parked.Concat(traffic))
        {
            if (Vector3.DistanceSquared(v.Pose.Pos, eye) > 130 * 130) continue;
            SetupBus(street, p, v.Pose, sodium, v.Cabin);
            if (v.Module == "walker") { DrawWalker(v); continue; }
            DrawVehicle(v.Module, v.Pose, "GlassOut", Premultiplied);
            if (v.Module == "bus") DrawDoors(v.Pose, 0, "GlassOut", Premultiplied);
        }
        SetupBus(street, p, bus, sodium, p.CabinLight);
        if (!view.Inside) { DrawVehicle("bus", bus, "GlassOut", Premultiplied); DrawDoors(bus, state.Doors, "GlassOut", Premultiplied); }

        // 2. fog, 3. halos
        Set(_post, "RayFwd", view.Forward); Set(_post, "RayRight", right * tan * aspect); Set(_post, "RayUp", up * tan);
        Set(_post, "FogColor", V(p.FogColor)); Set(_post, "FogTint", haze); Set(_post, "GroundY", bus.Pos.Y);
        Set(_post, "DepthTex", _depth);
        Pass("Fog", _scene, _fogged);
        DrawHalos(street, p, eye, view.Forward, right, up, sodium, state.Signals);

        _rain.Draw(street, p, weather, view, bus, traffic, _depth, _lp, _lc, haze, fogDensity, 2 * tan / _fogged.Height, time, Add);

        // 4. cabin and glass, drawn over the finished street
        var final = _fogged;
        if (view.Inside)
        {
            Pass("Down", _fogged, _down[0]); Pass("Down", _down[0], _down[1]); Pass("Down", _down[1], _down[2]); Pass("Up", _down[2], _up[1]);
            _gd.SetRenderTarget(_cabin);
            _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new XV4(0, 0, 0, 1), 1, 0);
            Fullscreen("Copy", _fogged);
            Set(_bus, "SceneTex", _fogged); Set(_bus, "BlurTex", _up[1]);
            DrawVehicle("bus", bus, "Glass", BlendState.Opaque);
            DrawDoors(bus, state.Doors, "Glass", BlendState.Opaque);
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
        Set(_post, "Temperature", p.Temperature); Set(_post, "Contrast", p.Contrast); Set(_post, "Grain", p.Grain); Set(_post, "Vignette", p.Vignette); Set(_post, "Fade", fade);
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
            var c = e.Neon * p.NeonIntensity + e.Sodium * sodium;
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
            var c = e.Neon * p.NeonIntensity + e.Sodium * sodium;
            float fade = Math.Clamp((score - cut) / (cut * .6f + 1e-6f), 0, 1) / (4 * e.Size * e.Size + .25f);
            _lp[i] = new(e.Pos.X, e.Pos.Y, e.Pos.Z, e.Size);
            _lc[i] = new(c.X * fade, c.Y * fade, c.Z * fade, 0);
        }
        return haze * .035f;
    }

    private void DrawHalos(Street street, Preset p, Vector3 eye, Vector3 fwd, Vector3 right, Vector3 up, Vector3 sodium, float[] signals)
    {
        int n = 0;
        foreach (var e in street.AllEmitters)
        {
            if (e.Signal >= 0 && signals[e.Signal] < .5f) continue;
            var d = e.Pos - eye;
            if (n + 6 > _glowV.Length) break;
            if (Vector3.Dot(d, fwd) < .3f || d.LengthSquared() > 150 * 150) continue;
            var c = (e.Neon * p.NeonIntensity * .30f + e.Sodium * sodium * .30f);
            float r = e.Sodium > 0 ? 7 : 2.2f + e.Size * 2.4f;
            // A lamp's halo should not swallow the view while the camera is right beside it.
            c *= Math.Clamp((d.Length() - 1) / 5, 0, 1);
            foreach (var (x, y) in ((float, float)[])[(-1, -1), (1, -1), (1, 1), (-1, -1), (1, 1), (-1, 1)])
                _glowV[n++] = new GlowVertex { Pos = X(e.Pos), Corner = new(x, y, r, e.Size + .15f), Color = new(c.X, c.Y, c.Z, 0) };
        }
        if (n == 0) return;
        Set(_glow, "CamRight", right); Set(_glow, "CamUp", up); Set(_glow, "GlowAmount", p.GlowAmount); Set(_glow, "DepthTex", _depth);
        _gd.BlendState = Add; _gd.DepthStencilState = DepthStencilState.None; _gd.SamplerStates[0] = SamplerState.PointClamp;
        _glow.CurrentTechnique.Passes[0].Apply();
        _gd.DrawUserPrimitives(PrimitiveType.TriangleList, _glowV, 0, n / 3);
    }

    private void SetupBus(Street street, Preset p, BusPose bus, Vector3 sodium, float cabin)
    {
        // Light through the windows, sampled at the camera's part of the street: this is what sweeps across the cabin.
        Vector3 Side(int s)
        {
            Vector3 at = bus.Pos + bus.Right * (s * 1.4f) + bus.Up * 3.3f + bus.Forward * 3.5f, sum = default;
            foreach (var e in street.Emitters)
            {
                if (Math.Abs(e.S - bus.S - 3.5f) > 16) continue;
                var d = e.Pos - at;
                float d2 = d.LengthSquared();
                float facing = Math.Clamp(Vector3.Dot(d, bus.Right * s) / MathF.Sqrt(d2) * .7f + .3f, 0, 1);
                sum += (e.Neon * p.NeonIntensity * .42f + e.Sodium * sodium) * facing / (d2 + 1.5f);
            }
            return sum;
        }
        Set(_bus, "StreetLeft", Side(-1)); Set(_bus, "StreetRight", Side(1)); Set(_bus, "BusRight", bus.Right);
        Set(_bus, "CabinLight", cabin); Set(_bus, "DropSize", p.DropSize); Set(_bus, "Speed", bus.Speed);
        Set(_bus, "Tex", _a.Textures["dest"]);
    }

    /// <summary>Two leaves per doorway, swinging into the bus.</summary>
    private void DrawDoors(BusPose bus, float open, string glass, BlendState blend)
    {
        float angle = open * open * (3 - 2 * open) * 1.45f;
        foreach (var (hinge, dir) in ((float, int)[])[(4.35f, 1), (5.55f, -1), (-.6f, 1), (.6f, -1)])
        {
            var fwd = bus.Forward * (MathF.Cos(angle) * dir) + bus.Right * MathF.Sin(angle);
            var pos = bus.Pos - bus.Right * 1.215f + bus.Forward * hinge;
            DrawVehicle("bus_door", bus with { Pos = pos, Forward = fwd, Right = Vector3.Cross(fwd, bus.Up) }, glass, blend);
        }
    }

    private void DrawVehicle(string name, BusPose at, string glass, BlendState glassBlend)
    {
        SetWorld(at, name is "bus" or "bus_door" ? 1 : -1);
        _gd.RasterizerState = RasterizerState.CullNone;
        foreach (var (isGlass, vb, tris, tex) in _vehicles[name])
        {
            _gd.BlendState = isGlass ? glassBlend : BlendState.Opaque;
            _gd.DepthStencilState = isGlass ? DepthStencilState.DepthRead : DepthStencilState.Default;
            Set(_bus, "WhoTex", _a.Textures[tex]);
            Samplers();
            DrawBuffer(_bus, isGlass ? glass : "Body", vb, tris);
        }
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
    private static Vector3 V(float[] c) => new(c[0], c[1], c[2]);

    public void Dispose() { _rain.Dispose(); foreach (var t in Targets()) t?.Dispose(); }
}
