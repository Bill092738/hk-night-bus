using System.Numerics;

namespace NightBus.Core;

public enum PanelKind { Ahead, Exit, Interchange, Start, End, Count3, Count2, Count1, Back, Tunnel }
/// <summary>A sign over or beside the expressway. S and X are its middle, Y its lower edge above the road; Far ones face the other carriageway.</summary>
public readonly record struct Panel(PanelKind Kind, float S, float X, float Y, float W, float H, bool Far, string Name = "", string English = "", string Tag = "")
{
    /// <summary>What is written on it; signs that say the same share a picture.</summary>
    public (PanelKind Kind, string Name, string English, string Tag) Face => (Kind, Name, English, Tag);
}
/// <summary>A frame over a carriageway, from X0 to X1, that carries panels.</summary>
public readonly record struct Gantry(float S, float X0, float X1);
public readonly record struct HighwayLamp(float S, float X, bool Twin);

/// <summary>The expressway: what stands on it and beside it. Its road, walls and piers are drawn from <see cref="Highway"/> itself.</summary>
public sealed partial class StreetLayout
{
    public List<Panel> Panels { get; } = [];
    public List<Gantry> Gantries { get; } = [];
    public List<HighwayLamp> HighwayLamps { get; } = [];
    /// <summary>Stretches of glass screens on the left parapet, where people live close by.</summary>
    public List<(float From, float To)> Screens { get; } = [];
    public const float LampHeight = 10.5f, GantryClear = 5.7f;

    private void BuildHighway(Highway h)
    {
        Houses(h);
        FootRoads(h);
        Lanes(h);
        for (float s = h.From + Highway.Apron + 9; s < h.To - Highway.Apron - 6; s += 32)
        {
            if (h.InTunnel(s, 12)) continue;
            HighwayLamps.Add(new(s, h.Middle(s), true));
            foreach (float x in (float[])[h.Middle(s) - 2.6f, h.Middle(s) + 2.6f]) Lamps.Add(new(0, s, 99, LampHeight - .2f, Path.At(s).At(x, LampHeight - .2f), true) { Power = 8 });
        }
        Overhead(h);
        for (float s = h.MainFrom - 40; s < h.MainTo + 20; )
        {
            var r = Rand.For(Seed, Layer.Highway, 100 + (int)s);
            float l = 24 + 4 * r.Int(0, 9);
            if (r.Percent(38) && h.Under(s) > 5 && h.Under(s + l) > 5 && h.OnLand(s) == 0 && h.OnLand(s + l) == 0) Screens.Add((s, s + l));
            s += l + 12;
        }
    }

    /// <summary>Tenements on both sides, down in the street; their third and fourth floors look at the deck.</summary>
    private void Houses(Highway h)
    {
        foreach (int side in (int[])[-1, 1])
        {
            int lastFloors = 0;
            for (float s = h.From + Highway.Cross; s < h.To - Highway.Cross - 1; )
            {
                var r = Rand.For(Seed, Layer.Highway, (int)s, side);
                float left = h.To - Highway.Cross - s;
                int bays = Math.Min(r.Int(2, 4), (int)(left / BayWidth));
                if (left - bays * BayWidth < 2 * BayWidth) bays = Math.Max(1, (int)(left / BayWidth));
                float width = bays * BayWidth, mid = s + width / 2;
                s += width;
                // Where the ground rises there are no streets any more.
                if (h.OnLand(mid - width / 2) > 0 || h.OnLand(mid + width / 2) > 0) continue;
                int floors = r.Int(5, 9), palette = r.Int(0, 6);
                if (bays == 2 && r.Percent(50)) floors = r.Int(11, 18);
                if (floors == lastFloors) floors++;
                lastFloors = floors;
                var f = Path.At(mid);
                Vector3 facing = f.Right * -side, at = f.At(h.Wall(side, mid) , -h.Under(mid)), half = f.Forward * (width / 2);
                Front(at, facing, bays, floors, 3.2f, palette, District.OldTown, 9, ref r, f.Forward, NoSign);
                Masses.Add(new(at - half, at + half, -facing, at.Y - .3f, at.Y + GroundHeight, 9, palette));
                if (!r.Percent(side < 0 ? 42 : 55)) continue;
                // Signs meant for whoever drives past up here.
                bool tall = r.Percent(60);
                float w = tall ? 1.25f : 4.4f, height = tall ? 5 : 1.1f, y = Math.Max(3.9f, h.Under(mid) + r.Range(.8f, 4.5f)) + height / 2, out_ = tall ? .55f + w / 2 : 1.35f;
                var c = at + facing * out_ + Vector3.UnitY * y + f.Forward * r.Range(-width / 2 + 1, width / 2 - 1) * (tall ? 1 : 0);
                if (tall) Signs.Add(new(SignKind.Blade, true, PickCell(true, mid, ref r), 0, mid, 99, y, w, height, c, -f.Forward, f.Right, r.Percent(10)));
                else Signs.Add(new(SignKind.Fascia, false, PickCell(false, mid, ref r), 0, mid, 99, y, w, height, c, facing, Vector3.Cross(Vector3.UnitY, facing), r.Percent(10)));
            }
            // Lamps of the street beside the piers.
            for (float s = h.From + 30; s < h.To - 26; s += 30)
            {
                if (h.OnLand(s) > 0) continue;
                var f = Path.At(s);
                float x = h.Wall(side, s) - side * 2.6f, y = -h.Under(s);
                Modules.Add(new("lamp", f.At(x, y + KerbHeight), f.Right * -side, Vector3.One, 0, 100, (int)s));
                Lamps.Add(new(0, s, 99, y + 6.9f, f.At(x - side * 1.3f, y + 6.9f), true));
            }
        }
    }

    /// <summary>The road that crosses at the foot of each ramp, with houses along it.</summary>
    private void FootRoads(Highway h)
    {
        foreach (bool start in (bool[])[true, false])
        {
            float a = start ? h.From : h.To - Highway.Cross, b = a + Highway.Cross, mid = (a + b) / 2;
            var f = Path.At(mid);
            float inner = FacadeX(start ? District.OldTown : District.Walled) + FlankDepth;
            foreach (int side in (int[])[-1, 1])
            {
                Vector3 outward = f.Right * side;
                int key = (int)mid * 10 + side * 2;
                float wall = Math.Abs(h.Wall(side, mid));
                // One row runs on from the last house of the street, the other from the first one beside the ramp.
                float near = start ? inner : wall + 9, far = start ? wall + 9 : inner;
                Row(f.At(near * side, -.2f, -Highway.Cross / 2), outward, f.Forward, (int)((78 - near) / BayWidth), key, 4, 8);
                Row(f.At(far * side, -.2f, Highway.Cross / 2), outward, -f.Forward, (int)((78 - far) / BayWidth), key + 1, 4, 8);
                Row(f.At(80 * side, -.3f, -9 * side), f.Forward * side, -outward, 6, key + 5, 6, 9);
                // Flanks of the houses beside the ramp.
                var corner = f.At((wall + 4.5f) * side, 0, Highway.Cross / 2 * (start ? 1 : -1));
                var r = Rand.For(Seed, Layer.Highway, key, 9);
                Front(corner, f.Forward * (start ? -1 : 1), 3, 5, 3.2f, r.Int(0, 6), District.OldTown, 0, ref r, default, NoSign, flank: true);
                for (int i = 0; i < 3; i++)
                {
                    float x = (14 + i * 20) * side; int e = i % 2 == 0 ? 1 : -1;
                    Modules.Add(new("lamp", f.At(x, KerbHeight, e * 3.85f), f.Forward * -e, Vector3.One, 0, 100, i));
                    Lamps.Add(new(0, mid, 99, 6.9f, f.At(x, 6.9f, e * 2.55f), true));
                }
                for (float x = 24; x < 74; x += 6) Markings.Add(new(Mark.Solid, mid, x * side, 2.5f, .1f, false));
            }
        }
    }

    private void Line(float from, float to, Func<float, float> x, float w, Func<float, bool>? where = null)
    {
        for (float s = from; s < to; s += 4)
        {
            float l = Math.Min(4, to - s), a = x(s), b = x(s + l);
            if (where?.Invoke(s + l / 2) == false) continue;
            Markings.Add(new(Mark.Solid, s + l / 2, (a + b) / 2, w, l, false) { Drift = b - a });
        }
    }

    private void Lanes(Highway h)
    {
        float a = h.From + Highway.Apron + 1, b = h.To - Highway.Apron - 1;
        const float Edge = .15f;
        // Solid lines at the edges, broken ones between the lanes: 2 m of paint, 7 m of gap.
        Line(a, b, s => h.NearLeft(s) + .08f, Edge, s => h.ByPlatform(s) is 0 or > .32f);
        Line(a, b, s => h.NearRight(s) - .08f, Edge);
        Line(a, b, s => h.FarLeft(s) + .08f, Edge);
        Line(a, b, s => h.FarRight(s) - .08f, Edge);
        for (int lane = 1; lane < h.Lanes; lane++)
            for (float s = a + 2; s < b - 2; s += 9)
                foreach (bool far in (bool[])[false, true])
                {
                    float X(float q) => (far ? h.FarLeft(q) : h.NearLeft(q)) + lane * Highway.LaneWidth;
                    Markings.Add(new(Mark.Solid, s, X(s), .12f, 2, false) { Drift = X(s + 1) - X(s - 1) });
                }
        // Give way at the foot of the ramps.
        foreach (float x in (float[])[-.45f, .45f, 1.35f, -1.35f]) Paint(Mark.Solid, h.From + 1.2f, x, .6f, .2f, false);
        for (float x = h.FarLeft(h.From) + .5f; x < h.FarRight(h.From); x += .95f) Paint(Mark.Solid, h.From + Highway.Apron - .8f, x, .6f, .25f, false);
        if (!h.HasInterchange) return;

        float out0 = h.Interchange - Highway.PlatformBefore - Highway.Taper, out1 = h.Interchange - Highway.PlatformBefore, in0 = h.Interchange + Highway.PlatformAfter, in1 = in0 + Highway.Taper;
        // The lane of the bus has edges of its own; short broken lines where it leaves the carriageway and joins it again.
        Line(out0, in1, _ => -Highway.LaneWidth / 2 + .08f, Edge);
        Line(out0, in1, _ => Highway.LaneWidth / 2 - .08f, Edge, s => h.NearLeft(s) > Highway.LaneWidth / 2 + .15f && (s < out1 || s > in0));
        for (float s = out0 + 6; s < in1 - 6; s += 4)
            if (h.ByPlatform(s) is > .02f and < .32f) Markings.Add(new(Mark.Solid, s, h.NearLeft(s) + .08f, .2f, 1.8f, false) { Drift = h.NearLeft(s + .9f) - h.NearLeft(s - .9f) });
        // The ground nobody may drive on: arrowheads in the wedge between the two, pointing at who comes.
        for (float s = out0; s < in1; s += 3.2f)
        {
            float x0 = Highway.LaneWidth / 2 + .1f, x1 = h.NearLeft(s) - .1f, w = x1 - x0;
            if (w < .7f || s > out1 - 2 && s < in0 + 2) continue;
            var f = Path.At(s);
            int way = s < h.Interchange ? 1 : -1;
            foreach (int e in (int[])[-1, 1])
            {
                // Each half of an arrowhead is a bar at 45 degrees from the middle to an edge.
                var along = Vector3.Normalize(f.Forward * way + f.Right * e);
                var c = f.At((x0 + x1) / 2, 0) + along * (w / 4 * MathF.Sqrt(2));
                Markings.Add(new(Mark.Solid, 0, 0, .42f, w / 2 * MathF.Sqrt(2) + .1f, false) { On = new(c, along, new(-along.Z, 0, along.X), 0) });
            }
        }
    }

    /// <summary>Another place an expressway could lead to. Fictional.</summary>
    private static readonly (string Name, string English)[] Faraway = [("北環", "Pak Wan"), ("長渡橋", "Cheung To Bridge"), ("新塘", "San Tong"), ("望洋角", "Mong Yeung Kok"), ("白沙灣", "Pak Sha Wan East")];

    private void Overhead(Highway h)
    {
        var r = Rand.For(Seed, Layer.Highway, 1);
        var far = r.Pick(Faraway);
        var end = Stops[^1];
        float From(float s) => h.DeckLeft(s) - .1f;
        void Frame(float s, bool both = false)
        {
            Gantries.Add(new(s, From(s), h.Middle(s)));
            if (both) Gantries.Add(new(s, h.Middle(s), h.DeckRight(s) + .1f));
        }
        void Hang(PanelKind kind, float s, int lane, string name, string english, string tag = "") => Panels.Add(new(kind, s, h.Lane(lane, s) + (h.Lanes == 3 && lane > 0 ? Highway.LaneWidth / 2 : 0), GantryClear, 3.5f, 2.1f, false, name, english, tag));
        void Behind(float s) { for (int i = 0; i < 2; i++) Panels.Add(new(PanelKind.Back, s, h.FarLane(i, s), GantryClear, 3.5f, 2.1f, true)); }
        void Post(PanelKind kind, float s, float w, float height, string name = "", string english = "", string tag = "") => Panels.Add(new(kind, s, h.DeckLeft(s) - .02f + w / 2 * .2f, 1.75f, w, height, false, name, english, tag));

        Post(PanelKind.Start, h.From + Highway.Apron + 12, 1.3f, 1.7f, h.Name + "快速公路", h.English + " Expressway", h.Number.ToString());
        Post(PanelKind.End, h.To - Highway.Apron - 40, 1.3f, 1.7f);
        var stop = h.HasInterchange ? Stops.First(b => b.S == h.Interchange) : default;
        string exit = (r.Int(1, 9)).ToString();
        List<float> taken = [];
        // Never in a tunnel, nor so close behind another that one hides it.
        bool Free(float s) { if (s < h.MainFrom - 30 || s > h.MainTo + 20 || h.InTunnel(s, 14) || taken.Any(t => Math.Abs(t - s) < 55)) return false; taken.Add(s); return true; }
        if (h.HasInterchange)
        {
            float leave = h.Interchange - Highway.PlatformBefore - Highway.Taper;
            if (Free(leave + 4)) { Frame(leave + 4); Hang(PanelKind.Interchange, leave + 4, 0, stop.Name, stop.English, "exit"); Hang(PanelKind.Ahead, leave + 4, 1, far.Name, far.English); }
            if (Free(leave - 120)) { Frame(leave - 120); Hang(PanelKind.Interchange, leave - 120, 0, stop.Name, stop.English, "500 m"); Hang(PanelKind.Ahead, leave - 120, 1, far.Name, far.English); }
        }
        float off = h.MainTo - 20;
        if (Free(off)) { Frame(off); Hang(PanelKind.Exit, off, 0, end.Name, end.English, exit + "A"); Hang(PanelKind.Exit, off, 1, end.Name, end.English, exit + "A"); }
        if (Free(h.MainFrom + 18)) { Frame(h.MainFrom + 18, true); Hang(PanelKind.Ahead, h.MainFrom + 18, 0, end.Name, end.English, h.Number.ToString()); Hang(PanelKind.Ahead, h.MainFrom + 18, 1, far.Name, far.English, h.Number.ToString()); Behind(h.MainFrom + 18); }
        for (float s = h.MainFrom + 150; s < h.MainTo - 80; s += 170)
            if (Free(s)) { Frame(s, true); Hang(PanelKind.Ahead, s, 0, end.Name, end.English); Hang(PanelKind.Ahead, s, 1, far.Name, far.English); Behind(s); }
        // Three bars, two, one: how far it still is to the exit.
        float bars = h.HasInterchange ? h.Interchange - Highway.PlatformBefore - Highway.Taper : h.MainTo;
        for (int i = 0; i < 3; i++) if (!h.InTunnel(bars - 90 + i * 30, 6) && bars - 90 > h.MainFrom - 40) Post(PanelKind.Count3 + i, bars - 90 + i * 30, .8f, 1.3f);
    }
}
