namespace NightBus.Core;

/// <summary>
/// Names for the old town of a made route. As in Hong Kong the streets of one neighbourhood belong together, the last
/// character says what kind of street it is, and a stop is called after the street beside it or something that stands there.
/// All of them are invented. The voices say every stop, so a new one needs a recording (scripts/make_voices.py).
/// </summary>
public static class StreetNames
{
    /// <param name="Streets">Wide enough for traffic lights: 街.</param>
    /// <param name="Lanes">Side streets without lights: 里 and 巷.</param>
    public sealed record Theme(string Id, (string Name, string English)[] Streets, (string Name, string English)[] Lanes, (string Name, string English)[] Stops);

    public static readonly Theme[] Themes =
    [
        new("harbour",
            [("織網街", "Chik Mong Street"), ("魚簍街", "Yu Lau Street"), ("鹽船街", "Yim Shuen Street"), ("長渡街", "Cheung To Street"), ("平瀾街", "Ping Lan Street"), ("桅燈街", "Ngai Tang Street"), ("蠔殼街", "Ho Hok Street"), ("石墩街", "Shek Tun Street")],
            [("纜繩里", "Lam Shing Lane"), ("舵工里", "To Kung Lane"), ("燈塔里", "Tang Tap Lane"), ("海螺巷", "Hoi Lo Lane")],
            [("織網街", "Chik Mong Street"), ("魚簍街", "Yu Lau Street"), ("鹽船涌", "Yim Shuen Creek"), ("長渡橋", "Cheung To Bridge"), ("平瀾街口", "Ping Lan Street"), ("桅燈街", "Ngai Tang Street"), ("蠔殼街", "Ho Hok Street"), ("曬米場", "Shai Mai Yard"), ("舊塔街", "Kau Tap Street"), ("海螺街市", "Hoi Lo Market")]),
        new("night",
            [("望月街", "Mong Yuet Street"), ("晚燈街", "Man Tang Street"), ("銅鈴街", "Tung Ling Street"), ("星河街", "Sing Ho Street"), ("流螢街", "Lau Ying Street"), ("夜雨街", "Ye Yu Street"), ("朝霞街", "Chiu Ha Street"), ("更鼓街", "Kang Ku Street")],
            [("風鈴里", "Fung Ling Lane"), ("油燈巷", "Yau Tang Lane"), ("紙鳶里", "Chi Yuen Lane"), ("雨傘里", "Yu Shan Lane")],
            [("望月街", "Mong Yuet Street"), ("晚燈戲院", "Man Tang Theatre"), ("星河街", "Sing Ho Street"), ("流螢街", "Lau Ying Street"), ("夜雨街市", "Ye Yu Market"), ("朝霞邨", "Chiu Ha Estate"), ("風鈴里", "Fung Ling Lane"), ("油燈巷", "Yau Tang Lane"), ("紙鳶里", "Chi Yuen Lane"), ("雨傘里", "Yu Shan Lane")]),
        new("trees",
            [("白鷺街", "Pak Lo Street"), ("竹棚街", "Chuk Pang Street"), ("榕蔭街", "Yung Yam Street"), ("木棉街", "Muk Min Street"), ("石榴街", "Shek Lau Street"), ("桑葉街", "Song Yip Street"), ("楊桃街", "Yeung To Street"), ("苦楝街", "Fu Lin Street")],
            [("白蘭里", "Pak Lan Lane"), ("龍眼里", "Lung Ngan Lane"), ("柚子巷", "Yau Tsz Lane"), ("竹籃里", "Chuk Lam Lane")],
            [("白鷺街市", "Pak Lo Market"), ("竹棚街", "Chuk Pang Street"), ("榕蔭街", "Yung Yam Street"), ("木棉街市", "Muk Min Market"), ("石榴街", "Shek Lau Street"), ("桑葉街", "Song Yip Street"), ("楊桃街", "Yeung To Street"), ("苦楝學校", "Fu Lin School"), ("白蘭里", "Pak Lan Lane"), ("龍眼邨", "Lung Ngan Estate")]),
        new("trades",
            [("青磚街", "Tsing Chuen Street"), ("木屐街", "Muk Kek Street"), ("鐵鋪街", "Tit Po Street"), ("染坊街", "Yim Fong Street"), ("墨硯街", "Mak Yin Street"), ("算盤街", "Suen Poon Street"), ("藤椅街", "Tang Yi Street"), ("針線街", "Tsam Sin Street")],
            [("剪刀里", "Tsin To Lane"), ("蠟燭巷", "Lap Chuk Lane"), ("斗笠里", "Tau Lap Lane"), ("陶缸巷", "To Kong Lane")],
            [("青磚學校", "Tsing Chuen School"), ("木屐街", "Muk Kek Street"), ("鐵鋪街", "Tit Po Street"), ("染坊街", "Yim Fong Street"), ("墨硯街", "Mak Yin Street"), ("算盤街", "Suen Poon Street"), ("藤椅街", "Tang Yi Street"), ("針線街", "Tsam Sin Street"), ("剪刀里", "Tsin To Lane"), ("陶缸街市", "To Kong Market")]),
    ];

    private static string Stem(string name) => name[..2];
    /// <summary>Not called after a street but after something where many people get on and off.</summary>
    public static bool IsPlace(string stop) => new[] { "街市", "戲院", "學校", "邨" }.Any(stop.EndsWith);

    /// <summary>The same route with names for its streets, and for the stops that Old says are in the old town.</summary>
    public static Route Give(Route route, ulong seed, Func<BusStop, bool> old)
    {
        var r = Rand.For(seed, Layer.Route, -1);
        var theme = r.Pick(Themes);
        List<(string Name, string English)> Mixed((string, string)[] from) { var a = from.ToList(); for (int i = a.Count - 1; i > 0; i--) { int k = r.Int(0, i); (a[i], a[k]) = (a[k], a[i]); } return a; }
        List<(string Name, string English)> streets = Mixed(theme.Streets), lanes = Mixed(theme.Lanes), stops = Mixed(theme.Stops);
        (string Name, string English) Next(List<(string, string)> of) { var n = of[0]; of.RemoveAt(0); return n; }
        var junctions = new List<Junction>();
        foreach (var j in route.Junctions)
        {
            var n = Next(j.Signals && streets.Count > 0 || lanes.Count == 0 ? streets : lanes);
            junctions.Add(j with { Name = n.Name, English = n.English });
        }
        var named = new List<BusStop>();
        var taken = junctions.Select(j => Stem(j.Name)).ToHashSet();
        foreach (var b in route.Stops)
        {
            if (!old(b) || stops.Count == 0) { named.Add(b); continue; }
            // The street it stands beside, if there is a stop of that name; else one that nobody would look for elsewhere.
            int i = junctions.Where(j => Math.Abs(j.S - b.S) < Beside).OrderBy(j => Math.Abs(j.S - b.S)).Select(j => stops.FindIndex(n => Stem(n.Name) == Stem(j.Name))).FirstOrDefault(k => k >= 0, -1);
            if (i < 0) i = stops.FindIndex(n => !taken.Contains(Stem(n.Name)));
            if (i < 0) i = 0;
            named.Add(b with { Name = stops[i].Name, English = stops[i].English, Major = IsPlace(stops[i].Name) });
            stops.RemoveAt(i);
        }
        return route with { Junctions = junctions, Stops = named };
    }
    /// <summary>A stop this near to a street is called after it.</summary>
    public const float Beside = 75;
}
