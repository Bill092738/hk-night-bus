using System.Numerics;

namespace NightBus.Core;

/// <summary>The ground a route takes up with its houses, as a string of points. A route that turns must not run into itself, its own side streets or the harbour.</summary>
public static class Footprint
{
    /// <summary>S is metres along the way of the bus, or the junction a side street leaves from; Out is how far along that side street, 0 on the way itself.</summary>
    public readonly record struct Point(Vector3 P, float S, float Out);

    public static List<Point> Of(StreetPath path, Route route)
    {
        var p = new List<Point>();
        for (int s = Route.SeafrontTo; s <= route.Length; s += 8) p.Add(new(path.At(s).Pos, s, 0));
        // An expressway takes up more room, most of it to the right of the bus, and the road at its feet leads off both ways.
        if (route.Highway is { } h)
        {
            for (float s = h.From; s <= h.To; s += 8) p.Add(new(path.At(s).At(h.Middle(s) + 6, 0), s, .01f));
            foreach (bool start in (bool[])[true, false])
            {
                float s = start ? h.From + h.Mouth(true) / 2 : h.To - h.Mouth(false) / 2;
                var f = (start ? h.RoundFrom : h.RoundTo) ? path.Ring(start) : path.At(s);
                foreach (int side in (int[])[-1, 1]) for (float d = 30; d <= 78; d += 8) p.Add(new(f.At(d * side, 0), s, d));
            }
        }
        foreach (var j in route.Junctions)
        {
            var (from, arms) = j.Turn == Turn.None
                ? (path.At(j.S).Pos, new[] { -1, 1 }.Where(j.Opens).Select(side => path.At(j.S).Right * side))
                : (path.Crossing(j).Pos, [path.Crossing(j).Right * -j.Way, path.Crossing(j).Forward]);
            foreach (var arm in arms) for (float d = 24; d <= 72; d += 8) p.Add(new(from + arm * d, j.S, d));
        }
        return p;
    }

    /// <summary>Metres ahead of the terminus to which the water to the right is drawn. Beyond that a route may turn right.</summary>
    public const int HarbourTo = 250;

    /// <summary>In plain words, or null if everything has its place.</summary>
    public static string? Clash(StreetPath path, Route route)
    {
        // A street with a row of houses on each side is about 34 m wide.
        const float Room = 36;
        var all = Of(path, route);
        foreach (var a in all)
        {
            float ahead = -a.P.Z, right = a.P.X;
            if (a.S > Route.SeafrontTo + 24 && ahead < Route.SeafrontTo + 18 || right > (a.Out > 0 ? 80 : 62) && ahead < HarbourTo + 36 && a.S > Route.SeafrontTo + 24 || right > 225 && ahead < 340) return $"s={a.S:F0}: the route comes back to the harbour";
            foreach (var b in all)
            {
                if (a.S > b.S || a.S == b.S && a.Out >= b.Out) continue;
                float dx = a.P.X - b.P.X, dz = a.P.Z - b.P.Z, d2 = dx * dx + dz * dz;
                if (d2 > Room * Room) continue;
                // Neighbours along the way, and a side street where it leaves.
                bool joined = a.Out == 0 && b.Out == 0 ? b.S - a.S < 60 : a.S == b.S ? true : Math.Abs(a.S - b.S) < Math.Min(60, 90 - Math.Max(a.Out, b.Out));
                if (!joined) return $"s={a.S:F0} and s={b.S:F0}: two streets in the same place";
            }
        }
        return null;
    }
}
