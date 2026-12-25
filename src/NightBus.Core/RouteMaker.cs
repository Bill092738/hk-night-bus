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

    public static Route Make(ulong seed)
    {
        for (int attempt = 0; attempt < 400; attempt++)
        {
            var route = Try(seed, attempt);
            if (route.Problems().Count == 0 && Footprint.Clash(new StreetPath(seed, route), route) == null) return route;
        }
        return Route.Default;
    }

    private static Route Try(ulong seed, int attempt)
    {
        var r = Rand.For(seed, Layer.Route, attempt);
        static float Bay(float s) => MathF.Round(s / 3) * 3;
        T[] Shuffled<T>(T[] from, ref Rand q) { var a = (T[])from.Clone(); for (int i = a.Length - 1; i > 0; i--) { int k = q.Int(0, i); (a[i], a[k]) = (a[k], a[i]); } return a; }
        var streets = Shuffled(Streets, ref r);
        var names = Shuffled(StopNames, ref r);
        var ends = Shuffled(LastNames, ref r);

        // What the bus meets in the old town, in order. Between two turns there is room for one other street at most.
        int turns = attempt < 200 ? r.Int(3, 4) : 2;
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

        // Stops about every 150 m, never where a street comes in.
        var stops = new List<BusStop> { Route.Default.Stops[0] };
        int last = walled + r.Int(150, 210);
        bool Fits(float at, bool shelter) => at >= Route.SeafrontTo + 36 && Math.Abs(at - walled) >= 27 && !junctions.Any(j => at + 9 > j.StopLine && at - 9 < j.FarCrossing + 7);
        for (float want = stops[0].S + r.Int(130, 170); want < last - 80 && stops.Count < Route.MaxStops - 1; )
        {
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
        var route = new Route() { Number = $"N{r.Int(11, 98)}", Destination = ends[0].Name, Length = last + 100, WalledFrom = walled, Junctions = junctions, Stops = stops };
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
}
