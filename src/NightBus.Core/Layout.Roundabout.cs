using System.Numerics;

namespace NightBus.Core;

/// <summary>Where a narrow street and a wide road meet: the paint on the ground, and the roundabout with its bed, signs, lamps and houses.</summary>
public sealed partial class StreetLayout
{
    /// <summary>A line on the ground between two points: across, and out towards the wide road. dash: so much paint and so much gap, 0 for a solid line.</summary>
    private void Slant(Frame f, int way, Vector2 a, Vector2 b, float w, float dash = 0, float gap = 0, bool yellow = false)
    {
        Vector3 p = f.At(a.X, 0, a.Y * way), d = f.At(b.X, 0, b.Y * way) - p;
        float l = d.Length(); d /= l;
        var on = new Frame(p, d, Vector3.Normalize(Vector3.Cross(d, Vector3.UnitY)), 0);
        for (float s = 0; s < l - .1f; s += dash + gap)
        {
            float n = dash == 0 ? l : Math.Min(dash, l - s);
            Markings.Add(new(Mark.Solid, s + n / 2, 0, w, n, yellow) { On = on });
            if (dash == 0) break;
        }
    }

    /// <summary>Two broken lines one behind the other: give way here.</summary>
    private void GiveWay(Frame f, int way, Vector2 a, Vector2 b)
    {
        var back = Vector2.Normalize(new(b.Y - a.Y, a.X - b.X)) * .32f;
        Slant(f, way, a, b, .2f, .6f, .3f); Slant(f, way, a + back, b + back, .2f, .6f, .3f);
    }

    /// <summary>
    /// Lines of the place where the street opens into the wide road. from is the edge of the street, to where the lanes begin, both out
    /// from the middle; everything is across from the way of the bus.
    /// </summary>
    private void PaintFoot(Highway h, bool start, Frame f, int way, float from, float to)
    {
        float s = start ? h.From + h.Flat(true) + 1 : h.To - h.Flat(false) - 1, half = RoadHalf(start ? h.From : h.To) - .25f;
        // Whoever leaves the narrower or the ending way waits.
        if (start) { GiveWay(f, way, new(-half, from + 1), new(half, from + 1)); GiveWay(f, way, new(h.FarRight(s) - .3f, to - 1), new(h.FarLeft(s) + .3f, to - 1)); }
        else GiveWay(f, way, new(h.NearRight(s) - .3f, to - 1), new(h.NearLeft(s) + .3f, to - 1));
        // Where the bus goes, from the kerbs of the one to the lane of the other.
        foreach (int e in (int[])[-1, 1]) Slant(f, way, new(e * (half + .1f), from + 1.8f), new(e * (Highway.LaneWidth / 2 - .08f), to - (start ? 0 : 1.8f)), .1f, 1, 1.2f);
        // The reserve begins as paint.
        float m = h.Middle(s);
        foreach (int e in (int[])[-1, 1]) Slant(f, way, new(m + e * 1.15f, to), new(m, to - 6), .15f);
        for (float z = 1; z < 5; z += 1.3f) Slant(f, way, new(m - (6 - z) / 6 * 1.05f, to - z), new(m + (6 - z) / 6 * 1.05f, to - z - .5f), .3f);
        // The road that crosses: it keeps left, and waits.
        foreach (int side in (int[])[-1, 1])
        {
            float x = (side < 0 ? h.DeckLeft(s) : h.DeckRight(s)) + side * 2.6f, keep = side < 0 ? way : -way;
            GiveWay(f, way, side * keep > 0 ? new(x, keep * 3.3f) : new(x, keep * .2f), side * keep > 0 ? new(x, keep * .2f) : new(x, keep * 3.3f));
        }
    }

    private void BuildRoundabout(Highway h, bool start)
    {
        var plan = Roundabout.Of(h, Path, Route, start);
        int way = plan.Out, key = (start ? h.From : h.To) * 10;
        float at = start ? h.From + Roundabout.Span / 2f : h.To - Roundabout.Span / 2f, reach = Roundabout.Reach, lanes = start ? h.From + h.Flat(true) + 1 : h.To - h.Flat(false) - 1;
        var mid = plan.Middle;
        Vector3 Lift(float y) => Vector3.UnitY * y;
        void Lamp(float across, float away, Vector2 to, int i)
        {
            var d = Vector2.Normalize(to); var dir = plan.Dir(d.X, d.Y);
            Modules.Add(new("lamp", plan.At(across, away, KerbHeight), dir, Vector3.One, 0, 100, i));
            Lamps.Add(new(0, at, 99, 6.9f, plan.At(across, away, 6.9f) + dir * 1.3f, true));
        }

        // The bed in the middle: a wall of small tiles, trees, a tall lamp with two lanterns.
        Modules.Add(new("round_island", mid.Pos, mid.Forward, Vector3.One, 0, 0, key));
        var r = Rand.For(Seed, Layer.Highway, key, 31);
        for (int i = 0; i < 5; i++)
        {
            float t = i * MathF.Tau / 5 + r.Range(-.2f, .2f), far = r.Range(4.2f, 5.4f), big = r.Range(1.05f, 1.35f), turn = r.Range(0, 6.28f);
            Modules.Add(new("st_tree", mid.At(MathF.Cos(t) * far, .32f, MathF.Sin(t) * far), new(MathF.Sin(turn), 0, MathF.Cos(turn)), new(big, big * r.Range(1, 1.2f), big), 0, 0, r.Int(0, 9999)));
        }
        // The way of the bus lies this far left of the middle here.
        float out_ = Vector3.Dot(mid.Pos - Path.At(at).Pos, Path.At(at).Right);
        HighwayLamps.Add(new(at, out_, true));
        foreach (float x in (float[])[out_ - 2.6f, out_ + 2.6f]) Lamps.Add(new(0, at, 99, LampHeight - .2f, Path.At(at).At(x, LampHeight - .2f), true) { Power = 8 });

        // Everybody goes round to the left. Boards say so to whoever comes in, signs stand on the left of every way in.
        void Entry(float across, float away, Vector2 from, bool signs = true)
        {
            var to = Vector2.Normalize(from); var face = plan.Dir(to.X, to.Y);
            Modules.Add(new("round_chevrons", plan.At(to.X * 7.8f, to.Y * 7.8f, .36f), face, Vector3.One, 0, 100, 0));
            if (signs) Modules.Add(new("round_sign", plan.At(across, away, KerbHeight), face, Vector3.One, 0, 0, 0));
        }
        // Which half of a side road leads in: traffic keeps left.
        int Keep(int side) => side < 0 ? way : -way;
        if (start)
        {
            var (kerb, _) = plan.Edge(-1, -1);
            Entry(kerb - .45f, -reach + 2.2f, new(kerb + 2, -reach));
            Modules.Add(new("round_ahead", Path.At(h.From - 26).At(-(RoadHalf(h.From - 26) + .42f), KerbHeight), -Path.At(h.From - 26).Forward, Vector3.One, 0, 0, 0));
            Paint(Mark.Slow, h.From - 9, 0, 1.6f, 3.2f, false);
            Entry(plan.Edge(1, 1).Kerb + .5f, reach - .5f, new(Math.Min(plan.Edge(1, 1).Kerb - 3, 9), reach));
        }
        else
        {
            Entry(plan.Edge(-1, 1).Kerb - .5f, reach - .5f, new(Math.Max(plan.Edge(-1, 1).Kerb + 3, -9), reach));
            var ahead = Path.At(lanes - 26);
            Modules.Add(new("round_ahead", ahead.At(h.DeckLeft(lanes - 26) - .5f, h.Level ? KerbHeight : 0), -ahead.Forward, Vector3.One, 0, 0, 0));
            Paint(Mark.Slow, lanes - 8, 0, 1.6f, 3.2f, false);
        }

        var on = mid with { Pos = mid.Pos - mid.Right * Roundabout.Aside };
        PaintRing(h, start, plan, on, way, lanes, reach);

        foreach (int side in (int[])[-1, 1])
        {
            int keep = Keep(side);
            Vector3 outward = plan.Dir(side, 0);
            Entry(side * (Roundabout.Outer + 5.2f), keep * (Roundabout.ArmHalf + .5f), new(side * 20, keep * 1.7f));
            foreach (int away in (int[])[-1, 1])
            {
                var w = plan.Walls(side, away); int k = key + (side + 1) * 2 + (away + 1) / 2;
                Vector3 P(Vector2 q, float y = -.2f) => plan.At(q.X, q.Y, y);
                // The flank of the first house of the wide road; the street's own corner houses have theirs.
                if (away > 0)
                {
                    var rr = Rand.For(Seed, Layer.Highway, k, 9); var c = (w[0] + w[1]) / 2;
                    Front(P(c, 0), plan.Dir(0, -1), 3, 5, 3.2f, rr.Int(0, 6), District.OldTown, 0, ref rr, default, SideFascia(P(c, 0), plan.Dir(0, -1), 3), flank: true);
                }
                // A slanting row, and along the side road.
                var along = (w[2] - w[1]) / Roundabout.Plan.Slant; var inward = new Vector2(-along.Y, along.X); if (Vector2.Dot(inward, w[1]) > 0) inward = -inward;
                Row(P(w[1]), plan.Dir(along.X, along.Y), plan.Dir(inward.X, inward.Y), (int)(Roundabout.Plan.Slant / BayWidth), 7 * k, 5, 9, true);
                Row(P(w[2]), outward, plan.Dir(0, -away), (int)((80 - Math.Abs(w[2].X)) / BayWidth), 7 * k + 1, 4, 8);
                // Light in the corner, where the pavement is widest.
                var q = Vector2.Normalize(new(side, away * .95f)) * 17.6f;
                if (Math.Abs(plan.Edge(side, away).Kerb) < 13) Lamp(q.X, q.Y, -q, k); else Lamp(side * 27.5f, away * 6.6f, new(-side, -away * .6f), k);
                // Railings along the ring keep people from walking across to the flowers.
                var kerb = plan.Kerb(side, away);
                for (int i = 1; i < kerb.Length; i++)
                {
                    Vector2 a = kerb[i - 1], b = kerb[i], c = (a + b) / 2;
                    if (c.Length() > Roundabout.Outer + .4f || i % 3 != 1) continue;
                    var dir = Vector2.Normalize(c); var e = dir * (Roundabout.Outer + .28f);
                    if (Vector2.Distance(e, q) > 1.2f) Modules.Add(new("kerb_rail", plan.At(e.X, e.Y, KerbHeight), plan.Dir(-dir.X, -dir.Y), Vector3.One, 0, 0, 0));
                }
                // Somebody under the eaves.
                var p = Rand.For(Seed, Layer.Highway, k, 12);
                for (int i = 0; i < 3; i++)
                {
                    if (!p.Percent(60)) continue;
                    var s = Vector2.Lerp(w[1], w[2], p.Range(.15f, .85f)) + inward * p.Range(1.6f, 2.6f); var d = along * (p.Percent(50) ? 1 : -1);
                    Modules.Add(new(p.Percent(70) ? "ped_umbrella" : "ped", plan.At(s.X, s.Y, KerbHeight), plan.Dir(d.X, d.Y), Vector3.One, Someone(800 + k, i), 0, p.Int(0, 9999)));
                }
            }
            // The side road goes out of sight.
            Row(plan.At(side * 82, -9 * side * way, -.3f), mid.Forward * side, -outward, 6, 7 * key + side + 40, 6, 9);
            for (int i = 0; i < 2; i++) Lamp(side * (40 + i * 20), (i * 2 - 1) * (Roundabout.ArmHalf + .35f), new(0, 1 - i * 2), i);
        }
    }

    private void PaintRing(Highway h, bool start, Roundabout.Plan plan, Frame on, int way, float s, float reach)
    {
        const float Hold = Roundabout.Outer + .8f, Half = Roundabout.ArmHalf;
        float half = RoadHalf(start ? h.From : h.To) - .25f;
        if (start) { GiveWay(on, way, new(-half, -Hold), new(half, -Hold)); GiveWay(on, way, new(h.FarRight(s) - .3f, Hold), new(h.FarLeft(s) + .3f, Hold)); }
        else GiveWay(on, way, new(h.NearRight(s) - .3f, Hold), new(h.NearLeft(s) + .3f, Hold));
        // Between the two carriageways a painted nose, up to where the hedge or the wall begins.
        float m = h.Middle(s), end = reach + Highway.Apron - Highway.Cross;
        foreach (int e in (int[])[-1, 1]) Slant(on, way, new(m + e * 1.15f, end), new(m + e * .1f, Hold), .15f);
        for (float z = 1.2f; z < end - Hold - 1; z += 1.4f) { float w = 1.05f * (1 - z / (end - Hold)); Slant(on, way, new(m - w, end - z), new(m + w, end - z - .5f), .3f); }
        // Edge lines and lanes, over the level ground up to where the road's own begin.
        foreach (var x in (float[])[h.NearLeft(s) + .08f, h.NearRight(s) - .08f, h.FarLeft(s) + .08f, h.FarRight(s) - .08f]) Slant(on, way, new(x, reach), new(x, end + 1.2f), .15f);
        for (int lane = 1; lane < h.Lanes; lane++) foreach (float x in (float[])[h.NearLeft(s), h.FarLeft(s)]) Slant(on, way, new(x + lane * h.Pitch(s), Hold + 1), new(x + lane * h.Pitch(s), end), .12f, 2, 2);

        var mid = plan.Middle;
        // The edge of the stone rim, for wet nights.
        const int N = 48;
        for (int i = 0; i < N; i++)
        {
            Vector2 P(float t) { var (sin, cos) = MathF.SinCos(t * MathF.Tau / N); return new Vector2(cos, sin) * (Roundabout.Rim + .22f); }
            Slant(mid, way, P(i), P(i + 1.02f), .12f);
        }
        foreach (int side in (int[])[-1, 1])
        {
            // In on the left, out on the right, with a painted island between and a zebra further out.
            float keep = side < 0 ? way : -way, x = side * Hold, far = side * 23.4f;
            Vector2 a = new(x, keep * .75f), b = new(x, keep * (Half + .9f));
            // The second line lies behind the first, away from the ring.
            if (side * keep < 0) (a, b) = (b, a);
            GiveWay(mid, way, a, b);
            foreach (int e in (int[])[-1, 1]) Slant(mid, way, new(x + side * .4f, e * .75f), new(far, 0), .12f);
            for (float d = .9f; d < 5; d += 1.1f) { float w = .68f * (1 - d / 5.7f); Slant(mid, way, new(x + side * (.3f + d), -w), new(x + side * (.75f + d), w), .25f); }
            for (int i = 0; i < 7; i++) { float z = (i - 3) * .95f; Slant(mid, way, new(side * 24.4f, z), new(side * 27.2f, z), .5f); }
            for (int e = 0; e < 2; e++) Slant(mid, way, new(side * (e == 0 ? 23.9f : 27.7f), -Half + .2f), new(side * (e == 0 ? 23.9f : 27.7f), Half - .2f), .1f, .5f, .5f);
            Slant(mid, way, new(side * 29, 0), new(side * 76, 0), .1f, 2.5f, 3.5f);
        }
    }
}
