using System.Numerics;
namespace NightBus.Core;

/// <summary>Data-only checks: no window needed, so a thousand seeds run in seconds.</summary>
public static class LayoutCheck
{
    public static List<string> Run(StreetLayout l)
    {
        var e = new List<string>();
        float half = StreetLayout.BusHalfWidth + StreetLayout.BusMargin;

        for (int s = 0; s < l.Route.Length - 1; s++)
        {
            var a = l.Path.At(s); var b = l.Path.At(s + 1);
            if (Math.Abs(a.Grade) > 0.10f) e.Add($"s={s}: grade {a.Grade:P1} over 10%");
            float turn = MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(a.Forward, b.Forward), -1, 1));
            if (turn > 1 / 12f) e.Add($"s={s}: turn radius under 12 m");
        }
        // Anything standing on the ground must leave the bus its envelope, and stay out of openings.
        for (int i = 0; i < l.Modules.Count; i++)
        {
            var m = l.Modules[i];
            if (!Standing.Any(m.Module.StartsWith)) continue;
            // Behind the platforms no ride goes; YardTests drives the buses in past what stands there.
            if (Vector3.Dot(m.Pos - l.Path.At(0).Pos, l.Path.At(0).Forward) < Terminus.From(0)) continue;
            var (s, x) = Locate(l.Path, m.Pos);
            if (m.Pos.Y - l.Path.At(s).Pos.Y > StreetLayout.SignClearance) continue;      // people on a footbridge
            if (Math.Abs(x) < half + .1f) e.Add($"s={s:F0}: {m.Module} in the bus envelope (x={x:F2})");
        }
        foreach (var b in l.Route.Stops)
        {
            if (Math.Abs(l.Path.At(b.S).Grade) > .04f) e.Add($"{b.Name}: stop on a {l.Path.At(b.S).Grade:P1} slope");
            if (l.Route.Junctions.Any(j => b.S + 8 > j.StopLine && b.S - 8 < j.FarCrossing + 6)) e.Add($"{b.Name}: stop too close to a junction");
        }
        foreach (var x in l.Shops)
        {
            var p = l.Plots[x.Plot];
            string at = $"s={x.S:F0}: {x.Kind}";
            float a = x.S - x.Bays * StreetLayout.BayWidth / 2, b = x.S + x.Bays * StreetLayout.BayWidth / 2;
            if (a < p.S0 - .01f || b > p.S0 + p.Width + .01f) e.Add($"{at} is wider than its building");
            foreach (float s in (float[])[a, b])
            {
                float step = x.Floor.Y - l.Path.At(s).Pos.Y - StreetLayout.KerbHeight;
                if (step < 0) e.Add($"{at}: pavement rises {-step:F2} m into the shop");
                if (step > .55f) e.Add($"{at}: {step:F2} m step at the door");
            }
            // No party wall may cross the room.
            var across = Vector3.Cross(Vector3.UnitY, x.Facing);
            foreach (var m in l.Masses.Where(m => !m.Raised && Vector3.Distance(m.A, x.Floor) < 25))
                foreach (var (w, open) in ((Vector3, bool)[])[(m.A, m.OpenA), (m.B, m.OpenB)])
                    for (float d = 0; d <= 5.4f && !open; d += .6f)
                    {
                        var q = w + m.Inward * d - x.Floor;
                        if (Math.Abs(Vector3.Dot(q, across)) < x.Bays * StreetLayout.BayWidth / 2 - .08f && Vector3.Dot(q, -x.Facing) is > 0 and < 5.4f) { e.Add($"{at}: a neighbour's wall crosses the room"); break; }
                    }
            if (x.Floor.Y - p.BaseY > StreetLayout.ShopMaxStep + .01f) e.Add($"{at}: ceiling cuts into the first floor");
            if (l.Modules.Any(m => m.Module.StartsWith("ph_") && (m.Pos - x.Floor) is var d && Math.Abs(d.X) + Math.Abs(d.Z) < 1.2f)) e.Add($"{at}: doorway blocked");
        }
        foreach (var k in Enum.GetValues<ShopKind>().Where(k => k != ShopKind.Bakery)) if (l.Shops.All(x => x.Kind != k)) e.Add($"no {k} on this street");
        if (l.Shops.Count > 24 * Math.Max(1, l.Route.Length / 800f)) e.Add($"{l.Shops.Count} modelled shops is too many");
        foreach (var b in l.Route.Stops.Skip(1).Where(b => b.S != l.Route.Highway?.Interchange)) if (!l.Shops.Any(x => Math.Abs(x.S - b.S) < StreetLayout.ShopNearStop)) e.Add($"{b.Name}: no shop within a short walk");
        if ((l.Route.Highway != null || l.Route.Junctions.Any(j => j.Turn != Turn.None)) && Footprint.Clash(l.Path, l.Route) is { } clash) e.Add(clash);
        foreach (var j in l.Route.Junctions.Where(j => j.Turn != Turn.None))
        {
            var (a, b) = (l.Path.At(j.S - Junction.ArcHalf), l.Path.At(j.S + Junction.ArcHalf));
            if (Math.Abs(System.Numerics.Vector3.Dot(a.Forward, b.Forward)) > .001f) e.Add($"turn {j.S:F0}: not a right angle");
            if (Math.Abs(a.Pos.Y - b.Pos.Y) > .01f) e.Add($"turn {j.S:F0}: not level");
        }
        foreach (var j in l.Route.Junctions.Where(j => j.Turn == Turn.None))
        {
            // Side streets reuse the main street's coordinates, which only works where it is straight.
            var a = l.Path.At(j.S - Junction.Half); var b = l.Path.At(j.S + Junction.Half);
            if (System.Numerics.Vector3.Dot(a.Forward, b.Forward) < .99999f) e.Add($"junction {j.S:F0}: road bends inside it");
            if (Math.Abs(a.Grade) > .02f) e.Add($"junction {j.S:F0}: too steep");
        }
        foreach (var g in l.Signs.Where(g => g.Side != 0))
        {
            float inner = g.Kind == SignKind.Fascia ? Math.Abs(g.X) : Math.Abs(g.X) - g.W / 2;
            float bottom = g.Y - g.H / 2;
            // Overhead panels may even cross the centre line; a negative inner edge still means "over the road".
            if (inner < half && bottom < StreetLayout.BusHeight + BusTop) e.Add($"s={g.S:F0}: {g.Kind} sign in bus envelope");
            if (inner < l.Route.RoadHalf(g.S) && bottom < StreetLayout.SignClearance)
                e.Add($"s={g.S:F0}: {g.Kind} sign over road at {bottom:F2} m");
        }
        foreach (var b in l.Signs.Where(g => g.Side != 0 && g.Kind != SignKind.Fascia))
            if (l.Signs.Any(g => g.Kind == SignKind.Fascia && g.Side == b.Side && Math.Abs(g.S - b.S) < g.W / 2 && b.Y - b.H / 2 < g.Y + g.H / 2 - 0.3f))
                e.Add($"s={b.S:F0}: hanging sign cuts through a shopfront sign");
        foreach (var p in l.Lamps)
            if (Math.Abs(p.X) < half && p.Y < StreetLayout.SignClearance) e.Add($"s={p.S:F0}: lamp in bus envelope");
        foreach (var b in l.Footbridges)
            if (l.Wires.Any(w => Math.Abs(Vector3.Dot((w.A + w.B) / 2 - l.Path.At(b.S).Pos, l.Path.At(b.S).Forward)) < 1.6f && Vector3.Distance(w.A, l.Path.At(b.S).Pos) < 20)) e.Add($"footbridge {b.S:F0}: a wire runs through it");
        foreach (var p in l.Plots)
        {
            float lo = Math.Min(l.Path.At(p.S0).Pos.Y, l.Path.At(p.S0 + p.Width).Pos.Y);
            if (p.BaseY > lo + 0.01f) e.Add($"plot {p.Index}: base floats {p.BaseY - lo:F2} m above the road");
            float hi = Math.Max(l.Path.At(p.S0).Pos.Y, l.Path.At(p.S0 + p.Width).Pos.Y);
            if (hi - p.BaseY > 1.0f) e.Add($"plot {p.Index}: ground floor buried {hi - p.BaseY:F2} m");
        }
        foreach (int side in (int[])[-1, 1])
        {
            float s = Route.SeafrontTo;
            var spans = l.Plots.Where(p => p.Side == side).Select(p => (p.S0, End: p.S0 + p.Width))
                .Concat(l.Alleys.Where(a => a.Side == side).Select(a => (S0: a.S - a.Width / 2, End: a.S + a.Width / 2)))
                .Concat(l.Route.Junctions.Where(j => j.Opens(side)).Select(j => (S0: j.S - j.Gap, End: j.S + j.Gap)))
                .Concat(l.Route.Highway is { } h ? [(S0: (float)h.From, End: (float)h.To)] : Array.Empty<(float S0, float End)>())
                .OrderBy(x => x.S0);
            foreach (var (s0, end) in spans)
            {
                if (s0 < s - 0.01f) e.Add($"side {side}: plots overlap at s={s0:F1}");
                if (s0 > s + 0.01f) e.Add($"side {side}: hole in street wall at s={s:F1}");
                s = end;
            }
            if (s < l.Route.Stops[^1].S + 60) e.Add($"side {side}: street wall stops at s={s:F0}");
        }
        foreach (var grp in l.Signs.Where(g => g.Side != 0).GroupBy(g => (g.Vertical, g.Cell)))
        {
            var ss = grp.Select(g => g.S).Order().ToArray();
            for (int i = 1; i < ss.Length; i++)
                if (ss[i] - ss[i - 1] < 6f) e.Add($"s={ss[i]:F0}: same sign repeated within 6 m");
        }
        return e;
    }

    private static readonly string[] Standing = ["signal", "stop_pole", "shelter", "queue_rail", "kerb_rail", "ped", "ph_", "lamp", "quay_rail", "works", "dt_", "round_sign", "round_ahead"];

    /// <summary>Distance along the street and sideways from its centre.</summary>
    private static (float S, float X) Locate(StreetPath path, System.Numerics.Vector3 p)
    {
        float best = 0, x = 99, bd = float.MaxValue;
        for (int s = 0; s <= path.Length; s++)
        {
            var f = path.At(s);
            var d = p - f.Pos; d.Y = 0;
            if (d.LengthSquared() >= bd) continue;
            (bd, best) = (d.LengthSquared(), s);
            // Off the end of the path the nearest point is not beside us, so measure sideways only.
            x = System.Numerics.Vector3.Dot(d, f.Right);
        }
        return (best, x);
    }

    private const float BusTop = 0.3f;
}
