namespace NightBus.Core;

/// <summary>Lays out a route for the free ride: its turns, crossroads, side streets, stops and names. The same seed always gives the same route.</summary>
public static class RouteMaker
{
    /// <summary>Every stop there can be in an old town.</summary>
    public static readonly (string Name, string English)[] StopNames = [.. StreetNames.Themes.SelectMany(t => t.Stops)];
    /// <summary>In the walled block, where every route ends.</summary>
    public static readonly (string Name, string English)[] LastNames =
        [("石井里", "Shek Tseng Lane"), ("舊墟尾", "Kau Hui Mei"), ("天線里", "Tin Sin Lane"), ("水喉坊", "Shui Hau Fong"), ("暗渠尾", "Am Kui Mei"), ("鐵閘巷", "Tit Chap Alley")];
    /// <summary>Stops beside an expressway, by the tunnel of the same name or without one.</summary>
    public static readonly (string Name, string English, bool Tunnel)[] InterchangeNames =
        [("望月隧道轉車站", "Mong Yuet Tunnel Interchange", true), ("青磚隧道轉車站", "Tsing Chuen Tunnel Interchange", true), ("長坡轉車站", "Cheung Po Interchange", false), ("石澗轉車站", "Shek Kan Interchange", false)];
    /// <summary>So many routes in a hundred take to an expressway on the way, and so many to a trunk road. Expressways are about 8 % of the
    /// length of Hong Kong's roads; the others are all streets, and most of the change should come from them.</summary>
    public const int HighwayPercent = 11, TrunkPercent = 42;
    /// <summary>So many wide roads in a hundred have a roundabout at one of their ends: about one route in five.</summary>
    public const int RoundPercent = 40;

    /// <param name="highway">With an expressway or without any wide road; null leaves it to the seed.</param>
    /// <param name="trunk">With a trunk road.</param>
    public static Route Make(ulong seed, bool? highway = null, bool trunk = false)
    {
        int kind = Rand.For(seed, Layer.Highway, 0).Int(0, 99);
        bool level = trunk || highway == null && kind is >= HighwayPercent and < HighwayPercent + TrunkPercent, fast = level || (highway ?? kind < HighwayPercent);
        for (int attempt = 0; attempt < 600; attempt++)
        {
            var route = Crossed(Try(seed, attempt, fast && attempt < 250, level), seed);
            if (route.Problems().Count == 0 && Footprint.Clash(new StreetPath(seed, route), route) == null) return StreetNames.Give(route, seed, b => b.S > Route.TerminusStop && b.S < (route.Highway?.From ?? route.WalledFrom));
        }
        return Route.Default;
    }

    private static Route Try(ulong seed, int attempt, bool fast, bool level)
    {
        var r = Rand.For(seed, Layer.Route, attempt);
        static float Bay(float s) => MathF.Round(s / 3) * 3;
        T[] Shuffled<T>(T[] from, ref Rand q) { var a = (T[])from.Clone(); for (int i = a.Length - 1; i > 0; i--) { int k = q.Int(0, i); (a[i], a[k]) = (a[k], a[i]); } return a; }
        var ends = Shuffled(LastNames, ref r);

        // What the bus meets in the old town, in order. Between two turns there is room for one other street at most.
        int turns = fast ? r.Int(1, 2) : attempt % 250 < 200 ? r.Int(3, 4) : attempt < 340 ? 2 : 1;
        var way = r.Percent(55) ? Turn.Left : Turn.Right;
        var junctions = new List<Junction>();
        float s = Route.SeafrontTo + 39 + 3 * r.Int(0, 12);
        void Add(Turn t, bool left, bool right, bool signals) => junctions.Add(new Junction(Bay(s), left, right, signals, "街", "Street") { Turn = t });
        if (r.Percent(65)) { bool lights = r.Percent(60), left = r.Percent(50); Add(Turn.None, lights || left, lights || !left, lights); s += 102 + 3 * r.Int(0, 12); }
        else s += 45;
        // Some streets wind back towards the water whatever comes later: turn further inland.
        if (attempt >= 300) s += 3 * r.Int(8, 34);
        // To the right lies the harbour; the route has to get past it first.
        if (way == Turn.Right) s = Math.Max(s, Footprint.HarbourTo + 60 + 3 * r.Int(0, 8));
        for (int i = 0; i < turns; i++)
        {
            Add(way, true, true, true);
            way = way == Turn.Left ? Turn.Right : Turn.Left;
            if (i == turns - 1) break;
            bool between = r.Percent(45);
            if (between)
            {
                s += 99 + 3 * r.Int(0, 8);
                bool lights = r.Percent(50), left = r.Percent(50);
                Add(Turn.None, lights || left, lights || !left, lights);
                s += 99 + 3 * r.Int(0, 8);
            }
            else s += 141 + 3 * r.Int(0, 18);
        }
        int walled = (int)Bay(junctions[^1].S + 75 + 3 * r.Int(0, 12));
        Highway? fly = null;
        (string Name, string English) hub = ("", "");
        if (fast) (fly, hub) = Expressway(seed, attempt, walled + 24, level);
        if (fly != null) walled = fly.To;

        // Stops about every 150 m, never where a street comes in.
        var stops = new List<BusStop> { Route.Default.Stops[0] };
        int last = walled + r.Int(150, 210);
        bool Fits(float at, bool shelter) => at >= Route.SeafrontTo + 36 && Math.Abs(at - walled) >= 27 && !(fly != null && at > fly.From - 32 && at < fly.To + 27) && !junctions.Any(j => at + 9 > j.StopLine && at - 9 < j.FarCrossing + 7);
        bool Beyond() => fly is { HasInterchange: true } && stops.Count > 0 && stops[^1].S < fly.Interchange;
        for (float want = stops[0].S + r.Int(130, 170); want < last - 80 && stops.Count < Route.MaxStops - 1; )
        {
            if (Beyond() && want > fly!.From - 32) { stops.Add(new(hub.Name, hub.English, fly.Interchange, true)); want = fly.To + r.Int(30, 60); continue; }
            float? at = Enumerable.Range(0, 40).SelectMany(d => new[] { want + d, want - d }).Where(x => x > stops[^1].S + 95 && x < last - 85 && Fits(x, true)).Select(x => (float?)x).FirstOrDefault();
            if (at is { } a)
            {
                bool inside = a > walled;
                var (n, e) = inside ? ends[ends.Length - 1 - stops.Count(b => b.S > walled)] : ($"站{stops.Count}", $"Stop {stops.Count}");        // named later
                stops.Add(new(n, e, a, !inside && r.Percent(65)));
                want = a;
            }
            want += r.Int(125, 175);
        }
        stops.Add(new(ends[0].Name, ends[0].English, last, false));
        var route = new Route() { Number = $"N{r.Int(11, 98)}", Destination = ends[0].Name, Length = last + 100, WalledFrom = walled, Junctions = junctions, Stops = stops, Highway = fly };
        // One of each kind, in any order, wherever there is room; now and then a second crossing.
        var kinds = new List<HappeningKind>(Shuffled(Enum.GetValues<HappeningKind>(), ref r));
        if (r.Percent(50)) kinds.Add(HappeningKind.Crossing);
        var happenings = new List<Happening>();
        foreach (var kind in kinds)
        {
            int span = last - Route.SeafrontTo - 60, from = r.Int(0, span - 1);
            for (int d = 0; d < span; d += 4)
            {
                List<Happening> with = [.. happenings.Append(new(kind, Route.SeafrontTo + 30 + (from + d) % span)).OrderBy(h => h.S)];
                if ((route with { Happenings = with }).Problems().Count > 0) continue;
                happenings = with;
                break;
            }
        }
        return route with { Happenings = happenings };
    }

    /// <summary>What passes overhead: a flyover over one of the crossroads, and footbridges.</summary>
    private static Route Crossed(Route route, ulong seed)
    {
        var r = Rand.For(seed, Layer.Bridge, 0);
        var junctions = route.Junctions.ToList();
        var could = Enumerable.Range(0, junctions.Count).Where(i => junctions[i].Signals && junctions[i].Turn == Turn.None).ToList();
        if (could.Count > 0 && r.Percent(65)) { int i = could[r.Int(0, could.Count - 1)]; junctions[i] = junctions[i] with { Flyover = true }; }
        route = route with { Junctions = junctions };
        var h = route.Highway;
        List<float> bridges = [];
        // From house to house, at the middle of a shopfront.
        int want = h is { Level: false } ? r.Int(0, 1) : h != null ? 1 : r.Int(1, 2), first = Route.SeafrontTo + 15, room = ((h?.From ?? route.WalledFrom) - 9 - first) / 3;
        for (int k = 0; k < want; k++)
            for (int i = 0, at = r.Int(0, Math.Max(0, room - 1)); i < room; i++)
            {
                float s = first + (at + i) % room * 3 + 1.5f;
                if (bridges.Any(b => Math.Abs(b - s) < 75) || junctions.Any(j => Math.Abs(j.S - s) < j.Extent + (j.Flyover ? 32 : 9))) continue;
                bridges.Add(s); break;
            }
        // Over a trunk road, clear of the lamps in its middle.
        if (h is { Level: true })
            for (float s = h.From + h.Flat(true) + 30 + r.Int(0, 10) * 3, last = -999; s < h.To - h.Flat(false) - 30; s += 3)
            {
                if (s - last < 190 || h.OnLand(s - 18) > 0 || h.OnLand(s + 18) > 0 || (s - h.From - 27) % 32 is < 5 or > 27) continue;
                bridges.Add(s); last = s;
            }
        return route with { Footbridges = [.. bridges.Order()] };
    }

    /// <summary>Ramp, viaduct, then perhaps platforms and a tunnel through a hill, viaduct and ramp. A trunk road has neither ramps nor viaduct, and is shorter.</summary>
    private static (Highway, (string, string)) Expressway(ulong seed, int attempt, int from, bool level)
    {
        var r = Rand.For(seed, Layer.Highway, 2, attempt);
        static int Bay(float s) => (int)MathF.Ceiling(s / 3) * 3;
        const float Before = Highway.PlatformBefore + Highway.Taper, After = Highway.PlatformAfter + Highway.Taper;
        var h = new Highway(from, from) { Lanes = r.Percent(65) ? 2 : 3, Number = r.Int(11, 19), Level = level };
        // Decided apart from the rest, so that the other routes stay as they were.
        var ring = Rand.For(seed, Layer.Highway, 4);
        if (ring.Percent(RoundPercent)) h = ring.Percent(65) ? h with { RoundFrom = true } : h with { RoundTo = true };
        float at = h.MainFrom + (level ? r.Int(50, 110) : r.Int(90, 200));
        int kind = level ? r.Int(0, 99) switch { < 50 => 0, < 58 => 1, < 92 => 2, _ => 3 } : r.Int(0, 99) switch { < 22 => 0, < 37 => 1, < 55 => 2, _ => 3 };       // a viaduct only, platforms, a tunnel, both
        bool hub = (kind & 1) != 0, tunnel = (kind & 2) != 0;
        var named = r.Pick(InterchangeNames.Where(n => n.Tunnel == (tunnel || !hub)).ToArray());
        h = h with { Name = named.Name[..2], English = named.English[..named.English.LastIndexOf(' ')].Replace(" Tunnel", "") };
        if (kind > 0) at += Highway.Foot;
        if (hub) { h = h with { Interchange = Bay(at + Before) }; at = h.Interchange + After; }
        if (tunnel) { int a = Bay(at + 30), b = Bay(a + (level ? r.Int(90, 190) : r.Int(170, 290))); h = h with { TunnelFrom = a, TunnelTo = b }; at = b + 30; }
        at += kind > 0 ? Highway.Foot + (level ? r.Int(50, 110) : r.Int(60, 170)) : r.Int(160, 260);
        return (h with { To = Bay(at + h.Climb + h.Flat(false)) }, (named.Name, named.English));
    }

}
