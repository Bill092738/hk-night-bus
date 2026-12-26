namespace NightBus.Core;

/// <summary>Lays out a route for the free ride: its turns, crossroads, side streets, stops and names. The same seed always gives the same route.</summary>
public static class RouteMaker
{
    /// <summary>Fictional, like everything else. The voices say all of these, so a new name needs a recording.</summary>
    public static readonly (string Name, string English)[] StopNames =
    [
        ("織網街", "Chik Mong Street"), ("白鷺街市", "Pak Lo Market"), ("舊塔街", "Kau Tap Street"), ("風鈴里", "Fung Ling Lane"), ("魚簍街", "Yu Lau Street"),
        ("晚燈戲院", "Man Tang Theatre"), ("青磚學校", "Tsing Chuen School"), ("木屐街", "Muk Kek Street"), ("長渡橋", "Cheung To Bridge"), ("雨傘里", "Yu Shan Lane"),
        ("鹽船涌", "Yim Shuen Creek"), ("竹棚街", "Chuk Pang Street"), ("平瀾街口", "Ping Lan Street"), ("曬米場", "Shai Mai Yard"),
    ];
    /// <summary>In the walled block, where every route ends.</summary>
    public static readonly (string Name, string English)[] LastNames =
        [("石井里", "Shek Tseng Lane"), ("舊墟尾", "Kau Hui Mei"), ("天線里", "Tin Sin Lane"), ("水喉坊", "Shui Hau Fong"), ("暗渠尾", "Am Kui Mei"), ("鐵閘巷", "Tit Chap Alley")];
    private static readonly (string Name, string English)[] Streets =
    [
        ("銅鈴街", "TUNG LING STREET"), ("燈塔里", "TANG TAP LANE"), ("平瀾街", "PING LAN STREET"), ("油燈巷", "YAU TANG LANE"), ("鹽船街", "YIM SHUEN STREET"), ("長渡街", "CHEUNG TO STREET"),
        ("望月街", "MONG YUET STREET"), ("白鷺街", "PAK LO STREET"), ("青磚街", "TSING CHUEN STREET"), ("晚燈街", "MAN TANG STREET"), ("紙鳶里", "CHI YUEN LANE"), ("石墩街", "SHEK TUN STREET"),
    ];

    /// <summary>Stops beside an expressway, by the tunnel of the same name or without one.</summary>
    public static readonly (string Name, string English, bool Tunnel)[] InterchangeNames =
        [("望月隧道轉車站", "Mong Yuet Tunnel Interchange", true), ("青磚隧道轉車站", "Tsing Chuen Tunnel Interchange", true), ("長坡轉車站", "Cheung Po Interchange", false), ("石澗轉車站", "Shek Kan Interchange", false)];
    /// <summary>So many routes in a hundred take to an expressway on the way.</summary>
    public const int HighwayPercent = 55;

    /// <param name="highway">With or without an expressway; null leaves it to the seed.</param>
    public static Route Make(ulong seed, bool? highway = null)
    {
        bool fast = highway ?? Rand.For(seed, Layer.Highway, 0).Percent(HighwayPercent);
        for (int attempt = 0; attempt < 600; attempt++)
        {
            var route = Try(seed, attempt, fast && attempt < 250);
            if (route.Problems().Count == 0 && Footprint.Clash(new StreetPath(seed, route), route) == null) return route;
        }
        return Route.Default;
    }

    private static Route Try(ulong seed, int attempt, bool fast)
    {
        var r = Rand.For(seed, Layer.Route, attempt);
        static float Bay(float s) => MathF.Round(s / 3) * 3;
        T[] Shuffled<T>(T[] from, ref Rand q) { var a = (T[])from.Clone(); for (int i = a.Length - 1; i > 0; i--) { int k = q.Int(0, i); (a[i], a[k]) = (a[k], a[i]); } return a; }
        var streets = Shuffled(Streets, ref r);
        var names = Shuffled(StopNames, ref r);
        var ends = Shuffled(LastNames, ref r);

        // What the bus meets in the old town, in order. Between two turns there is room for one other street at most.
        int turns = fast ? r.Int(1, 2) : attempt % 250 < 200 ? r.Int(3, 4) : attempt < 340 ? 2 : 1;
        var way = r.Percent(55) ? Turn.Left : Turn.Right;
        var junctions = new List<Junction>();
        float s = Route.SeafrontTo + 39 + 3 * r.Int(0, 12);
        void Add(Turn t, bool left, bool right, bool signals) { var (n, e) = streets[junctions.Count]; junctions.Add(new Junction(Bay(s), left, right, signals, n, e) { Turn = t }); }
        if (r.Percent(65)) { bool lights = r.Percent(60), left = r.Percent(50); Add(Turn.None, lights || left, lights || !left, lights); s += 102 + 3 * r.Int(0, 12); }
        else s += 45;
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
        (string Name, string English) hub = default;
        if (fast) (fly, hub) = Expressway(seed, attempt, walled + 24);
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
                var (n, e) = inside ? ends[ends.Length - 1 - stops.Count(b => b.S > walled)] : names[stops.Count];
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

    /// <summary>Ramp, viaduct, then perhaps platforms and a tunnel through a hill, viaduct and ramp.</summary>
    private static (Highway, (string, string)) Expressway(ulong seed, int attempt, int from)
    {
        var r = Rand.For(seed, Layer.Highway, 2, attempt);
        static int Bay(float s) => (int)MathF.Ceiling(s / 3) * 3;
        const float Before = Highway.PlatformBefore + Highway.Taper, After = Highway.PlatformAfter + Highway.Taper;
        var h = new Highway(from, from) { Lanes = r.Percent(65) ? 2 : 3, Number = r.Int(11, 19) };
        float at = h.MainFrom + r.Int(90, 200);
        int kind = !Hills ? 0 : r.Int(0, 99) switch { < 25 => 1, < 50 => 2, _ => 3 };       // platforms, a tunnel, both
        bool hub = (kind & 1) != 0, tunnel = (kind & 2) != 0;
        var named = r.Pick(InterchangeNames.Where(n => n.Tunnel == (tunnel || !hub)).ToArray());
        h = h with { Name = named.Name[..2], English = named.English[..named.English.LastIndexOf(' ')].Replace(" Tunnel", "") };
        if (kind > 0) at += Highway.Foot;
        if (hub) { h = h with { Interchange = Bay(at + Before) }; at = h.Interchange + After; }
        if (tunnel) { int a = Bay(at + 30), b = Bay(a + r.Int(170, 290)); h = h with { TunnelFrom = a, TunnelTo = b }; at = b + 30; }
        at += kind > 0 ? Highway.Foot + r.Int(60, 170) : r.Int(160, 260);
        return (h with { To = Bay(at + Highway.Ramp + Highway.Apron) }, (named.Name, named.English));
    }
    private const bool Hills = false;
}
