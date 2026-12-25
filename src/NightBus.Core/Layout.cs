using System.Numerics;

namespace NightBus.Core;

public enum District { OldTown, Walled }

/// <summary>One building front. Base is levelled to the lowest road height along its width.</summary>
public sealed record Plot(int Index, District District, int Side, float S0, float Width, int Bays, int Floors,
    float BaseY, float FloorHeight, int Palette)
{
    public float Mid => S0 + Width / 2;
    public float Top => BaseY + StreetLayout.GroundHeight + Floors * FloorHeight;
}

/// <summary>A module instance. Origin is bottom centre of its front face; it faces Facing.</summary>
public readonly record struct Placement(string Module, Vector3 Pos, Vector3 Facing, Vector3 Scale, int Palette,
    int LitPercent, int Seed);

public enum SignKind { Blade, Fascia, Overhead }

/// <summary>A sign panel. S/X/Y is its centre in street space (Y above the road).</summary>
public sealed record Sign(SignKind Kind, bool Vertical, int Cell, int Side, float S, float X, float Y, float W, float H,
    Vector3 Centre, Vector3 Normal, Vector3 Across, bool Flicker);

public readonly record struct Lamp(int Side, float S, float X, float Y, Vector3 Pos, bool Lit);
public readonly record struct Alley(int Side, float S, float Width, float Depth);
public readonly record struct Wire(Vector3 A, Vector3 B, float Sag);
public readonly record struct Tower(Vector3 Pos, float W, float D, float H, int Seed);

/// <summary>The hand-arranged stage-1 street: an old shopping street that squeezes into a walled block.</summary>
public sealed class StreetLayout
{
    public const int GeneratorVersion = 1;
    public const int Length = 500;
    public const int WalledFrom = 210;
    public const int RideFrom = 30, RideTo = 420;
    public const float GroundHeight = 3.6f, BayWidth = 3f, KerbHeight = 0.14f;
    public const float SignClearance = 5.5f;
    public const float BusHalfWidth = 1.25f, BusHeight = 4.4f, BusMargin = 0.35f;
    public const int VerticalCells = 16, HorizontalCells = 16;

    public ulong Seed { get; }
    public StreetPath Path { get; }
    public List<Plot> Plots { get; } = [];
    public List<Placement> Modules { get; } = [];
    public List<Sign> Signs { get; } = [];
    public List<Lamp> Lamps { get; } = [];
    public List<Alley> Alleys { get; } = [];
    public List<Wire> Wires { get; } = [];
    public List<Tower> Towers { get; } = [];

    public static District DistrictAt(float s) => s < WalledFrom ? District.OldTown : District.Walled;

    /// <summary>0 in the old town, 1 in the walled block, eased across the boundary (used for presets).</summary>
    public static float WalledBlend(float s)
    {
        float t = Math.Clamp((s - (WalledFrom - 25)) / 40f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float FacadeX(District d) => d == District.OldTown ? 4.75f : 3.5f;

    public static float RoadHalf(float s)
        => 2.25f - 0.25f * Math.Clamp((s - (WalledFrom - 15)) / 15f, 0, 1);

    public StreetLayout(ulong seed)
    {
        Seed = seed;
        Path = new StreetPath(seed, Length);
        foreach (int side in (int[])[-1, 1])
        {
            BuildSide(side, District.OldTown, 0, WalledFrom);
            BuildSide(side, District.Walled, WalledFrom, Length - 2);
        }
        BuildLamps();
        BuildWires();
        BuildPedestrians();
        BuildSkyline();
    }

    private void BuildSide(int side, District d, float from, float to)
    {
        bool walled = d == District.Walled;
        float s = from;
        float nextAlley = from + 14 + Rand.For(Seed, Layer.Plot, side, 999).Int(0, 10);
        int lastPalette = -1, lastFloors = 0;
        while (to - s >= 2 * BayWidth)
        {
            int index = Plots.Count;
            var r = Rand.For(Seed, Layer.Plot, (int)s, side);
            if (walled && s >= nextAlley && to - s > 12)
            {
                var alley = new Alley(side, s + 0.8f, 1.6f, r.Int(11, 15));
                Alleys.Add(alley);
                s += alley.Width;
                nextAlley = s + r.Int(25, 38);
                continue;
            }
            int bays = Math.Min(r.Int(2, 3), (int)((to - s) / BayWidth));
            if ((to - s) - bays * BayWidth < 2 * BayWidth) bays = (int)((to - s) / BayWidth);
            float width = bays * BayWidth;
            int floors = walled ? r.Int(9, 13) : r.Int(4, 8);
            if (floors == lastFloors) floors += floors > (walled ? 10 : 5) ? -1 : 1;
            int palette = r.Int(0, 6);
            if (palette == lastPalette) palette = (palette + 1) % 7;
            lastPalette = palette; lastFloors = floors;
            float low = Math.Min(Path.At(s).Pos.Y, Path.At(s + width).Pos.Y);
            // Walled floors never line up with the neighbours: height is offset per plot.
            float fh = walled ? 2.7f + r.Int(0, 4) * 0.1f : 3.2f;
            var plot = new Plot(index, d, side, s, width, bays, floors, low, fh, palette);
            Plots.Add(plot);
            BuildFacade(plot);
            s += width;
        }
    }

    private static readonly string[] OldFloors = ["tl_floor_a", "tl_floor_b", "tl_floor_c"];
    private static readonly string[] WalledFloors = ["wl_floor_a", "wl_floor_b", "wl_floor_c", "wl_floor_a"];

    private void BuildFacade(Plot p)
    {
        bool walled = p.District == District.Walled;
        var f = Path.At(p.Mid);
        float fx = FacadeX(p.District) * p.Side;
        var facing = f.Right * -p.Side;
        Vector3 At(int bay, float y) => f.At(fx, 0, (bay - (p.Bays - 1) / 2f) * BayWidth) with { Y = p.BaseY + y };

        var r = Rand.For(Seed, Layer.Facade, p.Index);
        int stairBay = r.Int(0, p.Bays - 1);
        string column = r.Pick(OldFloors);
        for (int b = 0; b < p.Bays; b++)
        {
            bool shop = r.Percent(walled ? 38 : 62);
            string ground = b == stairBay && p.Bays > 2 && !walled ? "tl_ground_stair"
                : walled ? shop ? "wl_ground_b" : "wl_ground_a"
                : shop ? "tl_ground_shop" : "tl_ground_shutter";
            Modules.Add(new(ground, At(b, 0), facing, Vector3.One, p.Palette, 100, r.Int(0, 9999)));
            if (ground != "tl_ground_stair") Fascia(p, b, ground is "tl_ground_shop" or "wl_ground_b", ref r);
        }
        for (int k = 0; k < p.Floors; k++)
            for (int b = 0; b < p.Bays; b++)
            {
                string m = walled ? r.Pick(WalledFloors) : r.Percent(80) ? column : r.Pick(OldFloors);
                Modules.Add(new(m, At(b, GroundHeight + k * p.FloorHeight), facing,
                    new Vector3(1, p.FloorHeight / 3.2f, 1), p.Palette, walled ? 46 : 38, r.Int(0, 9999)));
            }
        for (int b = 0; b < p.Bays; b++)
            Modules.Add(new(walled ? "wl_roof" : "tl_roof", At(b, GroundHeight + p.Floors * p.FloorHeight), facing,
                Vector3.One, p.Palette, 0, r.Int(0, 9999)));
        Blades(p);
    }

    private readonly Dictionary<(bool, int), List<float>> _used = [];

    /// <summary>Pick a sign design not already used within 45 m (the short demo street has 32 designs).</summary>
    private int PickCell(bool vertical, float s, ref Rand r)
    {
        int n = vertical ? VerticalCells : HorizontalCells, start = r.Int(0, n - 1), best = start;
        float bestGap = -1;
        for (int i = 0; i < n; i++)
        {
            int c = (start + i) % n;
            float gap = _used.TryGetValue((vertical, c), out var l) ? l.Min(x => Math.Abs(x - s)) : float.MaxValue;
            if (gap > bestGap) { best = c; bestGap = gap; }
            if (gap > 45) break;
        }
        if (!_used.TryGetValue((vertical, best), out var used)) _used[(vertical, best)] = used = [];
        used.Add(s);
        return best;
    }

    private void Fascia(Plot p, int bay, bool lit, ref Rand r)
    {
        if (!lit && !r.Percent(35)) return;
        float s = p.S0 + (bay + 0.5f) * BayWidth;
        var f = Path.At(p.Mid);
        float x = (FacadeX(p.District) - 0.42f) * p.Side;
        var c = f.At(x, 0, s - p.Mid) with { Y = p.BaseY + 3.18f };
        Signs.Add(new(SignKind.Fascia, false, PickCell(false, s, ref r), p.Side, s, x, c.Y - Path.At(s).Pos.Y, 2.8f, 0.7f,
            c, f.Right * -p.Side, f.Forward * -p.Side, false));
    }

    private void Blades(Plot p)
    {
        bool walled = p.District == District.Walled;
        var r = Rand.For(Seed, Layer.Sign, p.Index);
        float facade = FacadeX(p.District);
        int want = walled ? r.Percent(65) ? 1 : 0 : r.Int(1, 3);
        for (int i = 0; i < want; i++)
        {
            float s = p.S0 + 0.7f + (p.Width - 1.4f) * (i + 0.5f) / want;
            float road = Path.At(s).Pos.Y;
            bool vertical = walled || r.Percent(60);
            bool overhead = !walled && r.Percent(50);
            float w, h, y, gap = 0.35f;
            if (vertical)
            {
                w = overhead ? 1.25f : walled ? 0.8f : 1.0f + r.Int(0, 2) * 0.1f;
                h = w * 4;
                y = (overhead ? SignClearance + 0.4f + r.Int(0, 25) * 0.1f : 3.75f + r.Int(0, 6) * 0.1f) + h / 2;
            }
            else
            {
                // Wide panels reach across the carriageway, so they hang above the 5.5 m clearance line.
                w = overhead ? 4.4f : 3.2f; h = w / 4;
                y = SignClearance + 0.3f + r.Int(0, 30) * 0.1f + h / 2;
            }
            float x = (facade - gap - w / 2) * p.Side;
            if (Signs.Any(q => q.Kind != SignKind.Fascia && q.Side == p.Side && Math.Abs(q.S - s) < 1.6f
                    && Math.Abs(q.Y - y) < (q.H + h) / 2 + 0.2f)) continue;
            var f = Path.At(s);
            Signs.Add(new(overhead ? SignKind.Overhead : SignKind.Blade, vertical, PickCell(vertical, s, ref r), p.Side, s, x, y,
                w, h, f.At(x, 0) with { Y = road + y }, -f.Forward, f.Right, r.Percent(9)));
        }
    }

    private void BuildLamps()
    {
        for (int i = 0, s = 8; s < Length - 5; i++, s += 24)
        {
            int side = i % 2 == 0 ? -1 : 1;
            bool walled = DistrictAt(s) == District.Walled;
            // Fewer lamps work inside the walled block.
            bool lit = !walled || Rand.For(Seed, Layer.Lamp, i).Percent(65);
            float kerb = RoadHalf(s) + 0.35f;
            var f = Path.At(s);
            Modules.Add(new("lamp", f.At(kerb * side, KerbHeight), f.Right * -side, Vector3.One, 0, lit ? 100 : 0, i));
            float x = (kerb - 1.3f) * side;
            Lamps.Add(new(side, s, x, 6.9f, f.At(x, 6.9f), lit));
        }
    }

    private void BuildWires()
    {
        for (int s = 12; s < Length - 10; s += 5)
        {
            var r = Rand.For(Seed, Layer.Wire, s);
            bool walled = DistrictAt(s) == District.Walled;
            if (!r.Percent(walled ? 75 : 30)) continue;
            float x = FacadeX(DistrictAt(s));
            var a = Path.At(s);
            var b = Path.At(s + r.Int(-4, 4));
            float sag = r.Range(0.2f, 0.6f);
            Wires.Add(new(a.At(-x, r.Range(7.2f, 14)), b.At(x, r.Range(7.2f, 14)), sag));
        }
    }

    private void BuildPedestrians()
    {
        for (int s = 40; s < Length - 20; s += 7)
        {
            var r = Rand.For(Seed, Layer.Prop, s);
            bool walled = DistrictAt(s) == District.Walled;
            if (!r.Percent(walled ? 22 : 50)) continue;
            int side = r.Percent(50) ? 1 : -1;
            float x = walled ? 2.75f : r.Range(3.1f, 3.9f);
            var f = Path.At(s);
            float turn = r.Percent(50) ? 1 : -1;
            Modules.Add(new(r.Percent(65) ? "ped_umbrella" : "ped", f.At(x * side, KerbHeight),
                Vector3.Normalize(f.Forward * turn + f.Right * r.Range(-0.4f, 0.4f)), Vector3.One, 0, 0, r.Int(0, 9999)));
        }
    }

    private void BuildSkyline()
    {
        for (int i = 0; i < 70; i++)
        {
            var r = Rand.For(Seed, Layer.Skyline, i);
            var f = Path.At(i * Length / 70f);
            int side = i % 2 == 0 ? -1 : 1;
            Towers.Add(new(f.At(side * r.Int(32, 95), -6), r.Int(14, 24), r.Int(14, 24), r.Int(38, 105), r.Int(0, 9999)));
        }
        // Beyond the last bend, so the street never ends in empty sky.
        var e = Path.At(Length);
        for (int i = 0; i < 9; i++)
        {
            var r = Rand.For(Seed, Layer.Skyline, 1000 + i);
            Towers.Add(new(e.At((i - 4) * 17, -6, r.Int(12, 70)), 17, 17, r.Int(35, 95), r.Int(0, 9999)));
        }
    }

    /// <summary>Order-sensitive fingerprint of every structural choice, for the same-seed-same-city check.</summary>
    public ulong Fingerprint()
    {
        ulong h = Seed;
        void Add(int v) => h = Hash.Mix(h ^ (uint)v);
        void AddF(float v) => Add((int)MathF.Round(v * 100));
        foreach (var p in Plots) { Add(p.Side); AddF(p.S0); Add(p.Bays); Add(p.Floors); Add(p.Palette); AddF(p.FloorHeight); }
        foreach (var m in Modules) { foreach (char c in m.Module) Add(c); Add(m.Seed); Add(m.Palette); }
        foreach (var g in Signs) { Add((int)g.Kind); Add(g.Cell); AddF(g.S); AddF(g.X); AddF(g.W); }
        foreach (var a in Alleys) { Add(a.Side); AddF(a.S); AddF(a.Depth); }
        Add(Lamps.Count(l => l.Lit)); Add(Wires.Count);
        return h;
    }
}
