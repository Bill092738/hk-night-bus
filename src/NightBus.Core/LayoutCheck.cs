namespace NightBus.Core;

/// <summary>Data-only checks: no window needed, so a thousand seeds run in seconds.</summary>
public static class LayoutCheck
{
    public static List<string> Run(StreetLayout l)
    {
        var e = new List<string>();
        float half = StreetLayout.BusHalfWidth + StreetLayout.BusMargin;

        for (int s = 0; s < StreetLayout.Length - 1; s++)
        {
            var a = l.Path.At(s); var b = l.Path.At(s + 1);
            if (Math.Abs(a.Grade) > 0.10f) e.Add($"s={s}: grade {a.Grade:P1} over 10%");
            float turn = MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(a.Forward, b.Forward), -1, 1));
            if (turn > 1 / 12f) e.Add($"s={s}: turn radius under 12 m");
        }
        foreach (var g in l.Signs)
        {
            float inner = g.Kind == SignKind.Fascia ? Math.Abs(g.X) : Math.Abs(g.X) - g.W / 2;
            float bottom = g.Y - g.H / 2;
            // Overhead panels may even cross the centre line; a negative inner edge still means "over the road".
            if (inner < half && bottom < StreetLayout.BusHeight + BusTop) e.Add($"s={g.S:F0}: {g.Kind} sign in bus envelope");
            if (inner < StreetLayout.RoadHalf(g.S) && bottom < StreetLayout.SignClearance)
                e.Add($"s={g.S:F0}: {g.Kind} sign over road at {bottom:F2} m");
        }
        foreach (var b in l.Signs.Where(g => g.Kind != SignKind.Fascia))
            if (l.Signs.Any(g => g.Kind == SignKind.Fascia && g.Side == b.Side && Math.Abs(g.S - b.S) < g.W / 2 && b.Y - b.H / 2 < g.Y + g.H / 2 - 0.3f))
                e.Add($"s={b.S:F0}: hanging sign cuts through a shopfront sign");
        foreach (var p in l.Lamps)
            if (Math.Abs(p.X) < half && p.Y < StreetLayout.SignClearance) e.Add($"s={p.S:F0}: lamp in bus envelope");
        foreach (var p in l.Plots)
        {
            float lo = Math.Min(l.Path.At(p.S0).Pos.Y, l.Path.At(p.S0 + p.Width).Pos.Y);
            if (p.BaseY > lo + 0.01f) e.Add($"plot {p.Index}: base floats {p.BaseY - lo:F2} m above the road");
            float hi = Math.Max(l.Path.At(p.S0).Pos.Y, l.Path.At(p.S0 + p.Width).Pos.Y);
            if (hi - p.BaseY > 1.0f) e.Add($"plot {p.Index}: ground floor buried {hi - p.BaseY:F2} m");
        }
        foreach (int side in (int[])[-1, 1])
        {
            float s = 0;
            var spans = l.Plots.Where(p => p.Side == side).Select(p => (p.S0, End: p.S0 + p.Width))
                .Concat(l.Alleys.Where(a => a.Side == side).Select(a => (S0: a.S - a.Width / 2, End: a.S + a.Width / 2)))
                .OrderBy(x => x.S0);
            foreach (var (s0, end) in spans)
            {
                if (s0 < s - 0.01f) e.Add($"side {side}: plots overlap at s={s0:F1}");
                if (s0 > s + 0.01f) e.Add($"side {side}: hole in street wall at s={s:F1}");
                s = end;
            }
            if (s < StreetLayout.RideTo + 60) e.Add($"side {side}: street wall stops at s={s:F0}");
        }
        foreach (var grp in l.Signs.GroupBy(g => (g.Vertical, g.Cell)))
        {
            var ss = grp.Select(g => g.S).Order().ToArray();
            for (int i = 1; i < ss.Length; i++)
                if (ss[i] - ss[i - 1] < 6f) e.Add($"s={ss[i]:F0}: same sign repeated within 6 m");
        }
        return e;
    }

    private const float BusTop = 0.3f;
}
