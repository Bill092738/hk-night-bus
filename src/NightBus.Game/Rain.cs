using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XV2 = Microsoft.Xna.Framework.Vector2;
using XV3 = Microsoft.Xna.Framework.Vector3;
using XV4 = Microsoft.Xna.Framework.Vector4;

namespace NightBus.Game;

/// <summary>
/// Rain in the air: two wrapping boxes of streaks (fine and close, sparse and far), drips off awnings, splashes
/// on the ground and spray behind wheels. All additive over the fogged street, so the cabin and its glass cover it.
/// </summary>
public sealed class RainRenderer : IDisposable
{
    private const int Near = 6000, Far = 30000, MaxPuffs = 700, Lanes = 16;
    private const float LaneStep = 4, LaneBack = 30;
    private static readonly Vector3 NearBox = new(11, 9, 11), FarBox = new(44, 22, 44);
    private static readonly Vector3 Velocity = new(.7f, -8.5f, .4f);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Drop : IVertexType
    {
        public XV3 Pos; public XV4 Corner;
        private static readonly VertexDeclaration D = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));
        readonly VertexDeclaration IVertexType.VertexDeclaration => D;
    }

    private static readonly (float X, float Y)[] Corners = [(-1, -1), (1, -1), (1, 1), (-1, -1), (1, 1), (-1, 1)];

    private readonly GraphicsDevice _gd;
    private readonly VertexBuffer _drops;
    private VertexBuffer? _drips;
    private Street? _dripsFor;
    private int _dripTris;
    private readonly Drop[] _puffs = new Drop[MaxPuffs * 6];
    private readonly XV4[] _lane = new XV4[Lanes];
    private double _time;
    public Effect Effect { get; }
    public float Covered { get; set; }
    /// <summary>A dry place other than the player's bus.</summary>
    public BusPose? Room { get; set; }
    public float Drops { get; set; } = 1;

    public RainRenderer(GraphicsDevice gd, Assets a)
    {
        (_gd, Effect) = (gd, a.Effect("Rain"));
        var v = new Drop[(Near + Far) * 6];
        var r = new Rand(77);
        for (int i = 0; i < Near + Far; i++)
        {
            var p = new XV3(r.Unit() + r.Unit() / 1024, r.Unit() + r.Unit() / 1024, r.Unit() + r.Unit() / 1024);
            Fill(v, i, p, r.Unit(), r.Unit());
        }
        _drops = new(gd, typeof(Drop), v.Length, BufferUsage.WriteOnly);
        _drops.SetData(v);
    }

    private static void Fill(Drop[] v, int i, XV3 p, float z, float w)
    {
        for (int k = 0; k < 6; k++) v[i * 6 + k] = new Drop { Pos = p, Corner = new(Corners[k].X, Corners[k].Y, z, w) };
    }

    /// <summary>Edges that shed water, from the street's own modules.</summary>
    private void BuildDrips(Street street)
    {
        _drips?.Dispose();
        _dripsFor = street;
        var v = new Drop[street.Eaves.Count * 9 * 6];
        var r = new Rand(5);
        int n = 0;
        foreach (var (a, b) in street.Eaves)
            for (int i = 0; i < 9; i++)
            {
                var p = Vector3.Lerp(a, b, (i + r.Unit()) / 9);
                Fill(v, n++, new(p.X, p.Y, p.Z), r.Unit(), r.Unit());
            }
        _dripTris = n * 2;
        _drips = null;
        if (n == 0) return;
        _drips = new(_gd, typeof(Drop), v.Length, BufferUsage.WriteOnly);
        _drips.SetData(v);
    }

    private static float Wrap(double x, float size) => (float)(x - Math.Floor(x / size) * size);
    private static XV3 X(Vector3 v) => new(v.X, v.Y, v.Z);
    private void Set(string n, Vector3 v) => Effect.Parameters[n]?.SetValue(X(v));
    private void Set(string n, float v) => Effect.Parameters[n]?.SetValue(v);

    public void Draw(Street street, Preset p, Weather w, View view, BusPose bus, IReadOnlyList<Vehicle> traffic, Texture2D depth,
        XV4[] lightPos, XV4[] lightCol, Vector3 haze, float fogDensity, float pixel, double time, BlendState add)
    {
        _time = time;
        float rain = w.Rain * p.RainAmount * (1 - Covered);
        if (street != _dripsFor) BuildDrips(street);
        if (p.RainStreaks <= 0 || rain < .005f && w.Wet < .02f) return;

        float eyeS = street.SectionAt(view.Eye);
        var path = street.Path;
        // Straight cross-sections through the curving street, one every LaneStep metres along the tangent at the eye.
        var f = path.At(eyeS);
        var fwd = Vector3.Normalize(f.Forward with { Y = 0 });
        var from = f.Pos - fwd * LaneBack;
        for (int k = 0; k < Lanes; k++)
        {
            float along = k * LaneStep - LaneBack, s = eyeS + along;
            for (int it = 0; it < 3 && !street.Route.Bends(s, 2); it++) s += along - Vector3.Dot(path.At(Math.Clamp(s, 0, street.Route.Length)).Pos - f.Pos, fwd) - Math.Min(0, s) - Math.Max(0, s - street.Route.Length);
            var g = path.At(Math.Clamp(s, 0, street.Route.Length));
            float wall = StreetLayout.FacadeX(street.Route.DistrictAt(s)) / Math.Max(.5f, Vector3.Dot(g.Forward, fwd));
            // Round a corner there is no wall to keep the rain out for as far as this section reaches.
            if (Vector3.Dot(g.Forward, fwd) < .8f || street.Route.Bends(s, 2)) { _lane[k] = new(k > 0 ? _lane[k - 1].X : 0, 200, 200, f.Pos.Y); continue; }
            _lane[k] = new(Vector3.Dot(g.Pos - from, f.Right), street.Route.Opening(s, -1) ? 200 : wall, street.Route.Opening(s, 1) ? 200 : wall, g.Pos.Y);
        }
        Effect.Parameters["Lane"].SetValue(_lane);
        Set("LaneBase", from); Set("LaneFwd", fwd); Set("LaneRight", f.Right); Set("LaneStep", LaneStep);
        Effect.Parameters["LightPos"].SetValue(lightPos); Effect.Parameters["LightCol"].SetValue(lightCol);
        Effect.Parameters["DepthTex"]?.SetValue(depth);
        Set("RainAmount", rain); Set("RainStreaks", p.RainStreaks); Set("FogDensity", fogDensity); Set("Haze", haze);
        var dry = Room ?? bus;
        Set("BusPos", dry.Pos); Set("BusX", dry.Right); Set("BusY", dry.Up); Set("BusZ", dry.Forward);
        Set("Relative", Velocity - (view.Inside ? bus.Forward * bus.Speed : Vector3.Zero));
        Set("CamRight", Vector3.Normalize(Vector3.Cross(view.Forward, view.Up)));
        Effect.Parameters["Pixel"]?.SetValue(new XV2(pixel, pixel));

        _gd.BlendState = add; _gd.DepthStencilState = DepthStencilState.None; _gd.RasterizerState = RasterizerState.CullNone; _gd.SamplerStates[0] = SamplerState.PointClamp;
        var level = Vector3.Normalize(view.Forward with { Y = view.Forward.Y * .3f } + new Vector3(0, 1e-4f, 0));
        _gd.SetVertexBuffer(_drops);
        if (rain > .005f)
            foreach (var (box, first, count, ahead) in ((Vector3, int, int, float)[])[(NearBox, 0, Near, 4f), (FarBox, Near, Far, 16f)])
            {
                Set("BoxSize", box); Set("BoxCentre", view.Eye + level * ahead);
                Set("Fallen", new Vector3(Wrap(Velocity.X * time, box.X), Wrap(Velocity.Y * time, box.Y), Wrap(Velocity.Z * time, box.Z)));
                Apply("Fall");
                _gd.DrawPrimitives(PrimitiveType.TriangleList, first * 6, (int)(count * Drops) * 2);
            }
        // Eaves go on dripping while the street is still wet.
        Set("RainAmount", Math.Max(rain, (w.Wet - .3f) * .5f));
        if (_drips != null) { Apply("Drip"); _gd.SetVertexBuffer(_drips); _gd.DrawPrimitives(PrimitiveType.TriangleList, 0, _dripTris); }

        int n = Splashes(path, eyeS, rain);
        n = Spray(n, bus, w.Wet, true);
        foreach (var v in traffic) if (v.Module != "walker") n = Spray(n, v.Pose, w.Wet, false);
        if (n == 0) return;
        Apply("Puff");
        _gd.DrawUserPrimitives(PrimitiveType.TriangleList, _puffs, 0, n * 2);
    }

    private void Apply(string t) { Effect.CurrentTechnique = Effect.Techniques[t]; Effect.CurrentTechnique.Passes[0].Apply(); }

    private void Puff(ref int n, Vector3 p, float size, float bright)
    {
        if (n < MaxPuffs) Fill(_puffs, n++, X(p), size, bright);
    }

    /// <summary>Each slot is a drop landing somewhere new every fifth of a second.</summary>
    private int Splashes(StreetPath path, float eyeS, float rain)
    {
        const float Life = .20f;
        int n = 0, want = (int)(560 * rain);
        for (int i = 0; i < want; i++)
        {
            double t = _time / Life + i * .618;
            long turn = (long)t;
            float age = (float)(t - turn);
            var r = Rand.For((ulong)i, Layer.Weather, (int)turn);
            float s = eyeS + r.Range(-24, 26);
            if (s < 0 || s > _dripsFor!.Route.Length) continue;
            float road = _dripsFor!.Route.RoadHalf(s), wall = _dripsFor!.Route.Opening(s, 1) || _dripsFor!.Route.Opening(s, -1) ? 8 : StreetLayout.FacadeX(_dripsFor!.Route.DistrictAt(s)) - .9f;
            float x = r.Range(-wall, wall), y = Math.Abs(x) > road && !_dripsFor!.Route.Opening(s, Math.Sign(x)) ? StreetLayout.KerbHeight : 0;
            Puff(ref n, path.At(s).At(x, y + .005f), .014f + .034f * age, .30f * (1 - age));
        }
        return n;
    }

    private int Spray(int n, BusPose v, float wet, bool bus)
    {
        float k = Math.Clamp((v.Speed - 1.5f) / 5, 0, 1) * wet;
        if (k <= 0) return n;
        float half = bus ? 1.15f : .75f;
        foreach (float axle in bus ? (float[])[3.6f, -3.6f] : [1.4f, -1.4f])
            foreach (int side in (int[])[-1, 1])
                for (int i = 0; i < 10; i++)
                {
                    double t = _time * 1.9 + i * .1;
                    float age = (float)(t - Math.Floor(t));
                    var r = Rand.For((ulong)(i * 4 + side + 1), Layer.Weather, (int)Math.Floor(t), (int)(axle * 10));
                    var p = v.Pos + v.Right * (side * (half + age * .5f * r.Unit())) + v.Forward * (axle - .3f - age * v.Speed * .5f) + Vector3.UnitY * (age * (1 - age) * 1.1f * k);
                    Puff(ref n, p, .12f + age * .45f, -.075f * k * (1 - age));
                }
        return n;
    }

    public void Dispose() { _drops.Dispose(); _drips?.Dispose(); }
}
