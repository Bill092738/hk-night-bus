using System.Numerics;

namespace NightBus.Core;

public enum District { Seafront, OldTown, Walled, Highway }

/// <summary>One building front. Base is levelled to the lowest road height along its width.</summary>
public sealed record Plot(int Index, District District, int Side, float S0, float Width, int Bays, int Floors,
    float BaseY, float FloorHeight, int Palette, bool Round = false)
{
    /// <summary>Round: goes round the inside of a turn, one bay to every four metres of the bus's way.</summary>
    public const int RoundBays = 6;
    public float Mid => S0 + Width / 2;
    public float Top => BaseY + StreetLayout.GroundHeight + Floors * FloorHeight;
}

/// <summary>A module instance. Origin is bottom centre of its front face; it faces Facing.</summary>
public readonly record struct Placement(string Module, Vector3 Pos, Vector3 Facing, Vector3 Scale, int Palette,
    int LitPercent, int Seed)
{
    /// <summary>What a small shop sells: the number of the sign above it, from 1. 0 is a shop without a sign.</summary>
    public int Goods { get; init; }
}

public enum SignKind { Blade, Fascia, Overhead }

/// <summary>A sign panel. S/X/Y is its centre in street space (Y above the road).</summary>
public sealed record Sign(SignKind Kind, bool Vertical, int Cell, int Side, float S, float X, float Y, float W, float H,
    Vector3 Centre, Vector3 Normal, Vector3 Across, bool Flicker);

public readonly record struct Lamp(int Side, float S, float X, float Y, Vector3 Pos, bool Lit)
{
    /// <summary>Tall ones are stronger; 1 is a lamp in a street.</summary>
    public float Power { get; init; } = 1;
}
public readonly record struct Alley(int Side, float S, float Width, float Depth);
/// <summary>The hollow body of a building. OpenA and OpenB: no ground-floor party wall at that end, because a modelled shop is behind it.</summary>
public readonly record struct Mass(Vector3 A, Vector3 B, Vector3 Inward, float Bottom, float Top, float Depth, int Palette, bool OpenA = false, bool OpenB = false)
{
    /// <summary>Off the ground: seen from below too.</summary>
    public bool Raised { get; init; }
    /// <summary>A hole in the wall, seen from inside.</summary>
    public bool Hollow { get; init; }
    /// <summary>Up to this height another face of the house stands at that end, and there is no bare wall.</summary>
    public float CoverA { get; init; } = float.MinValue;
    /// <summary>A room goes through the bare wall at that end: how far in, and from what height to what height.</summary>
    public (float Deep, float Low, float High) GapA { get; init; }
    public (float Deep, float Low, float High) GapB { get; init; }
    public float CoverB { get; init; } = float.MinValue;
}
/// <summary>Letter is the letter of lane 0; add the number of the lane.</summary>
public enum Mark { Solid, BusStop, LookRight, LookLeft, Box, TurnLeft, TurnRight, Ahead, In, Out, Slow, Letter }
/// <summary>Paint on the road: centre in street space, U across and V along the street.</summary>
public readonly record struct Marking(Mark Kind, float S, float X, float W, float L, bool Yellow, float Y = 0)
{
    /// <summary>Set for paint that is not on the way of the bus: S and X are then metres along this frame's forward and right.</summary>
    public Frame? On { get; init; }
    /// <summary>How far it moves to the right over its length, for lines that run at a slant to the way of the bus.</summary>
    public float Drift { get; init; }
    /// <summary>Paint that is neither white nor yellow.</summary>
    public Vector3? Colour { get; init; }
}
public enum ShopKind { Convenience, Ramen, Izakaya, Bakery }
/// <summary>A shop with a modelled interior. Floor is the middle of its threshold; it opens towards Facing.</summary>
public readonly record struct Shop(ShopKind Kind, int Plot, int Side, int Bay, float S, Vector3 Floor, Vector3 Facing)
{
    public int Bays => BaysOf(Kind);
    public string Module => Kind switch { ShopKind.Convenience => "shop_conv", ShopKind.Ramen => "shop_ramen", ShopKind.Bakery => "shop_bakery", _ => "shop_iza" };
    public static int BaysOf(ShopKind k) => k == ShopKind.Convenience ? 2 : 1;
}
public readonly record struct Wire(Vector3 A, Vector3 B, float Sag);
public readonly record struct Tower(Vector3 Pos, float W, float D, float H, int Seed, int Crown = 0);

/// <summary>Harbour terminus, old shopping street, walled block: everything along one route, worked out from the seed.</summary>
public sealed partial class StreetLayout
{
    public const int GeneratorVersion = 17;
    public const float FlankDepth = 12;
    // The edges of the terminus, metres from the way of the bus. Water starts beyond the quay.
    public const float PromenadeFrom = 9, QuayX = 13, QuayS = 92, TerminusLeft = -31, TerminusBack = -42;
    /// <summary>What else stands in the yard: a spare bus, and taxis along the waterfront road with the forecourt on their left.</summary>
    public static readonly (string Module, float X, float S, bool Across)[] Waiting = [("bus", Terminus.LayoverX, Terminus.Layover[1], false), ("bus", Terminus.LayoverX, Terminus.Layover[0], false), ("taxi", -9, 96, true), ("taxi", -14.5f, 96, true), ("taxi", -26, 96, true)];
    public const float GroundHeight = 3.6f, BayWidth = 3f, KerbHeight = 0.14f;
    public const float SignClearance = 5.5f;
    public const float BusHalfWidth = 1.25f, BusHeight = 4.4f, BusMargin = 0.35f;
    public const int VerticalCells = 16, HorizontalCells = 16;

    public ulong Seed { get; }
    public Route Route { get; }
    private const int SeafrontTo = Route.SeafrontTo;
    private int Length => Route.Length;
    private int WalledFrom => Route.WalledFrom;
    private IReadOnlyList<Junction> Junctions => Route.Junctions;
    private IReadOnlyList<BusStop> Stops => Route.Stops;
    private District DistrictAt(float s) => Route.DistrictAt(s);
    private bool Opening(float s, int side, float margin = 0) => Route.Opening(s, side, margin);
    private bool Reserved(float s, int side) => Route.Reserved(s, side);
    private float RoadHalf(float s) => Route.RoadHalf(s);
    public StreetPath Path { get; }
    public List<Plot> Plots { get; } = [];
    public List<Placement> Modules { get; } = [];
    public List<Sign> Signs { get; } = [];
    public List<Lamp> Lamps { get; } = [];
    public List<Alley> Alleys { get; } = [];
    public List<Wire> Wires { get; } = [];
    public List<Tower> Towers { get; } = [];
    public List<Mass> Masses { get; } = [];
    public List<Marking> Markings { get; } = [];
    public List<Shop> Shops { get; } = [];
    /// <summary>The leaves of the door at the terminus that opens, shut, and the way each of them slides.</summary>
    public List<(Placement Leaf, Vector3 Slide)> Doors { get; } = [];
    /// <summary>The flats at the terminus: the stairs that lead to each, and its door, which stands where its hinge is. For one with a lock also
    /// what appears once it is open, and the front it takes the place of; those of the others are among the modules.</summary>
    public List<(Flat Plan, Placement Stairs, Placement Door, Placement Rooms, Placement Clear, Placement Shut, Placement Bath)> Flats { get; } = [];
    public float SignalOffset { get; }

    public static float FacadeX(District d) => d switch { District.Walled => 3.5f, District.Highway => 10, _ => 4.75f };

    public StreetLayout(ulong seed, Route? route = null)
    {
        Seed = seed;
        Route = route ?? Route.Default;
        if (Route.Problems() is { Count: > 0 } wrong) throw new ArgumentException("route: " + string.Join("; ", wrong));
        Path = new StreetPath(seed, Route);
        SignalOffset = Rand.For(seed, Layer.Junction, 0).Int(0, (int)Signals.Cycle - 1);
        foreach (int side in (int[])[-1, 1])
        {
            float from = SeafrontTo;
            foreach (var j in Junctions.Where(j => j.Opens(side) || j.Turn != Turn.None))
            {
                bool round = !j.Opens(side);
                float gap = round ? Junction.ArcHalf : j.Gap;
                BuildSide(side, District.OldTown, from, j.S - gap);
                if (round) AddRound(j, side);
                from = j.S + gap;
            }
            BuildSide(side, District.OldTown, from, Route.Highway?.From ?? WalledFrom);
            BuildSide(side, District.Walled, WalledFrom, Length - 2);
        }
        PlanShops();
        foreach (var p in Plots) BuildFacade(p);
        for (int i = 0; i < Junctions.Count; i++) if (Junctions[i].Turn == Turn.None) BuildJunction(Junctions[i], i); else BuildTurn(Junctions[i], i);
        BuildTerminus();
        if (Route.Highway is { } way) BuildHighway(way);
        BuildStops();
        BuildLamps();
        BuildWires();
        BuildPedestrians();
        BuildClutter();
        BuildWorks();
        BuildSkyline();
        BuildBridges();
        MendCorners();
        BuildDetails();       // last, and with a layer of its own, so that nothing else moves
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
            // Tall and thin: two bays, sometimes a dozen floors and more.
            if (!walled && bays == 2 && r.Percent(45)) floors = r.Int(11, 17);
            if (floors == lastFloors) floors += floors > (walled ? 10 : 5) ? -1 : 1;
            int palette = r.Int(0, 6);
            if (palette == lastPalette) palette = (palette + 1) % 7;
            lastPalette = palette; lastFloors = floors;
            float low = Math.Min(Path.Beside(s, side).Pos.Y, Path.Beside(s + width, side).Pos.Y);
            // Walled floors never line up with the neighbours: height is offset per plot.
            float fh = walled ? 2.7f + r.Int(0, 4) * 0.1f : 3.2f;
            var plot = new Plot(index, d, side, s, width, bays, floors, low, fh, palette);
            Plots.Add(plot);
            s += width;
        }
    }

    /// <summary>Chance in a hundred that a building has a walk-in shop, and how far apart they keep.</summary>
    public const int ShopPercent = 14;
    /// <summary>Of a hundred stairways, how many can be seen up to the first landing. The others are a picture behind a gate.</summary>
    public const int StairPercent = 60;
    public const float ShopSpacing = 22, ShopMaxStep = .5f, ShopNearStop = 60;

    /// <summary>
    /// Scatter a few shops with real interiors. Every street has at least one of each kind, and each stop after the
    /// terminus has one within a short walk, so there is always somewhere to go once getting off is possible.
    /// </summary>
    private void PlanShops()
    {
        ShopKind[] kinds = [ShopKind.Convenience, ShopKind.Ramen, ShopKind.Izakaya];
        foreach (var p in Plots)
        {
            var r = Rand.For(Seed, Layer.Shop, p.Index);
            bool wanted = r.Percent(ShopPercent);
            var kind = r.Pick(kinds);
            if (wanted) TryShop(p, kind, ShopSpacing);
        }
        for (int i = 1; i < Stops.Count; i++)
        {
            float at = Stops[i].S;
            if (at == Route.Highway?.Interchange) continue;
            if (Shops.Any(x => Math.Abs(x.S - at) < ShopNearStop)) continue;
            var kind = kinds.OrderBy(k => Shops.Count(x => x.Kind == k)).First();
            _ = Plots.Where(p => Math.Abs(p.Mid - at) < ShopNearStop - 6).OrderBy(p => Math.Abs(p.Mid - at)).Any(p => TryShop(p, kind, 8));
        }
        foreach (var kind in kinds.Where(k => Shops.All(x => x.Kind != k)))
        {
            int start = Rand.For(Seed, Layer.Shop, 5000 + (int)kind).Int(0, Plots.Count - 1);
            _ = Enumerable.Range(0, Plots.Count).Any(i => TryShop(Plots[(start + i) % Plots.Count], kind, 8));
        }
        // Now and then a baker has taken over from a cook, as long as there is another cook of that kind.
        for (int i = 0; i < Shops.Count; i++)
            if (Shops[i] is { Bays: 1 } x && Shops.Count(y => y.Kind == x.Kind) > 1 && Rand.For(Seed, Layer.Shop, 7000 + x.Plot).Percent(45)) Shops[i] = x with { Kind = ShopKind.Bakery };
    }

    private bool TryShop(Plot p, ShopKind kind, float spacing)
    {
        // Corner buildings have windows on their flank where the room would be, and the last blocks are never reached.
        bool corner = Math.Abs(p.S0 - SeafrontTo) < .1f || Route.Highway is { } w && (p.S0 + p.Width > w.From - .1f && p.S0 < w.From || Math.Abs(p.S0 - w.To) < .1f) || Junctions.Any(j => j.Opens(p.Side) && (Math.Abs(p.S0 - j.S - j.Gap) < .1f || Math.Abs(p.S0 + p.Width - j.S + j.Gap) < .1f));
        if (corner || p.Round || Route.Bends(p.Mid, 6) || p.S0 > Stops[^1].S + 45 || p.Side < 0 && Stops.Any(b => b.Shelter && p.S0 < b.Pole + 1 && p.S0 + p.Width > b.S - 3)) return false;
        int bays = Shop.BaysOf(kind);
        (int Bay, float Step)? best = null;
        foreach (int bay in (int[])[0, p.Bays - bays])
        {
            float a = p.S0 + bay * BayWidth, b = a + bays * BayWidth;
            // The floor clears the highest pavement along its width; the sill hides the rest.
            float step = Math.Max(Path.At(a).Pos.Y, Path.At(b).Pos.Y) + KerbHeight + .02f - p.BaseY;
            if (step <= ShopMaxStep && (best is not { } q || step < q.Step)) best = (bay, step);
        }
        if (best is not { } pick) return false;
        float s = p.S0 + (pick.Bay + bays / 2f) * BayWidth;
        if (Shops.Any(x => Math.Abs(x.S - s) < (x.Side == p.Side ? spacing : spacing / 2))) return false;
        var f = Path.At(p.Mid);
        Shops.Add(new(kind, p.Index, p.Side, pick.Bay, s, f.At(FacadeX(p.District) * p.Side, 0, s - p.Mid) with { Y = p.BaseY + pick.Step }, f.Right * -p.Side));
        return true;
    }

    private bool ShopTouches(Plot p, float s) => Shops.Any(x => x.Side == p.Side && x.Plot != p.Index && Plots[x.Plot] is var q && (Math.Abs(q.S0 - s) < .05f || Math.Abs(q.S0 + q.Width - s) < .05f));

    private bool ByShop(float s, int side, float margin) => Shops.Any(x => x.Side == side && Math.Abs(x.S - s) < x.Bays * BayWidth / 2 + margin);

    private static readonly string[] OldFloors = ["tl_floor_a", "tl_floor_b", "tl_floor_c"];
    private static readonly string[] WalledFloors = ["wl_floor_a", "wl_floor_b", "wl_floor_c", "wl_floor_a"];

    private void BuildFacade(Plot p)
    {
        if (p.Round) { BuildRound(p); return; }
        var f = Path.Beside(p.Mid, p.Side);
        var facing = f.Right * -p.Side;
        var mid = f.At(FacadeX(p.District) * p.Side, 0) with { Y = p.BaseY };
        var r = Rand.For(Seed, Layer.Facade, p.Index);
        int before = Modules.Count;
        _facades[p.Index] = Front(mid, facing, p.Bays, p.Floors, p.FloorHeight, p.Palette, p.District, FlankDepth, ref r, f.Forward, (bay, lit, rr) => Fascia(p, bay, lit, ref rr), Shops.FirstOrDefault(x => x.Plot == p.Index && x.Facing != default));
        // Some of the ways up to the flats are open, where the pavement is level with the floor and the street straight.
        for (int i = before; i < Modules.Count; i++)
            if (Modules[i] is { Module: "tl_ground_stair" } m && m.Seed % 100 < StairPercent && !Route.Bends(p.Mid, 6) && Path.At(p.Mid + Vector3.Dot(m.Pos - mid, f.Forward)).Pos.Y - p.BaseY is > -.04f and < .16f) Modules[i] = m with { Module = Stairway.Module };
        Vector3 half = f.Forward * (p.Width / 2);
        // The street bends a little, so a neighbour's party wall can lean into a shop's room.
        bool walled = p.District == District.Walled;
        Masses.Add(new(mid - half, mid + half, -facing, p.BaseY, walled ? p.Top : p.BaseY + GroundHeight, FlankDepth, p.Palette, ShopTouches(p, p.S0), ShopTouches(p, p.S0 + p.Width)));
        Blades(p);
        // Corner buildings turn the corner with real windows, at the same floor heights.
        foreach (int end in (int[])[-1, 1])
        {
            float s = end < 0 ? p.S0 : p.S0 + p.Width;
            if (Math.Abs(s - (Route.Highway?.To ?? -1)) > .1f && (p.District != District.OldTown || !(Math.Abs(s - SeafrontTo) < .1f || Math.Abs(s - (Route.Highway?.From ?? -1)) < .1f || Junctions.Any(j => j.Opens(p.Side) && Math.Abs(Math.Abs(s - j.S) - j.Gap) < .1f)))) continue;
            var c = mid + half * end + f.Right * (p.Side * FlankDepth / 2);
            var rr = Rand.For(Seed, Layer.Junction, p.Index, end);
            Front(c, f.Forward * end, (int)(FlankDepth / BayWidth), p.Floors, p.FloorHeight, p.Palette, District.OldTown, 0, ref rr, default, SideFascia(c, f.Forward * end), flank: true);
        }
    }

    /// <summary>Hangs a sign over a shop. Returns the cell of its design, or -1 for none.</summary>
    private delegate int ShopSign(int bay, bool lit, Rand r);

    /// <summary>One building face: ground floor, storeys and roof line. mid is the middle of its base.</summary>
    /// <param name="depth">How deep the building is behind this face; 0 if another face already gives it a body.</param>
    private Facade? Front(Vector3 mid, Vector3 facing, int bays, int floors, float floorHeight, int palette, District d, float depth, ref Rand r, Vector3 order, ShopSign sign, Shop interior = default, bool flank = false)
    {
        bool walled = d == District.Walled;
        // Bays are counted along the street where there is one, so fascias line up with their shops.
        var along = order == default ? Vector3.Cross(Vector3.UnitY, facing) : order;
        Vector3 At(int bay, float y) => mid + along * ((bay - (bays - 1) / 2f) * BayWidth) + Vector3.UnitY * y;
        int stairBay = r.Int(0, bays - 1);
        // Tenants still need a way upstairs beside a shop.
        if (interior.Facing != default) stairBay = interior.Bay > 0 ? 0 : bays - 1;
        for (int b = 0; b < bays; b++)
        {
            bool shop = r.Percent(walled ? 38 : 62);
            string ground = b == stairBay && bays > 2 && !walled ? "tl_ground_stair"
                : walled ? shop ? "wl_ground_b" : "wl_ground_a"
                : shop ? "tl_ground_shop" : "tl_ground_shutter";
            int seed = r.Int(0, 9999);
            var name = new Rand(r.Next());
            if (interior.Facing != default && b >= interior.Bay && b < interior.Bay + interior.Bays)
            {
                if (b == interior.Bay) Modules.Add(new(interior.Module, interior.Floor, facing, Vector3.One, palette, 100, seed));
                if (b == interior.Bay && interior.Kind == ShopKind.Convenience)
                    foreach (int side in (int[])[-1, 1])
                    {
                        var across = Vector3.Cross(Vector3.UnitY, facing);
                        var leaf = new Placement("shop_conv_door", interior.Floor + across * (AutoDoor.Middle + side * AutoDoor.Half / 2), facing, Vector3.One, palette, 100, seed);
                        if (interior.Plot < 0) Doors.Add((leaf, across * (side * AutoDoor.Slide))); else Modules.Add(leaf);
                    }
                continue;
            }
            int cell = ground != "tl_ground_stair" ? sign(b, ground is "tl_ground_shop" or "wl_ground_b", name) : -1;
            Modules.Add(new(ground, At(b, 0), facing, Vector3.One, palette, 100, seed) { Goods = cell + 1 });
        }
        float baseY = GroundHeight;
        void Body(int b0, int b1, float from, float to, float dist, float deep, bool hollow = false)
        {
            Vector3 a = mid + along * ((b0 - bays / 2f) * BayWidth) + facing * dist, b = mid + along * ((b1 - bays / 2f) * BayWidth) + facing * dist;
            Masses.Add(new(a, b, -facing, mid.Y + from, mid.Y + to, deep, palette) { Raised = true, Hollow = hollow });
        }
        if (walled)
        {
            // Everybody built as far out as they dared, or never got round to it.
            for (int k = 0; k < floors; k++)
                for (int b = 0; b < bays; b++)
                {
                    string m = r.Pick(WalledFloors);
                    int n = r.Int(0, 99);
                    float y = baseY + k * floorHeight, dist = n < 38 ? 0 : n < 62 ? r.Int(1, 3) * .1f : n < 86 ? r.Int(4, 6) * .1f : -r.Int(5, 9) * .1f;
                    if (m == "wl_floor_b") dist = Math.Clamp(dist, -.6f, .3f);
                    Modules.Add(new(m, At(b, y) + facing * dist, facing, new Vector3(1, floorHeight / 3.2f, 1), palette, 46, r.Int(0, 9999)));
                    if (dist > 0) Body(b, b + 1, y, y + floorHeight, dist, dist);
                    if (dist < 0) Body(b, b + 1, y, y + floorHeight, 0, -dist, true);
                }
            for (int b = 0; b < bays; b++) Modules.Add(new("wl_roof", At(b, baseY + floors * floorHeight), facing, Vector3.One, palette, 0, r.Int(0, 9999)));
            return null;
        }
        var design = Facade.Of(ref r, bays, floors, flank);
        var tall = new Vector3(1, floorHeight / 3.2f, 1);
        for (int k = 0; k < floors; k++)
            for (int b = 0; b < bays; b++)
            {
                // Here and there somebody has rebuilt their flat.
                string m = design.Module(k, b);
                if (m is "tl_floor_a" or "tl_floor_b" or "tl_floor_c" && b != design.Escape && r.Percent(14)) m = r.Pick(OldFloors);
                Modules.Add(new(m, At(b, baseY + k * floorHeight) + facing * design.OutAt(k, b), facing, tall, palette, 38, r.Int(0, 9999)));
                if (b == design.Escape && k > 0 && k < Math.Min(design.StepFrom, floors - 1)) Modules.Add(new("tl_escape", At(b, baseY + k * floorHeight), facing, tall, palette, 0, 0));
            }
        for (int from = 0; from < floors && depth > 0; from = design.StepFrom)
        {
            int to = from < design.StepFrom ? design.StepFrom : floors;
            for (int b0 = 0, b1; b0 < bays; b0 = b1)
            {
                float dist = design.OutAt(from, b0);
                for (b1 = b0 + 1; b1 < bays && design.OutAt(from, b1) == dist;) b1++;
                Body(b0, b1, baseY + from * floorHeight, baseY + to * floorHeight, dist, depth + dist);
            }
            if (to == floors) break;
        }
        // On the flank of a corner building only what stands out needs a body.
        for (int b = 0; b < bays && depth == 0; b++) if (design.Out[b] > 0) Body(b, b + 1, baseY, baseY + floors * floorHeight, design.Out[b], design.Out[b]);
        string crown = flank ? "tl_roof" : r.Int(0, 99) switch { < 40 => "tl_roof", < 72 => "tl_roof_hut", _ => "tl_roof_tank" };
        int crowned = r.Int(0, bays - 1);
        for (int b = 0; b < bays; b++)
        {
            Modules.Add(new(b == crowned ? crown : "tl_roof", At(b, baseY + floors * floorHeight) + facing * design.OutAt(floors - 1, b), facing, Vector3.One, palette, 38, r.Int(0, 9999)));
            if (design.StepFrom < floors) Modules.Add(new("tl_terrace", At(b, baseY + design.StepFrom * floorHeight) + facing * design.Out[b], facing, Vector3.One, palette, 0, r.Int(0, 9999)));
            if (design.Canopy) Modules.Add(new("tl_canopy", At(b, 0), facing, Vector3.One, palette, 0, 0));
        }
        return design;
    }

    private readonly Dictionary<int, Facade?> _facades = [];

    /// <summary>How far the building stands out over the pavement at s, so that signs hang clear of it.</summary>
    private float Reach(Plot p, float s)
    {
        if (p.District == District.Walled) return .55f;
        if (p.Round || _facades.GetValueOrDefault(p.Index) is not { } d) return .45f;
        float bay = (s - p.S0) / BayWidth, half = .75f / BayWidth;
        return Math.Max(d.Reach(Math.Clamp((int)(bay - half), 0, p.Bays - 1)), d.Reach(Math.Clamp((int)(bay + half), 0, p.Bays - 1)));
    }

    /// <summary>Shop signs on faces that are not on the main street.</summary>
    private ShopSign SideFascia(Vector3 mid, Vector3 facing, int bays = (int)(FlankDepth / BayWidth)) => (bay, lit, r) =>
    {
        if (!lit && !r.Percent(20)) return -1;
        var across = Vector3.Cross(Vector3.UnitY, facing);
        var c = mid + across * ((bay - (bays - 1) / 2f) * BayWidth) + facing * .42f + Vector3.UnitY * 3.18f;
        // S is only used to look up nearby lights; X marks it as off the main street.
        float s = NearestS(c);
        int cell = PickCell(false, s + bay * 7 + c.X * 3, ref r);
        Signs.Add(new(SignKind.Fascia, false, cell, 0, s, 99, 3.18f, 2.8f, .7f, c, facing, across, false));
        return cell;
    };

    private float NearestS(Vector3 p)
    {
        float best = 0, bd = float.MaxValue;
        for (int s = 0; s <= Length; s += 2)
        {
            var c = Path.At(s).Pos;
            float d = (c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z);
            if (d < bd) (bd, best) = (d, s);
        }
        return best;
    }

    /// <summary>A run of plain tenements away from the main street. from is the left end seen from outside the wall.</summary>
    private void Row(Vector3 from, Vector3 along, Vector3 facing, int bays, int key, int minFloors, int maxFloors, bool signs = false)
    {
        for (int done = 0, i = 0; done < bays; i++)
        {
            var r = Rand.For(Seed, Layer.Junction, key, i);
            int left = bays - done, n = left <= 3 ? left : r.Int(2, 4);
            if (left - n == 1) n--;
            int floors = r.Int(minFloors, maxFloors), palette = r.Int(0, 6);
            if (n == 2 && r.Percent(55)) floors = r.Int(12, 20);
            var mid = from + along * ((done + n / 2f) * BayWidth);
            Front(mid, facing, n, floors, 3.2f, palette, District.OldTown, 9, ref r, default, signs ? SideFascia(mid, facing, n) : NoSign);
            if (r.Percent(55)) SideBlade(mid, along, facing, ref r);
            Vector3 half = along * (n * BayWidth / 2);
            Masses.Add(new(mid - half, mid + half, -facing, from.Y, from.Y + GroundHeight, 9, palette));
            done += n;
        }
    }

    private static int NoSign(int bay, bool lit, Rand r) => -1;

    private void SideBlade(Vector3 mid, Vector3 along, Vector3 facing, ref Rand r)
    {
        const float W = 1.1f, H = W * 4;
        var c = mid + facing * (.35f + W / 2) + Vector3.UnitY * (3.9f + r.Int(0, 20) * .1f + H / 2);
        float s = NearestS(c);
        Signs.Add(new(SignKind.Blade, true, PickCell(true, s + r.Int(0, 40), ref r), 0, s, 99, c.Y - mid.Y, W, H, c, -along, Vector3.Cross(Vector3.UnitY, -along), r.Percent(12)));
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

    private int Fascia(Plot p, int bay, bool lit, ref Rand r)
    {
        if (!lit && !r.Percent(35)) return -1;
        float s = p.S0 + (bay + 0.5f) * BayWidth;
        var f = Path.Beside(p.Mid, p.Side);
        float x = (FacadeX(p.District) - 0.42f) * p.Side;
        var c = f.At(x, 0, s - p.Mid) with { Y = p.BaseY + 3.18f };
        int cell = PickCell(false, s, ref r);
        Signs.Add(new(SignKind.Fascia, false, cell, p.Side, s, x, c.Y - Path.At(s).Pos.Y, 2.8f, 0.7f,
            c, f.Right * -p.Side, f.Forward * -p.Side, false));
        return cell;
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
            float road = Path.Beside(s, p.Side).Pos.Y;
            bool vertical = walled || r.Percent(60);
            bool overhead = !walled && r.Percent(50);
            float w, h, y, gap = Reach(p, s) + .15f;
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
            // One that ends up over the road has to clear the traffic.
            if (facade - gap - w < RoadHalf(s) + .05f) y = Math.Max(y, SignClearance + .4f + h / 2);
            float x = (facade - gap - w / 2) * p.Side;
            if (Signs.Any(q => q.Kind != SignKind.Fascia && q.Side == p.Side && Math.Abs(q.S - s) < 1.6f
                    && Math.Abs(q.Y - y) < (q.H + h) / 2 + 0.2f)) continue;
            var f = Path.Beside(s, p.Side);
            Signs.Add(new(overhead ? SignKind.Overhead : SignKind.Blade, vertical, PickCell(vertical, s, ref r), p.Side, s, x, y,
                w, h, f.At(x, 0) with { Y = road + y }, -f.Forward, f.Right, r.Percent(9)));
        }
    }

    public const float SideStreetTo = 4.75f + FlankDepth + 45;

    /// <summary>
    /// A side street uses the main street's own coordinates turned sideways: the path is straight and level here,
    /// so x runs along the side street and s across it.
    /// </summary>
    private void BuildJunction(Junction j, int index)
    {
        var f = Path.At(j.S);
        foreach (int side in (int[])[-1, 1])
        {
            if (!j.Opens(side)) continue;
            Vector3 outward = f.Right * side;
            float x0 = FacadeX(District.OldTown) + FlankDepth;
            foreach (int end in (int[])[-1, 1])
            {
                float s = j.S + end * Junction.Half;
                var from = f.At(x0 * side, 0, end * Junction.Half) with { Y = Path.At(s).Pos.Y - .2f };
                Row(from, outward, f.Forward * -end, 15, (int)j.S * 10 + side * 2 + end, 4, 8);
            }
            // The side street turns out of sight here.
            var close = f.At(SideStreetTo * side, 0, -Junction.Half) with { Y = f.Pos.Y - .3f };
            Row(close, f.Forward, -outward, 4, (int)j.S * 10 + side * 2 + 5, 6, 9);
            float cornerX = (FacadeX(District.OldTown) + .5f) * side;
            Modules.Add(new("street_plate", f.At(cornerX + .9f * side, KerbHeight, Junction.Half - .75f), -f.Forward, Vector3.One, 0, 0, index));
            // Lamps light the side street and give it depth in the fog. Under a flyover they hang from its underside.
            if (!j.Flyover) for (int i = 0; i < 3; i++)
            {
                int end = i % 2 == 0 ? 1 : -1;
                float x = (x0 - 4 + i * 17) * side, k = (Junction.RoadHalf + .35f) * end;
                Modules.Add(new("lamp", f.At(x, KerbHeight, k), f.Forward * -end, Vector3.One, 0, 100, i));
                Lamps.Add(new(0, j.S, 99, 6.9f, f.At(x, 6.9f, k - 1.3f * end), true));
            }
        }
        if (j.Flyover) foreach (float x in FlyoverLamps) Lamps.Add(new(0, j.S, 99, FlyoverLow - .1f, f.At(x, FlyoverLow - .1f), true) { Power = .6f });
        if (!j.Signals) { Paint(Mark.Solid, j.S, j.Right ? 2.25f : -2.25f, .12f, 2 * Junction.RoadHalf, false); return; }

        Paint(Mark.Box, j.S, 0, 4.5f, 2 * Junction.RoadHalf, true);
        PaintCrossings(j);
        // Crossings over the side arms, bars running with that traffic.
        foreach (int side in (int[])[-1, 1])
        {
            float x = (2.25f + 2.7f + .8f) * side;
            for (int i = 0; i < 8; i++) Markings.Add(new(Mark.Solid, j.S + (i - 3.5f) * .85f, x, Junction.CrossingWidth - .5f, .25f, true));
            Markings.Add(new(Mark.Solid, j.S - Junction.RoadHalf / 2 * side, x + 2.6f * side, .3f, Junction.RoadHalf, false));
            for (float d = 12; d < 58; d += 6) Markings.Add(new(Mark.Solid, j.S, d * side, 2.5f, .1f, false));
        }
        PaintLook(j);

        float kerb = RoadHalf(j.S) + .45f, k0 = KerbHeight;
        foreach (int side in (int[])[-1, 1])
        {
            var a = Path.At(j.StopLine + .9f); var b = Path.At(j.FarCrossing + Junction.CrossingWidth + .6f);
            Modules.Add(new("signal_main", a.At(kerb * side, k0), -a.Forward, Vector3.One, 0, 0, 0));
            if (side > 0) Modules.Add(new("signal_main", b.At(kerb * side, k0), -b.Forward, Vector3.One, 0, 0, 1));
            foreach (float s in (float[])[j.NearCrossing + Junction.CrossingWidth + .2f, j.FarCrossing - .2f])
            {
                var p = Path.At(s);
                Modules.Add(new("signal_ped", p.At((kerb + .3f) * side, k0), p.Right * -side, Vector3.One, 0, 0, 0));
            }
            Modules.Add(new("signal_side", f.At((2.25f + 4.6f) * side, k0, -(Junction.RoadHalf + .45f) * side), f.Right * side, Vector3.One, 0, 0, 0));
            // Guard rails keep people to the crossings.
            foreach (float s in (float[])[j.StopLine - 1.2f, j.StopLine - 3.2f, j.FarCrossing + Junction.CrossingWidth + 2.2f, j.FarCrossing + Junction.CrossingWidth + 4.2f])
                if (!(side < 0 && s > j.S + 20)) { var p = Path.At(s); Modules.Add(new("kerb_rail", p.At((RoadHalf(s) + .22f) * side, k0), p.Right * -side, Vector3.One, 0, 0, 0)); }
        }
    }

    /// <summary>Stop line and the two crossings over the way of the bus.</summary>
    private void PaintCrossings(Junction j)
    {
        Paint(Mark.Solid, j.StopLine, 0, 4.1f, .3f, false);
        foreach (float c in (float[])[j.NearCrossing, j.FarCrossing])
        {
            float mid = c + Junction.CrossingWidth / 2;
            for (int i = 0; i < 4; i++) Paint(Mark.Solid, mid, (i - 1.5f) * .85f, .25f, Junction.CrossingWidth - .5f, true);
            for (int i = 0; i < 7; i++)
                foreach (float e in (float[])[c, c + Junction.CrossingWidth]) Paint(Mark.Solid, e, (i - 3) * .66f, .1f, .1f, false);
        }
    }

    private void PaintLook(Junction j)
    {
        // Reading direction follows the pedestrian: traffic is one-way, coming from behind the bus.
        Paint(Mark.LookRight, j.NearCrossing + 1.4f, -1.82f, .75f, 1.5f, false);
        Paint(Mark.LookLeft, j.NearCrossing + 1.4f, 1.82f, .75f, 1.5f, false);
    }

    /// <summary>The lights of a turn. There is one more for the bus on the far side, straight ahead, because that is where a driver looks.</summary>
    private void TurnSignals(Junction j, Vector3 ahead, Vector3 facing)
    {
        PaintCrossings(j);
        PaintLook(j);
        float kerb = RoadHalf(j.S) + .45f;
        var a = Path.At(j.StopLine + .9f);
        Modules.Add(new("signal_main", ahead, facing, Vector3.One, 0, 0, 1));
        foreach (int side in (int[])[-1, 1])
        {
            Modules.Add(new("signal_main", a.At(kerb * side, KerbHeight), -a.Forward, Vector3.One, 0, 0, 0));
            foreach (float s in (float[])[j.NearCrossing + Junction.CrossingWidth + .2f, j.FarCrossing - .2f])
            {
                var p = Path.At(s);
                Modules.Add(new("signal_ped", p.At((kerb + .3f) * side, KerbHeight), p.Right * -side, Vector3.One, 0, 0, 0));
            }
            foreach (float s in (float[])[j.StopLine - 1.2f, j.StopLine - 3.2f, j.FarCrossing + Junction.CrossingWidth + 2.2f, j.FarCrossing + Junction.CrossingWidth + 4.2f])
            {
                var p = Path.At(s);
                Modules.Add(new("kerb_rail", p.At((RoadHalf(s) + .22f) * side, KerbHeight), p.Right * -side, Vector3.One, 0, 0, 0));
            }
        }
    }

    /// <summary>The corner building on the inside of a turn, its front bent round like many of the old ones.</summary>
    private void AddRound(Junction j, int side)
    {
        var r = Rand.For(Seed, Layer.Plot, (int)j.S, side * 7);
        Plots.Add(new(Plots.Count, District.OldTown, side, j.S - Junction.ArcHalf, 2 * Junction.ArcHalf, Plot.RoundBays, r.Int(5, 8), Path.At(j.S).Pos.Y, 3.2f, r.Int(0, 6), true));
    }

    private void BuildRound(Plot p)
    {
        var r = Rand.For(Seed, Layer.Facade, p.Index);
        float radius = Junction.ArcRadius - FacadeX(p.District), half = MathF.PI / 4 / p.Bays, flat = radius * MathF.Cos(half), wide = 2 * radius * MathF.Sin(half);
        string column = r.Pick(OldFloors);
        int stair = r.Int(1, p.Bays - 2);
        bool bands = r.Percent(65);
        for (int b = 0; b < p.Bays; b++)
        {
            float s = p.S0 + (b + .5f) * p.Width / p.Bays;
            var f = Path.At(s);
            Vector3 facing = f.Right * -p.Side, at = f.At((Junction.ArcRadius - flat) * p.Side, 0) with { Y = p.BaseY }, scale = new(wide / BayWidth, 1, 1);
            bool shop = r.Percent(75);
            string ground = b == stair ? "tl_ground_stair" : shop ? "tl_ground_shop" : "tl_ground_shutter";
            int seed = r.Int(0, 9999), cell = -1;
            var name = new Rand(r.Next());
            if (b != stair && (shop || name.Percent(35)))
            {
                var c = at + facing * .42f + Vector3.UnitY * 3.18f;
                Signs.Add(new(SignKind.Fascia, false, cell = PickCell(false, s, ref name), p.Side, s, (FacadeX(p.District) - .42f) * p.Side, 3.18f, 2.8f * scale.X, .7f, c, facing, Vector3.Cross(Vector3.UnitY, facing), false));
            }
            Modules.Add(new(ground, at, facing, scale, p.Palette, 100, seed) { Goods = cell + 1 });
            for (int k = 0; k < p.Floors; k++)
                Modules.Add(new(bands ? "tl_floor_e" : r.Percent(88) ? column : r.Pick(OldFloors), at + Vector3.UnitY * (GroundHeight + k * p.FloorHeight), facing, scale, p.Palette, 38, r.Int(0, 9999)));
            Modules.Add(new("tl_roof", at + Vector3.UnitY * (GroundHeight + p.Floors * p.FloorHeight), facing, scale, p.Palette, 0, r.Int(0, 9999)));
            var across = Vector3.Cross(Vector3.UnitY, facing) * (wide / 2);
            Masses.Add(new(at - across, at + across, -facing, p.BaseY, p.Top, flat - 1, p.Palette, true, true));
        }
        Blades(p);
    }

    /// <summary>
    /// A crossroads where the bus leaves the street it came by. Looking the way it comes in: one street goes on, one leads
    /// off to the other side, and between those two stands a corner block.
    /// </summary>
    private void BuildTurn(Junction j, int index)
    {
        var c = Path.Crossing(j);
        const float H = Junction.TurnArmHalf, Past = 4.75f + FlankDepth;
        Vector3 on = c.Forward, to = c.Right * j.Way, off = -to;
        int key = (int)j.S * 10;
        Vector3 At(float a, float b, float y = 0) => c.Pos + to * a + on * b + Vector3.UnitY * y;

        void Arm(Vector3 outward, Vector3 beside, int k)
        {
            // beside points to the main street's side of this arm, where a corner building already shows its flank.
            Row(c.Pos + outward * Past + beside * H - Vector3.UnitY * .2f, outward, -beside, 15, key + k, 4, 8);
            Row(c.Pos + outward * (H + FlankDepth) - beside * H - Vector3.UnitY * .2f, outward, beside, 14, key + k + 1, 4, 8);
            Row(c.Pos + outward * (H + FlankDepth + 42) - Vector3.Cross(Vector3.UnitY, outward) * 7.5f - Vector3.UnitY * .3f, Vector3.Cross(Vector3.UnitY, outward), -outward, 5, key + k + 2, 6, 9);
            for (int i = 0; i < 3; i++)
            {
                var e = beside * (i % 2 == 0 ? 1 : -1);
                var at = c.Pos + outward * (14 + i * 17) + e * (Junction.RoadHalf + .35f);
                Modules.Add(new("lamp", at + Vector3.UnitY * KerbHeight, -e, Vector3.One, 0, 100, i));
                Lamps.Add(new(0, j.S, 99, 6.9f, at - e * 1.3f + Vector3.UnitY * 6.9f, true));
            }
            var frame = new Frame(c.Pos, beside, outward, 0);
            for (int i = 0; i < 8; i++) Markings.Add(new(Mark.Solid, (i - 3.5f) * .85f, H + 1.8f, Junction.CrossingWidth - .5f, .25f, true) { On = frame });
            // Traffic keeps left; what comes out of here waits at this line.
            var left = Vector3.Cross(Vector3.UnitY, -outward);
            float lane = Vector3.Dot(left, beside) * Junction.RoadHalf / 2;
            Markings.Add(new(Mark.Solid, lane, H + 4.3f, .3f, Junction.RoadHalf, false) { On = frame });
            for (float d = H + 6; d < 58; d += 6) Markings.Add(new(Mark.Solid, 0, d, 2.5f, .1f, false) { On = frame });
            Modules.Add(new("signal_side", c.Pos + outward * (H + 3.6f) + left * (Junction.RoadHalf + .45f) + Vector3.UnitY * KerbHeight, outward, Vector3.One, 0, 0, 0));
        }
        Arm(off, -on, 11);
        Arm(on, to, 15);

        var r = Rand.For(Seed, Layer.Junction, key, 19);
        int floors = r.Int(5, 9), palette = r.Int(0, 6);
        var corner = At(-H, H, -.2f);
        int bays = (int)(FlankDepth / BayWidth);
        foreach (var (mid, facing) in ((Vector3, Vector3)[])[(corner + off * (FlankDepth / 2), -on), (corner + on * (FlankDepth / 2), to)])
            Front(mid, facing, bays, floors, 3.2f, palette, District.OldTown, 0, ref r, default, SideFascia(mid, facing), flank: true);
        Masses.Add(new(corner, corner + off * FlankDepth, on, corner.Y, corner.Y + GroundHeight + floors * 3.2f, FlankDepth, palette));

        Modules.Add(new("street_plate", At(H + 1.2f, 4.0f, KerbHeight), -on, Vector3.One, 0, 0, index));
        var inner = Path.At(j.S);
        Modules.Add(new("lamp", inner.At((RoadHalf(j.S) + .4f) * j.Way, KerbHeight), inner.Right * -j.Way, Vector3.One, 0, 100, 0));
        Lamps.Add(new(j.Way, j.S, (RoadHalf(j.S) - .9f) * j.Way, 6.9f, inner.At((RoadHalf(j.S) - .9f) * j.Way, 6.9f), true));

        foreach (float d in (float[])[4.5f, 13]) Paint(j.Way < 0 ? Mark.TurnLeft : Mark.TurnRight, j.StopLine - d, 0, 1.5f, 4, false);
        TurnSignals(j, At(4.6f, 5.7f, KerbHeight), -on);
    }

    private void Paint(Mark kind, float s, float x, float w, float l, bool yellow) => Markings.Add(new(kind, s, x, w, l, yellow));

    private void BuildStops()
    {
        for (int i = 0; i < Stops.Count; i++)
        {
            if (i == 0) continue;                       // the terminus brings its own platforms and signs
            var b = Stops[i];
            float kerb = RoadHalf(b.S);
            var p = Path.At(b.Pole);
            Modules.Add(new("stop_pole", p.At(-(kerb + .30f), KerbHeight), p.Right, Vector3.One, 0, 0, i));
            Markings.Add(new(Mark.BusStop, b.S + 1.5f, -kerb / 2 + .1f, Math.Min(3, 2 * kerb - .6f), 8, false));
            if (b.Shelter)
            {
                var q = Path.At(b.S + BusStop.FrontDoor - 3.6f);
                Modules.Add(new("shelter", q.At(-(kerb + .45f), KerbHeight), q.Right, Vector3.One, 0, 0, (int)b.S % 16 + i * 5));      // the seed of a shelter is its advert, of sixteen
                Modules.Add(new("queue_rail", q.At(-(kerb + .62f), KerbHeight, 1.0f), q.Right, Vector3.One, 0, 0, 0));
            }
            for (int k = 0; k < (b.Shelter ? 4 : 2); k++)
            {
                var r = Rand.For(Seed, Layer.Prop, (int)b.S, k);
                var w = Path.At(b.S + BusStop.FrontDoor - .5f - k * 1.05f);
                Modules.Add(new(b.Shelter || r.Percent(40) ? "ped" : "ped_umbrella", w.At(-(kerb + .95f), KerbHeight),
                    Vector3.Normalize(w.Right + w.Forward * r.Range(-1.2f, .2f)), Vector3.One, Someone((int)b.S, k), 0, r.Int(0, 9999)));
            }
        }
    }

    /// <summary>Open-air pier terminus, see <see cref="Terminus"/>. This part of the path is flat and dead straight.</summary>
    private void BuildTerminus()
    {
        var o = Path.At(0);
        Vector3 P(float x, float y, float s) => o.At(x, y, s);
        void Stand(string what, float x, float s, Vector3 facing, int palette = 0, int seed = 0) => Modules.Add(new(what, P(x, Terminus.Raised(new(x, s)) ? KerbHeight : 0, s), facing, Vector3.One, palette, 100, seed));
        void Lit(float x, float s, Vector3 facing)
        {
            Stand("lamp", x, s, facing);
            Lamps.Add(new(0, Math.Max(s, 0), 99, 6.9f, P(x, 6.9f, s) + facing * 1.3f, true));
        }
        void Lay(Mark kind, float x, float s, float w, float l, Vector3? colour = null, float y = 0) => Markings.Add(new(kind, s, x, w, l, false, y) { On = o, Colour = colour });

        for (int lane = 0; lane < Terminus.Bays; lane++)
        {
            float kerb = Terminus.Kerb(lane), rear = Terminus.Rear(lane), stop = Terminus.Stop(lane), door = stop + BusStop.FrontDoor, x = Terminus.X(lane), cross = Terminus.Crossing(lane);
            // Roofs over the queue behind the front door; ahead of it the platform stays open for those who come and go.
            for (int i = 0; i < 5; i++) Stand("shelter", kerb - .6f, stop - 2 - i * 6, o.Right, 0, lane * 5 + i);
            for (float s = stop - .5f; s > stop - 27; s -= 3) foreach (float back in (float[])[.45f, 1.25f]) Stand("queue_rail", kerb - back, s, o.Right);
            for (int i = 0; i < 8; i++)
            {
                var r = Rand.For(Seed, Layer.Prop, 7000 + lane * 20 + i);
                if (r.Percent(lane is 0 or 4 ? 70 : 40)) Modules.Add(new("ped", P(kerb - .85f, KerbHeight, door - 3.4f - i * .95f), Vector3.Normalize(o.Right * r.Range(.1f, .8f) + o.Forward), Vector3.One, Someone(lane, i), 0, r.Int(0, 9999)));
            }
            Stand("bay_sign", kerb - Terminus.Platform + .55f, door + 7.3f, o.Forward, lane);
            // Railings keep people off the lane behind the platform, except at its crossing.
            if (lane < Terminus.Bays - 1)
                for (float s = stop - Terminus.Behind + 1; s < stop + Terminus.Ahead; s += 2)
                    if (Math.Abs(s - Terminus.Crossing(lane + 1)) > Terminus.CrossingHalf + 1) Stand("kerb_rail", rear + .10f, s, -o.Right);
            // The ground says which bay this is: its colour along the kerb, its letter in the lane and by the door.
            Lay(Mark.Solid, kerb - .22f, stop - 5, .16f, 50, Terminus.Colours[lane], KerbHeight);
            Lay(Mark.Letter + lane, kerb - .95f, door + 1.4f, 1.0f, 1.0f, Terminus.Colours[lane], KerbHeight);
            Lay(Mark.Letter + lane, x, stop - 26, 1.7f, 2.9f);
            Lay(Mark.Ahead, x, stop - 20.5f, .9f, 4);
            Lay(Mark.BusStop, x, stop - .5f, 2.9f, 11);
            // The crossing in front of the bus. Lane 0 has the promenade on its other side.
            float over = lane == 0 ? PromenadeFrom : Terminus.Kerb(lane - 1) - Terminus.Platform;
            for (float a = kerb + .45f; a < over - .3f; a += 1) Lay(Mark.Solid, a, cross, .5f, Terminus.CrossingHalf * 2);
            Lay(Mark.Solid, x, cross - Terminus.CrossingHalf - .75f, 2.9f, .2f);
            Markings.Add(new(Mark.LookRight, cross, kerb + .55f, .9f, 2.4f, false) { On = o });
        }

        // Coloured lines from the board to every bay, side by side; each one peels off at its own platform.
        for (int lane = 0; lane < Terminus.Bays; lane++)
        {
            var way = Terminus.Path(lane);
            float off = (lane - (Terminus.Bays - 1) / 2f) * .15f;
            for (int i = 1; i < way.Count; i++)
            {
                Vector2 a = way[i - 1] + new Vector2(off, -off), b = way[i] + new Vector2(off, -off), mid = (a + b) / 2;
                if (!Terminus.Raised(mid) || Vector2.Distance(a, b) < .1f) continue;      // the zebra shows the way over the road
                if (Math.Abs(a.X - b.X) < .02f) Lay(Mark.Solid, a.X, mid.Y, .09f, Math.Abs(a.Y - b.Y) + .09f, Terminus.Colours[lane], KerbHeight);
                else if (Math.Abs(a.Y - b.Y) < .02f) Lay(Mark.Solid, mid.X, a.Y, Math.Abs(a.X - b.X) + .09f, .09f, Terminus.Colours[lane], KerbHeight);
            }
        }

        // The forecourt: where to go, somebody to ask, and a railing along the way out.
        Stand("info_board", Terminus.Board.X, Terminus.Board.Y, o.Right);
        Stand("kiosk", TerminusLeft + 2.6f, 62, o.Right);
        // Roofs for the taxi queue along the front, and a place to sit in the middle.
        foreach (float x in (float[])[-26.2f, -11.6f]) Stand("shelter", x, Terminus.Front - .9f, o.Forward, 0, (int)-x);
        foreach (float x in (float[])[-1.5f, 1.5f]) Stand("queue_rail", -11.6f + x, Terminus.Front - 2.3f, o.Forward);
        foreach (float x in (float[])[-17.2f, -28.6f]) Stand("dt_taxi_stand", x, Terminus.Front - .45f, o.Forward);
        Stand("shelter", -23.6f, 75, -o.Forward, 0, 6);
        Stand("way_sign", -28.1f, 53.5f, o.Forward, 0, 1);
        Stand("way_sign", -17.5f, 88, o.Forward, 2, 3);
        Stand("way_sign", PromenadeFrom + 1.7f, Terminus.Crossing(0) + 2.6f, -o.Right, 4, 5);
        Stand("way_sign", Terminus.EntryX + 5.3f, TerminusBack + .45f, -o.Forward, 6, 7);
        for (float s = Terminus.To(Terminus.Bays - 1) + 1; s < Terminus.Front - .5f;)
        {
            // Panels of two metres along a curve.
            float x = Terminus.Forecourt(s), dx = Terminus.Forecourt(s + .5f) - Terminus.Forecourt(s - .5f), l = MathF.Sqrt(1 + dx * dx);
            var out_ = Vector3.Normalize(o.Right - o.Forward * dx);
            Modules.Add(new("kerb_rail", P(x, KerbHeight, s) - out_ * .25f, out_, Vector3.One, 0, 100, 0));
            s += 2 / l;
        }
        for (int i = 0; i < 7; i++)
        {
            var r = Rand.For(Seed, Layer.Prop, 7200 + i);
            float s = 56 + i * 5 + r.Int(0, 3);
            if (Math.Abs(s - 62) < 3 || Math.Abs(s - 75.5f) < 2.5f) continue;
            Modules.Add(new(r.Percent(60) ? "ped_umbrella" : "ped", P(r.Range(TerminusLeft + 3.2f, Terminus.Forecourt(s) - 1.4f), KerbHeight, s), Vector3.Normalize(o.Right * r.Range(-1, 1) + o.Forward * r.Range(-1, 1)), Vector3.One, Someone(7, i), 0, r.Int(0, 9999)));
        }

        // Tall lamps: along the promenade, on every other platform, round the forecourt and in the street behind.
        foreach (float s in (float[])[-20, 6, 32, 60, 84]) Lit(PromenadeFrom + .4f, s, -o.Right);
        foreach (int lane in (int[])[1, 3]) foreach (float s in (float[])[-30.6f, 18]) Lit(Terminus.Kerb(lane) - .35f, Terminus.Stop(lane) + s, o.Right);
        foreach (float s in (float[])[-34, -16.6f, 31, 52]) Lit(Terminus.Forecourt(s) - .55f, s, o.Right);
        foreach (float s in (float[])[70, 86]) Lit(TerminusLeft + 2.6f, s, o.Right);
        Lit(Terminus.EntryX + 4.2f, TerminusBack - 12, -o.Right);
        foreach (float x in (float[])[-20, 22, 38, 54]) Lit(x, SeafrontTo - 2.9f, -o.Forward);

        for (float s = TerminusBack + 1.5f; s < QuayS - 1; s += 3) Modules.Add(new("quay_rail", P(QuayX - .3f, KerbHeight, s), o.Right, Vector3.One, 0, 0, 0));
        for (float x = QuayX + 1.2f; x < 76; x += 3) Modules.Add(new("quay_rail", P(x, KerbHeight, QuayS + .3f), -o.Forward, Vector3.One, 0, 0, 0));
        for (int i = 0; i < 6; i++)
        {
            var r = Rand.For(Seed, Layer.Prop, 7100 + i);
            Modules.Add(new(r.Percent(50) ? "ped_umbrella" : "ped", P(r.Range(10.4f, 12), KerbHeight, 4 + i * 14 + r.Int(0, 8)),
                Vector3.Normalize(o.Right * r.Range(-.4f, 1) + o.Forward * r.Range(-1, 1)), Vector3.One, Someone(1, i), 0, r.Int(0, 9999)));
        }
        // Tenements across the waterfront road, beside the yard and behind it, where the way in opens between them.
        float x0 = FacadeX(District.OldTown) + FlankDepth, in0 = Terminus.EntryX - Terminus.EntryHalf, in1 = Terminus.EntryX + Terminus.EntryHalf;
        Row(P(x0, 0, SeafrontTo), o.Right, -o.Forward, 18, 9001, 5, 10);
        Row(P(-x0, 0, SeafrontTo), -o.Right, -o.Forward, 5, 9002, 5, 10);
        BuildLanes();
        Row(P(in0 - 6, 0, TerminusBack), o.Right, o.Forward, 2, 9004, 4, 8);
        Row(P(in1, 0, TerminusBack), o.Right, o.Forward, 8, 9005, 4, 8);
        Row(P(in0, 0, TerminusBack - 9), -o.Forward, o.Right, 10, 9006, 4, 8);
        Row(P(in1, 0, TerminusBack - 39), o.Forward, -o.Right, 10, 9007, 4, 8);

        // The road: in at the back, slowly along the lanes, out at the front.
        Lay(Mark.In, Terminus.EntryX, TerminusBack + 1, 2.6f, 4.6f);
        Lay(Mark.Ahead, Terminus.EntryX, TerminusBack - 4.5f, .9f, 4);
        Lay(Mark.Slow, Terminus.EntryX, TerminusBack - 11, 2.4f, 4.4f);
        Lay(Mark.Out, 0, 86.5f, 2.6f, 4.6f);
        Lay(Mark.Slow, Terminus.Way(2, 76), 76, 2.2f, 4);
        foreach (float d in (float[])[0, .45f]) for (int i = 0; i < 4; i++) Lay(Mark.Solid, -1.65f + i * 1.1f, Terminus.Front + d, .7f, .2f);
        Lay(Mark.Box, 0, 100.2f, 5.6f, 8.6f, new(.62f, .40f, .04f));
        for (int i = 0; i < 16; i++) if (Math.Abs((i - 5) * 5) > 3 && Math.Abs((i - 5) * 5 + 20) > 3) Lay(Mark.Solid, (i - 5) * 5, 100.2f, 2.5f, .1f);
        for (float s = Terminus.Front + .7f; s < SeafrontTo - 2.7f; s += 1) Lay(Mark.Solid, -20, s, 3, .5f);
        // Room for spare buses beside the promenade.
        float spare = (Terminus.Layover[0] + Terminus.Layover[1]) / 2;
        foreach (float s in (float[])[spare - 14, spare, spare + 14]) Lay(Mark.Solid, Terminus.LayoverX, s, 3, .12f);
        foreach (float x in (float[])[-1.5f, 1.5f]) Lay(Mark.Solid, Terminus.LayoverX + x, spare, .12f, 28);
    }

    private void BuildLamps()
    {
        for (int i = 0, s0 = SeafrontTo + 8; s0 < Length - 5; i++, s0 += 24)
        {
            int side = i % 2 == 0 ? -1 : 1, s = s0;
            if (Route.Highway is { } way && s0 > way.From - 9 && s0 < way.To + 4) continue;
            while (Opening(s, side, 3) || Reserved(s, side) || Works(s, side) || Route.Bridged(s, 1)) s += 3;
            bool walled = DistrictAt(s) == District.Walled;
            // Fewer lamps work inside the walled block.
            bool lit = (!walled || Rand.For(Seed, Layer.Lamp, i).Percent(65)) && !Route.Dark(s);
            float kerb = RoadHalf(s) + 0.35f;
            var f = Path.At(s);
            Modules.Add(new("lamp", f.At(kerb * side, KerbHeight), f.Right * -side, Vector3.One, 0, lit ? 100 : 0, i));
            float x = (kerb - 1.3f) * side;
            Lamps.Add(new(side, s, x, 6.9f, f.At(x, 6.9f), lit));
        }
    }

    private void BuildWires()
    {
        for (int s = SeafrontTo + 7; s < Length - 10; s += 5)
        {
            if (Opening(s, -1, 5) || Opening(s, 1, 5) || Route.Bends(s, 5) || Route.Bridged(s, 5)) continue;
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

    /// <summary>Who stands at place i of a group. Twelve neighbours in a row are twelve different people.</summary>
    private int Someone(int group, int i) => (Rand.For(Seed, Layer.Person, group).Int(0, Cast.Street.Length - 1) + i * 5) % Cast.Street.Length;

    private void BuildPedestrians()
    {
        for (int s = SeafrontTo + 4; s < Length - 20; s += 7)
        {
            var r = Rand.For(Seed, Layer.Prop, s);
            bool walled = DistrictAt(s) == District.Walled;
            if (!r.Percent(walled ? 22 : 50)) continue;
            int side = r.Percent(50) ? 1 : -1;
            if (Opening(s, side, 1) || Reserved(s, side) || ByShop(s, side, -.6f) || Works(s, side)) continue;
            float x = walled ? 2.75f : r.Range(3.1f, 3.9f);
            var f = Path.At(s);
            float turn = r.Percent(50) ? 1 : -1;
            Modules.Add(new(r.Percent(65) ? "ped_umbrella" : "ped", f.At(x * side, KerbHeight),
                Vector3.Normalize(f.Forward * turn + f.Right * r.Range(-0.4f, 0.4f)), Vector3.One, Someone(2, s / 7), 0, r.Int(0, 9999)));
        }
    }

    /// <summary>Clutter by the shopfronts: downloaded CC0 models, always close to the wall.</summary>
    private void BuildClutter()
    {
        string[] items = ["ph_plastic_crate_02", "ph_cardboard_box_01", "ph_trashbag", "ph_metal_trash_can", "ph_plastic_monobloc_chair_01", "ph_hand_truck", "ph_utility_box_02"];
        for (int s = SeafrontTo + 2; s < Length - 20; s += 5)
            foreach (int side in (int[])[-1, 1])
            {
                var r = Rand.For(Seed, Layer.Clutter, s, side);
                if (!r.Percent(DistrictAt(s) == District.Walled ? 60 : 42) || Opening(s, side, 1.5f) || Reserved(s, side) || ByShop(s, side, .8f) || Works(s, side)) continue;
                string item = r.Pick(items);
                var f = Path.At(s);
                float x = FacadeX(DistrictAt(s)) - .45f;
                int stack = item is "ph_plastic_crate_02" ? r.Int(2, 5) : item is "ph_cardboard_box_01" or "ph_trashbag" ? r.Int(1, 3) : 1;
                for (int k = 0; k < stack; k++)
                {
                    bool up = item == "ph_plastic_crate_02";
                    var turn = f.Right * -side + f.Forward * r.Range(-.35f, .35f);
                    Modules.Add(new(item, f.At(x * side, KerbHeight + (up ? k * .245f : 0), up ? 0 : k * .5f), Vector3.Normalize(turn), Vector3.One, 0, 0, r.Int(0, 9999)));
                }
            }
    }

    private bool Works(float s, int side) => side < 0 && Route.Happenings.Any(h => h.Kind == HappeningKind.Works && Math.Abs(s - h.S) < h.Half + 1.5f);

    /// <summary>A dug-up gutter behind barriers. The bus just fits past.</summary>
    private void BuildWorks()
    {
        foreach (var h in Route.Happenings.Where(h => h.Kind == HappeningKind.Works))
            for (int i = 0; i < 9; i++)
            {
                float s = h.S - Happening.WorksHalf + 1 + i * 1.75f;
                var f = Path.At(s);
                float x = -(RoadHalf(s) + .02f);
                Modules.Add(new("works_barrier", f.At(x, 0), f.Right, Vector3.One, 0, 0, i));
                if (i % 3 == 1) Modules.Add(new("works_heap", f.At(x - .72f, KerbHeight), f.Right, Vector3.One, 0, 0, i));
            }
    }

    private void BuildSkyline()
    {
        int towers = 90 * Length / 800;
        bool turns = Junctions.Any(j => j.Turn != Turn.None);
        var streets = turns ? Footprint.Of(Path, Route) : [];
        bool Clear(Vector3 p) => streets.All(q => (q.P.X - p.X) * (q.P.X - p.X) + (q.P.Z - p.Z) * (q.P.Z - p.Z) > 31 * 31);
        for (int i = 0; i < towers; i++)
        {
            var r = Rand.For(Seed, Layer.Skyline, i);
            float s = SeafrontTo + 30 + i * (Length - SeafrontTo - 30) / (float)towers;
            int side = i % 2 == 0 ? -1 : 1;
            // Keep clear of the side streets, which reach 60 m out.
            bool near = Junctions.Any(j => j.Opens(side) && Math.Abs(s - j.S) < 34);
            var at = Path.At(s).At(side * (near ? r.Int(84, 110) : r.Int(32, 95)), -6);
            if (Route.Highway?.InTunnel(s, 25) == true) continue;
            if (Route.Highway is { } way && s > way.From - 30 && s < way.To + 30) at = Path.At(s).At(side < 0 ? -r.Int(38, 90) : way.Wall(1, s) + r.Int(24, 75), -6 - way.Lift(s));
            if (turns)
            {
                // A route that turns can come past the back of its own street.
                for (int t = 0; t < 8 && !Clear(at); t++) at = Path.At(s).At((t % 2 == 0 ? side : -side) * r.Int(32, 95), -6);
                if (!Clear(at)) continue;
            }
            Towers.Add(new(at, r.Int(14, 24), r.Int(14, 24), r.Int(38, 105), r.Int(0, 9999)));
        }
        // The far shore, and the city behind the bus yard.
        var o = Path.At(0);
        for (int i = 0; i < 44; i++)
        {
            var r = Rand.For(Seed, Layer.Skyline, 2000 + i);
            Towers.Add(new(o.At(r.Int(270, 330), -3, -190 + i * 11), r.Int(12, 22), r.Int(8, 11), r.Int(30, 150), r.Int(0, 9999), r.Percent(45) ? r.Int(1, 4) : 0));
        }
        for (int i = 0; i < 12; i++)
        {
            var r = Rand.For(Seed, Layer.Skyline, 3000 + i);
            Towers.Add(new(o.At(TerminusLeft - r.Int(54, 80), -3, -40 + i * 13), r.Int(14, 20), r.Int(11, 13), r.Int(45, 110), r.Int(0, 9999)));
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
        foreach (var x in Shops) { Add((int)x.Kind); Add(x.Plot); AddF(x.S); }
        foreach (var a in Alleys) { Add(a.Side); AddF(a.S); AddF(a.Depth); }
        foreach (var m in Masses) { Add(m.Palette); AddF(m.Top - m.Bottom); }
        Add((int)SignalOffset); Add(Markings.Count);
        Add(Lamps.Count(l => l.Lit)); Add(Wires.Count);
        return h;
    }
}
