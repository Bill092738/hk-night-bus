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
    private readonly List<(int From, int To, int Way)> _bends = [];
    private readonly Frame[] _rings = new Frame[2];
    public int Length => _f.Length - 1;

    public StreetPath(ulong seed, Route route)
    {
        int length = route.Length;
        _f = new Frame[length + 1];
        const int Knot = 40;
        int KnotCurve(int k) => k <= 0 ? 0 : Rand.For(seed, Layer.Path, k, 0).Int(-1000, 1000);
        int KnotGrade(int k) => k <= 1 ? 5 : Rand.For(seed, Layer.Path, k, 1).Int(20, 55);   // per mille

        var pos = Vector3.Zero;
        double heading = 0, straight = 0;
        bool turns = route.Junctions.Any(j => j.Turn != Turn.None);
        for (int s = 0; s <= length; s++)
        {
            int k = s / Knot;
            double t = (s % Knot) / (double)Knot;
            t = t * t * (3 - 2 * t);
            double curve = (KnotCurve(k) * (1 - t) + KnotCurve(k + 1) * t) / 1000.0 / MinRadius;
            double grade = (KnotGrade(k) * (1 - t) + KnotGrade(k + 1) * t) / 1000.0;
            // Between turns a street winds about its own direction; drifting off for good would take it into its neighbours.
            if (turns) curve -= (heading - straight) * .015;
            // Straight and nearly level through junctions, gentle at stops, dead flat on the reclaimed seafront.
            double calm = Smooth((s - Route.SeafrontTo - 4) / 30.0);
            curve *= calm; grade *= calm;
            foreach (var j in route.Junctions)
            {
                double m = Smooth((Math.Abs(s - j.S) - j.Extent - 3) / 14.0);
                curve *= m; grade *= j.Turn == Turn.None ? .2 + .8 * m : m;
            }
            double bend = 0;
            foreach (var j in route.Junctions.Where(j => j.Turn != Turn.None && s >= j.S - Junction.ArcHalf && s < j.S + Junction.ArcHalf)) bend = j.Way * Math.PI / 2 / (2 * Junction.ArcHalf);
            foreach (var b in route.Stops)
            {
                double m = Smooth((Math.Abs(s - b.S) - 10) / 15.0);
                curve *= .15 + .85 * m; grade *= .5 + .5 * m;
            }
            double veer = 0;
            if (route.Highway is { } h)
            {
                // Level where the houses stand; the ramps are the expressway's own, and its bends are wide ones.
                double m = Smooth((Math.Max(h.From - s, s - h.To) - 2) / 18.0), foot = s < (h.From + h.To) / 2 ? Foot(s - h.From, h.Flat(true)) : Foot(h.To - s, h.Flat(false));
                static double Foot(float s, float flat) => Smooth((Math.Abs(s - flat / 2) - flat / 2 - 5) / 20.0);
                grade *= m; curve *= foot * (h.Has(s) ? .34 * (1 - h.ByPlatform(s)) : 1);
                if (h.Has(s)) { grade += h.Lift(s + .5f) - h.Lift(s - .5f); veer = -Math.Atan(h.Veer(s)); }
                // Round the near side of a roundabout, and back into line.
                foreach (var (round, first) in ((bool, int)[])[(h.RoundFrom, h.From), (h.RoundTo, h.To - Roundabout.Span)])
                    if (round && s >= first && s < first + Roundabout.Span) bend = Roundabout.Heading(s + 1 - first) - Roundabout.Heading(s - first);
            }
            var fwd = new Vector3((float)Math.Sin(heading + veer), 0, (float)-Math.Cos(heading + veer));
            _f[s] = new Frame(pos, fwd, new Vector3(-fwd.Z, 0, fwd.X), (float)grade);
            // Round a corner each metre runs along the middle of its own arc, so that both arms come out equally long.
            var step = bend == 0 ? fwd : new Vector3((float)Math.Sin(heading + bend / 2), 0, (float)-Math.Cos(heading + bend / 2));
            pos += step + Vector3.UnitY * (float)grade;
            heading += curve + bend;
            straight += bend;
        }
        if (route.Highway is { } way)
            for (int i = 0; i < 2; i++)
            {
                var f = _f[i == 0 ? way.From : way.To - Roundabout.Span];
                _rings[i] = f with { Pos = f.Pos + f.Forward * Roundabout.Reach + f.Right * Roundabout.Aside };
            }
        foreach (var j in route.Junctions.Where(j => j.Turn != Turn.None)) _bends.Add(((int)j.S - Junction.ArcHalf, (int)j.S + Junction.ArcHalf, j.Way));
    }

    /// <summary>
    /// The street as the wall on one side sees it. That is At, except on the outside of a turn, where the walls do not
    /// follow the bus round but run straight on to the corner.
    /// </summary>
    public Frame Beside(float s, int side)
    {
        foreach (var (from, to, way) in _bends)
        {
            if (side != -way || s <= from || s >= to) continue;
            const float Reach = Junction.WallPast + .5f;
            if (s <= from + Reach) return _f[from] with { Pos = _f[from].Pos + _f[from].Forward * (s - from) };
            if (s >= to - Reach) return _f[to] with { Pos = _f[to].Pos - _f[to].Forward * (to - s) };
        }
        return At(s);
    }

    /// <summary>Where the middles of the two streets of a turn meet, facing the way the bus comes in.</summary>
    public Frame Crossing(Junction j)
    {
        var f = _f[(int)j.S - Junction.ArcHalf];
        return f with { Pos = f.Pos + f.Forward * Junction.ArcRadius };
    }

    /// <summary>The middle of the roundabout at the beginning or the end of the wide road, facing the way of the bus.</summary>
    public Frame Ring(bool start) => _rings[start ? 0 : 1];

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
