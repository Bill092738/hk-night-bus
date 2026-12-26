using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// A roundabout where a narrow street meets a wide road, in place of the road that crosses there. Its middle lies in line with the
/// reserve of the wide road, so to the right of the street: the bus bears left, goes round the near side and is back in line when it
/// leaves. Traffic keeps left and goes round clockwise.
/// Measures here are across (to the right of the way of the bus) and out (from the middle towards the wide road), both from the middle.
/// </summary>
public static class Roundabout
{
    /// <summary>Metres of the way of the bus between the houses of the street and those of the wide road.</summary>
    public const int Span = 45;
    /// <summary>The bed, the stone rim one may drive over, the way of the bus, the outer kerb.</summary>
    public const float Island = 8.5f, Rim = 9.4f, Way = 12.5f, Outer = 16.5f;
    /// <summary>How far to the right of the street the middle lies, and how gently one bears left on the way in and out.</summary>
    public const float Aside = 6.8f, Ease = 15;
    /// <summary>Half the width of the two side roads, and from their middle to the houses.</summary>
    public const float ArmHalf = Junction.RoadHalf, ArmWall = 6;
    /// <summary>The turn of a car from a side road into the wide one, and back.</summary>
    public const float CarTurn = 15;
    public const float Speed = 4.2f;

    /// <summary>How far the bus has turned to the left when it reaches the ring.</summary>
    public static readonly double Angle = Math.Acos(1 - (Way - Aside) / (Way + Ease));
    /// <summary>Half the way round, from where the bus leaves its line to where it is back on it, and half the straight distance between the houses.</summary>
    public static readonly float HalfWay = (float)((Ease + Way) * Angle), Reach = Span / 2f - HalfWay + (float)((Ease + Way) * Math.Sin(Angle));

    /// <summary>Direction of the bus against that of the street, in radians to the right, so many metres after the houses of the street.</summary>
    public static double Heading(double s)
    {
        double t = Math.Abs(s - Span / 2.0), ring = Way * Angle, h = t < ring ? t / Way : Math.Max(0, Angle - (t - ring) / Ease);
        return s < Span / 2.0 ? -h : h;
    }

    /// <summary>Everything that differs from one to the next, and the kerbs worked out from it.</summary>
    /// <param name="Near">Kerb and wall on both sides of the street, across.</param>
    /// <param name="Wide">Kerb and wall on both sides of the wide road, across.</param>
    public readonly record struct Plan(Frame Middle, int Out, (float Kerb, float Wall)[] Near, (float Kerb, float Wall)[] Wide)
    {
        /// <summary>A point in the world.</summary>
        public Vector3 At(float across, float away, float y = 0) => Middle.At(across, y, away * Out);
        public Vector3 Dir(float across, float away) => Middle.Right * across + Middle.Forward * (away * Out);

        /// <summary>How deep the flanks of the first houses are, and how long the slanting rows from there to the side roads.</summary>
        public static float Flank(int away) => away < 0 ? StreetLayout.FlankDepth : 9;
        public const float Slant = 18;
        public (float Kerb, float Wall) Edge(int side, int away) => (away < 0 ? Near : Wide)[side < 0 ? 0 : 1];
        /// <summary>Where the houses stand at one corner: beside the road, at the end of the flank, at the side road.</summary>
        public Vector2[] Walls(int side, int away)
        {
            float wall = Edge(side, away).Wall, end = wall + side * Flank(away), rise = Reach - ArmWall;
            return [new(wall, away * Reach), new(end, away * Reach), new(end + side * MathF.Sqrt(Slant * Slant - rise * rise), away * ArmWall)];
        }

        /// <summary>The kerb at one corner, from the road round to the side road.</summary>
        public Vector2[] Kerb(int side, int away)
        {
            float a = Edge(side, away).Kerb, far = Walls(side, away)[2].X;
            var p = new List<Vector2> { new(a, away * Reach) };
            void Arc(Vector2 c, float r, Vector2 from, Vector2 to)
            {
                float t0 = MathF.Atan2(from.Y - c.Y, from.X - c.X), d = MathF.IEEERemainder(MathF.Atan2(to.Y - c.Y, to.X - c.X) - t0, MathF.Tau);
                int n = Math.Max(2, (int)MathF.Ceiling(MathF.Abs(d) * r / 1.3f));
                for (int i = 0; i <= n; i++) { var (sin, cos) = MathF.SinCos(t0 + d * i / n); p.Add(c + new Vector2(cos, sin) * r); }
            }
            if (side * a > 13)
            {
                // A road as wide as the ring runs past it: one round corner.
                const float R = 12;
                Vector2 c = new(a + side * R, away * (ArmHalf + R));
                Arc(c, R, new(a, c.Y), new(c.X, away * ArmHalf));
            }
            else
            {
                // Out of the road, along the ring, into the side road.
                float r = side * a < 0 ? 3 : away < 0 ? 6 : 8; const float Q = 6;
                Vector2 c = new(a + side * r, 0), d = new(0, away * (ArmHalf + Q));
                c.Y = away * MathF.Sqrt((Outer + r) * (Outer + r) - c.X * c.X); d.X = side * MathF.Sqrt((Outer + Q) * (Outer + Q) - d.Y * d.Y);
                Vector2 on = c * (Outer / (Outer + r)), off = d * (Outer / (Outer + Q));
                Arc(c, r, new(a, c.Y), on); Arc(default, Outer, on, off); Arc(d, Q, off, new(d.X, away * ArmHalf));
            }
            p.Add(new(far, away * ArmHalf));
            return [.. p];
        }
    }

    public static Plan Of(Highway h, StreetPath path, Route route, bool start)
    {
        float s = start ? h.From + Span + 1 : h.To - Span - 1, half = route.RoadHalf(start ? h.From - .1f : h.To + .1f), wall = StreetLayout.FacadeX(start ? District.OldTown : District.Walled);
        float left = h.Level ? h.DeckLeft(s) : h.Wall(-1, s) + 1.9f, right = h.Level ? h.DeckRight(s) : h.Wall(1, s) - 1.9f;
        (float, float) E(float kerb, float w) => (kerb - Aside, w - Aside);
        return new(path.Ring(start), start ? 1 : -1, [E(-half, -wall), E(half, wall)], [E(left, h.Wall(-1, s)), E(right, h.Wall(1, s))]);
    }
}
