using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>
/// What the street sends into a bus. Every street light falls on fourteen groups of windows per deck; the lightmaps know
/// what each group does to the cabin. The strongest few are also followed one by one, so that they cast moving shadows.
/// Bus space here is x right, y up from the road, z towards the front.
/// </summary>
public sealed class CabinLight
{
    public const int Suns = 8, Groups = 14;
    /// <summary>Bounced part of a followed light, which its shadow map does not know about.</summary>
    private const float Bounce = .35f;
    public readonly Vector4[] Zones = new Vector4[Groups * 2], SunPos = new Vector4[Suns], SunCol = new Vector4[Suns];
    private readonly record struct Ray(float Score, Vector3 Pos, Vector3 Color, float Radius, int Face, int Light);
    private readonly List<Ray> _rays = [];
    private readonly List<(Vector3 Pos, Vector3 Normal, Vector3 Color)> _near = [];
    private readonly List<float> _taken = [];

    private static readonly (Vector3 At, Vector3 Out)[] Windows = [.. Enumerable.Range(0, Groups * 2).Select(i =>
    {
        int g = i % Groups; float y = i < Groups ? 1.57f : 3.51f;
        return g < 12 ? (new Vector3(g < 6 ? -1.25f : 1.25f, y, -5 + 2 * (g % 6)), new Vector3(g < 6 ? -1 : 1, 0, 0))
            : (new Vector3(0, y, g == 12 ? 6 : -6), new Vector3(0, 0, g == 12 ? 1 : -1));
    })];

    /// <param name="eye">Where in the bus somebody is looking from, or null when no light needs following.</param>
    public void Update(Street street, Preset p, BusPose bus, Vector3 sodium, Vector3 ambient, float[] signals, Vector3? eye)
    {
        _near.Clear(); _rays.Clear(); _taken.Clear();
        Vector3 Local(Vector3 v) => new(Vector3.Dot(v, bus.Right), Vector3.Dot(v, bus.Up), Vector3.Dot(v, bus.Forward));
        foreach (var e in street.AllEmitters)
        {
            if (Vector3.DistanceSquared(e.Pos, bus.Pos) > 38 * 38 || e.Signal >= 0 && signals[e.Signal] < .5f) continue;
            var at = Local(e.Pos - bus.Pos);
            var normal = Local(e.Normal);
            var color = (e.Neon * p.NeonIntensity * .42f + e.Sodium * sodium) * p.CabinStreetLight;
            if (eye is { } from)
                for (int face = 0; face < 4; face++)
                {
                    float s = face is 0 or 3 ? -1 : 1, depth = face < 2 ? at.X * s - 1.25f : at.Z * s - 6.02f;
                    if (depth < .3f) continue;
                    float y = from.Y > 2.4f ? 3.5f : 1.6f;
                    var pane = face < 2 ? new Vector3(1.25f * s, y, Math.Clamp(from.Z + 1.2f, -5, 5)) : new Vector3(0, y, 6 * s);
                    var d = at - pane;
                    var c = color * Shine(normal, d);
                    float score = (c.X + c.Y + c.Z) * depth / d.Length() / (d.LengthSquared() + 1.5f) * Math.Clamp((depth - .3f) / .5f, 0, 1) * (face == 3 ? .3f : 1);
                    if (score > 1e-5f) _rays.Add(new(score, at, c, Math.Clamp(e.Size * .5f, .10f, .8f), face, _near.Count));
                }
            _near.Add((at, normal, color));
            _taken.Add(0); _taken.Add(0); _taken.Add(0); _taken.Add(0);
        }

        // The last ranks fade out, so that no shadow ever pops.
        _rays.Sort((a, b) => b.Score.CompareTo(a.Score));
        float cut = _rays.Count > Suns ? _rays[Suns].Score : 0;
        for (int i = 0; i < Suns; i++)
        {
            if (i >= _rays.Count) { SunPos[i] = new(0, 50, 0, .1f); SunCol[i] = default; continue; }
            var r = _rays[i];
            float on = Math.Clamp((r.Score - cut) / (cut * .6f + 1e-6f), 0, 1);
            _taken[r.Light * 4 + r.Face] = on;
            SunPos[i] = new(r.Pos, r.Radius); SunCol[i] = new(r.Color * on, r.Face);
        }
        for (int i = 0; i < Windows.Length; i++)
        {
            var (at, facing) = Windows[i];
            int face = i % Groups < 6 ? 0 : i % Groups < 12 ? 1 : i % Groups == 12 ? 2 : 3;
            var sum = ambient * 1.5f;
            for (int k = 0; k < _near.Count; k++)
            {
                var (pos, normal, color) = _near[k];
                var d = pos - at;
                float cos = Vector3.Dot(d, facing);
                if (cos <= 0) continue;
                sum += color * (Shine(normal, d) * cos / d.Length() / (d.LengthSquared() + 1.5f) * (1 - _taken[k * 4 + face] * (1 - Bounce)));
            }
            Zones[i] = new(sum, 0);
        }
    }

    /// <summary>How much a sign facing `normal` sends back along d; lamps shine all round.</summary>
    private static float Shine(Vector3 normal, Vector3 d) => normal == Vector3.Zero ? 1 : Math.Clamp(-Vector3.Dot(normal, d) / d.Length() * .8f + .25f, 0, 1);
}
