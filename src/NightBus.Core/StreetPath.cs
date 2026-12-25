using System.Numerics;

namespace NightBus.Core;

public readonly record struct Frame(Vector3 Pos, Vector3 Forward, Vector3 Right, float Grade)
{
    /// <summary>Street space to world: x to the right of travel, y above the road, z ahead.</summary>
    public Vector3 At(float x, float y, float z = 0) => Pos + Right * x + Vector3.UnitY * y + Forward * z;
}

/// <summary>Centre line of the road, sampled every metre. Curvature and grade change gently.</summary>
public sealed class StreetPath
{
    public const float MinRadius = 70f;      // well above the 12 m bus limit: no tight bends in narrow streets
    public const float MaxGrade = 0.06f;     // bus routes must stay under 10 %

    private readonly Frame[] _f;
    public int Length => _f.Length - 1;

    public StreetPath(ulong seed, Route route)
    {
        int length = route.Length;
        _f = new Frame[length + 1];
        const int Knot = 40;
        int KnotCurve(int k) => k <= 0 ? 0 : Rand.For(seed, Layer.Path, k, 0).Int(-1000, 1000);
        int KnotGrade(int k) => k <= 1 ? 5 : Rand.For(seed, Layer.Path, k, 1).Int(20, 55);   // per mille

        var pos = Vector3.Zero;
        double heading = 0;
        for (int s = 0; s <= length; s++)
        {
            int k = s / Knot;
            double t = (s % Knot) / (double)Knot;
            t = t * t * (3 - 2 * t);
            double curve = (KnotCurve(k) * (1 - t) + KnotCurve(k + 1) * t) / 1000.0 / MinRadius;
            double grade = (KnotGrade(k) * (1 - t) + KnotGrade(k + 1) * t) / 1000.0;
            // Straight and nearly level through junctions, gentle at stops, dead flat on the reclaimed seafront.
            double calm = Smooth((s - Route.SeafrontTo - 4) / 30.0);
            curve *= calm; grade *= calm;
            foreach (var j in route.Junctions)
            {
                double m = Smooth((Math.Abs(s - j.S) - 9) / 14.0);
                curve *= m; grade *= .2 + .8 * m;
            }
            foreach (var b in route.Stops)
            {
                double m = Smooth((Math.Abs(s - b.S) - 10) / 15.0);
                curve *= .15 + .85 * m; grade *= .5 + .5 * m;
            }
            var fwd = new Vector3((float)Math.Sin(heading), 0, (float)-Math.Cos(heading));
            _f[s] = new Frame(pos, fwd, new Vector3(-fwd.Z, 0, fwd.X), (float)grade);
            pos += fwd + Vector3.UnitY * (float)grade;
            heading += curve;
        }
    }

    private static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    public Frame At(float s)
    {
        s = Math.Clamp(s, 0, Length - 0.001f);
        int i = (int)s;
        float t = s - i;
        Frame a = _f[i], b = _f[i + 1];
        return new Frame(Vector3.Lerp(a.Pos, b.Pos, t), Vector3.Normalize(Vector3.Lerp(a.Forward, b.Forward, t)),
            Vector3.Normalize(Vector3.Lerp(a.Right, b.Right, t)), a.Grade + (b.Grade - a.Grade) * t);
    }
}
