using NightBus.Core;

namespace NightBus.Tests;

public class StoryTests
{
    private static readonly string Root = FindRoot();
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static string Assets => Path.Combine(Root, "assets");

    private static Script Parse(string text) => Script.Parse(text.Split('\n'), "s", new Dictionary<string, Scene> { ["a"] = new(), ["b"] = new() }, new HashSet<string> { "U01A" }, new HashSet<string> { "oldtown" });

    private static Story Write(string json, string script)
    {
        string dir = Directory.CreateTempSubdirectory("story").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "story.json"), json);
            File.WriteAllText(Path.Combine(dir, "script.txt"), script);
            return Story.Load(dir, Assets);
        }
        finally { Directory.Delete(dir, true); }
    }

    private const string Plain = """{ "title": "t", "scenes": { "a": {} } }""";

    /// <summary>A route nobody drew by hand: stops and side streets wherever the rules allow them.</summary>
    private static Route Any(int n)
    {
        var r = new Rand((ulong)n);
        int walled = 168 + 3 * r.Int(0, 190);
        var junctions = new List<Junction>();
        for (int s = Route.SeafrontTo + 36 + 3 * r.Int(0, 20); s <= walled - 36; s += 72 + 3 * r.Int(0, 40))
        {
            bool signals = r.Percent(50), left = signals || r.Percent(50);
            junctions.Add(new(s, left, signals || !left || r.Percent(30), signals, "街", "STREET"));
        }
        var stops = new List<BusStop> { new("總站", "TERMINUS", Route.TerminusStop, true) };
        for (float s = Route.SeafrontTo + 30 + r.Int(0, 60); s < 1300 && stops.Count < Route.MaxStops; s += 60 + r.Int(0, 160))
        {
            var stop = new BusStop("站", "STOP", s, s < walled && r.Percent(60));
            if (Math.Abs(s - walled) >= 25 && !junctions.Any(j => s + 8 > j.StopLine && s - 8 < j.FarCrossing + 6)) stops.Add(stop);
        }
        if (stops.Count == 1) stops.Add(new("站", "STOP", walled + 40, false));
        return new() { WalledFrom = walled, Junctions = junctions, Stops = stops, Length = Math.Max(walled + 60, (int)stops[^1].S + 100) };
    }

    [Fact]
    public void AnyRouteTheRulesAllowCanBeBuiltAndDriven()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 400, i =>
        {
            var route = Any(i);
            if (route.Problems() is { Count: > 0 } p) { bad.Add($"{i}: {p[0]}"); return; }
            var l = new StreetLayout((ulong)i * 7 + 1, route);
            foreach (string e in LayoutCheck.Run(l).Take(1)) bad.Add($"{i} (walled {route.WalledFrom}, length {route.Length}): {e}");
            var ride = new Ride(route, l.SignalOffset);
            var served = new HashSet<int>();
            for (int k = 0; k < 20 * 1500 && ride.Ended <= 0; k++)
            {
                float s = ride.S;
                ride.Update(1 / 20f);
                if (ride.Phase == RidePhase.DoorsOpen) served.Add(ride.NextStop);
                foreach (var j in route.Junctions.Where(j => j.Signals && s + Ride.HalfLength < j.StopLine && ride.S + Ride.HalfLength >= j.StopLine))
                    if (ride.SignalPhase >= Signals.MainGreen + Signals.Amber) bad.Add($"{i}: ran the red light at {j.S}");
            }
            if (served.Count != route.Stops.Count) bad.Add($"{i}: called at {served.Count} of {route.Stops.Count} stops");
        });
        Assert.True(bad.IsEmpty, $"{bad.Count}: {string.Join("\n", bad.Take(8))}");
    }

    [Fact]
    public void RoutesThatCannotBeBuiltSayWhy()
    {
        Assert.Empty(Route.Default.Problems());
        Assert.Contains((Route.Default with { WalledFrom = 421 }).Problems(), e => e.Contains("multiple of 3"));
        Assert.Contains((Route.Default with { Length = 720 }).Problems(), e => e.Contains("past the last stop"));
        Assert.Contains((Route.Default with { Stops = [Route.Default.Stops[0], Route.Default.Stops[1] with { S = 216 }] }).Problems(), e => e.Contains("side street"));
        Assert.Contains((Route.Default with { Stops = [Route.Default.Stops[0], Route.Default.Stops[2] with { Shelter = true }] }).Problems(), e => e.Contains("too narrow"));
        Assert.Throws<ArgumentException>(() => new StreetLayout(1, Route.Default with { Junctions = [new(300, false, false, false, "a", "A")] }));
    }

    [Fact]
    public void RidersAndLoosePeopleCanBeSentAway()
    {
        const string Json = """{ "title": "t", "scenes": { "a": { "people": [ { "who": "fa05", "at": 150, "x": -2.75, "loose": true }, { "who": "ma02", "at": 160, "x": -2.75 } ] } } }""";
        var story = Write(Json, "@scene a\n@riders glass\n@vanish fa05\nx");
        // Only those who stay are part of the street.
        var scene = story.Scenes["a"];
        var street = scene.Build();
        bool Built(int i) => street.Modules.Any(m => m.Module == "ped" && System.Numerics.Vector3.Distance(m.Pos, scene.Stand(scene.People[i], street.Path).At) < .01f);
        Assert.False(Built(0));
        Assert.True(Built(1));
        Assert.Contains("loose", Assert.Throws<StoryException>(() => Write(Json, "@scene a\n@vanish ma02")).Message);
        Assert.Contains("glass", Assert.Throws<StoryException>(() => Write(Json, "@scene a\n@riders half")).Message);
    }

    [Fact]
    public void EveryStoryInTheFolderPlaysToTheEndAndIsReachedInFull()
    {
        var folders = Directory.GetDirectories(Path.Combine(Root, "stories"));
        Assert.NotEmpty(folders);
        Assert.All(folders, f =>
        {
            var r = StoryCheck.Run(Story.Load(f, Assets));
            Assert.Empty(r.Problems);
            Assert.Empty(r.Notes);
        });
    }

    [Fact]
    public void LinesChoicesAndDirectionsAreRead()
    {
        var s = Parse("# note\n@scene a\n阿婆：早晨。\n雨：這行是旁白嗎\n\\時間：一點\n這句話很長所以冒號不是名字：對\n* 好 -> x\n* 不好\n== x ==\n@if n >= 2 -> x\n@wait stop 石井里\n@title 一｜二 三").Steps;
        Assert.Equal(["阿婆", "雨", null, null], s.OfType<Say>().Select(x => x.Speaker));
        Assert.Equal("時間：一點", s.OfType<Say>().ElementAt(2).Text);
        var c = Assert.Single(s.OfType<Choose>());
        Assert.Equal([("好", "x"), ("不好", null)], c.Options);
        Assert.Equal("一｜二 三", s.OfType<Direct>().Last().Args[0]);
    }

    [Theory]
    [InlineData("你好", "must be @scene")]
    [InlineData("@scene c", "one of the scenes")]
    [InlineData("@scene a\n@goto nowhere", "line 2: no label")]
    [InlineData("@scene a\n@dance", "line 2: there is no @dance")]
    [InlineData("@scene a\n@wait stop 火星", "line 2: no stop")]
    [InlineData("@scene a\n@weather snow", "line 2: @weather")]
    [InlineData("@scene a\n@seat L99Z", "free seat")]
    [InlineData("@scene a\n@if n>1 -> x", "with spaces")]
    [InlineData("@scene a\n== x ==\n== x ==", "two labels")]
    [InlineData("@scene a\n阿婆：", "says nothing")]
    [InlineData("@scene a\n@wait now", "@wait seconds")]
    [InlineData("@scene a\n@wait", "@wait seconds")]
    [InlineData("@scene a\n@", "needs a command")]
    public void MistakesAreNamedWithTheirLine(string script, string says) => Assert.Contains(says, Assert.Throws<StoryException>(() => Parse(script)).Message);

    [Fact]
    public void MistakesInTheStoryFileAreNamed()
    {
        Assert.Contains("wether", Assert.Throws<StoryException>(() => Write("""{ "title": "t", "scenes": { "a": { "wether": "storm" } } }""", "@scene a")).Message);
        Assert.Contains("nobody called", Assert.Throws<StoryException>(() => Write("""{ "title": "t", "scenes": { "a": { "people": [{ "who": "bob", "at": 300, "x": 3 }] } } }""", "@scene a")).Message);
        Assert.Contains("multiple of 3", Assert.Throws<StoryException>(() => Write("""{ "title": "t", "scenes": { "a": { "route": { "walledFrom": 400 } } } }""", "@scene a")).Message);
    }

    [Fact]
    public void TheCheckerFindsStoriesThatNeverEndAndLinesNobodyReaches()
    {
        Assert.Contains(StoryCheck.Run(Write(Plain, "@scene a\n@bus hold\n@wait drive")).Problems, p => p.Contains("line 3") && p.Contains("@bus hold"));
        Assert.Contains(StoryCheck.Run(Write(Plain, "@scene a\n== x ==\n@goto x")).Problems, p => p.Contains("round and round"));
        Assert.Contains(StoryCheck.Run(Write(Plain, "@scene a\n@goto x\n沒人看到\n== x ==\n完")).Notes, p => p.Contains("line 3"));
        Assert.Contains(StoryCheck.Run(Write("""{ "title": "t", "scenes": { "a": { "people": [{ "who": "fa05", "at": 300, "x": 0 }] } } }""", "@scene a")).Problems, p => p.Contains("bus envelope"));
    }

    [Fact]
    public void ATranslationMustDoTheSameAsTheOriginal()
    {
        Script a = Parse("@scene a\n@title 一\n阿婆：早晨。\n* 好 -> x\n* 不好\n@look 1 2\n== x ==\n完");
        Assert.Null(Script.Difference(a, Parse("@scene a\n@title One\nOld Woman: Good morning.\n* Yes -> x\n* No\n@look 1 2\n== x ==\nThe end")));
        Assert.Contains("@look 1 3", Script.Difference(a, Parse("@scene a\n@title One\nA: Hi\n* Yes -> x\n* No\n@look 1 3\n== x ==\nEnd")));
        Assert.Contains("2 choices", Script.Difference(a, Parse("@scene a\n@title One\nA: Hi\n* Yes -> x\n@look 1 2\n== x ==\nEnd")));
        Assert.Contains("missing at the end", Script.Difference(a, Parse("@scene a\n@title One")));
        Assert.Contains("== x ==", Script.Difference(a, Parse("@scene a\n@title One\nA: Hi\n* Yes -> x\n* No\n== x ==\n@look 1 2\nEnd")));
        Assert.Contains("narration", Script.Difference(a, Parse("@scene a\n@title One\nGood morning.")));
        Assert.Contains("a line of 阿公", Script.Difference(a, Parse("@scene a\n@title 一\n阿公：早晨。"), true));
    }

    [Fact]
    public void LatinTextGetsTheRoomItNeeds()
    {
        var s = Parse("@scene a\nOld Man: Is this the bus?\nIt was late: nobody spoke.\n" + new string('a', 170)).Steps.OfType<Say>().ToList();
        Assert.Equal(["Old Man", null, null], s.Select(x => x.Speaker));
        Assert.Contains("do not fit", Assert.Throws<StoryException>(() => Parse("@scene a\n" + new string('a', 180))).Message);
        Assert.Contains("do not fit", Assert.Throws<StoryException>(() => Parse("@scene a\n" + new string('字', 97))).Message);
    }

    private sealed class Stage : IStage
    {
        public float Voice { get; set; }            // seconds of the line being spoken
        public float Speak(int line) { Did.Add($"speak {line}"); return Voice; }
        public bool Speaking => Voice > 0;
        public void Hush() => Voice = 0;
        public bool Loading { get; set; }
        public Ride Ride { get; } = new(Route.Default);
        public Scene Scene { get; private set; } = new();
        public List<string> Did { get; } = [];
        public void Load(Scene s) { Scene = s; Loading = true; Did.Add("load"); }
        public void SetWeather(WeatherMode m) => Did.Add($"weather {m}");
        public void SetRain(float r) => Did.Add($"rain {r}");
        public void Sit(string s) => Did.Add($"seat {s}");
        public void Look(float r, float u, float t) => Did.Add($"look {r} {u} {t}");
        public void Camera(string k, float[] at) => Did.Add($"camera {k} {at.Length}");
        public void Hold(string? p) => Did.Add($"preset {p}");
        public void Fade(bool v, float t) => Did.Add($"fade {v} {t}");
    }

    [Fact]
    public void ThePlayerTypesWaitsChoosesAndCounts()
    {
        var stage = new Stage();
        var p = new StoryPlayer(Write(Plain, "@scene a\n@look 10 -5\n@camera street 300 1 1.6\n甲：一二三四\n* 左 -> l\n* 右 -> r\n== l ==\n@set n 5\n== r ==\n@add n 1\n@if n == 1 -> right\n錯\n@end\n== right ==\n對\n@wait 1\n完"), stage);
        p.Update(.1f);
        Assert.Equal(["load"], stage.Did);
        for (int i = 0; i < 20; i++) p.Update(.1f);
        Assert.Null(p.Line);                    // nothing is said to a loading screen
        stage.Loading = false;
        p.Update(.1f);
        Assert.Equal(["load", "look 10 -5 1.2", "camera street 3", "speak 0"], stage.Did);
        Assert.True(p.Typing && p.Choice == null);
        p.Next();                               // first press only finishes the typing
        Assert.Equal("甲", p.Line!.Speaker);
        Assert.Equal(2, p.Choice!.Options.Count);
        p.Move(-1);
        Assert.Equal(1, p.Selected);
        p.Next();
        Assert.Equal("對", p.Line!.Text);
        Assert.Equal(1, p.Counters["n"]);
        p.Next(); p.Next();
        Assert.Null(p.Line);
        for (int i = 0; i < 12; i++) p.Update(.1f);
        Assert.Equal("完", p.Line!.Text);
        p.Next(); p.Next();
        Assert.True(p.Finished);
        Assert.Equal(["一二三四", "▶ 右", "對", "完"], p.Log.Select(x => x.Text));
    }

    [Fact]
    public void WordsAppearAtThePaceOfTheVoiceAndWaitForItsEnd()
    {
        var stage = new Stage { Voice = 6 };
        var p = new StoryPlayer(Write(Plain, "@scene a\n甲：一二三四五六七八九十\n第二句"), stage) { Auto = true };
        p.Update(.1f);
        stage.Loading = false;
        p.Update(.1f);
        Assert.Contains("speak 0", stage.Did);
        for (int i = 0; i < 27; i++) p.Update(.1f);     // half of the 5.4 seconds
        Assert.InRange(p.Shown, 4, 6);
        for (int i = 0; i < 60; i++) p.Update(.1f);
        Assert.Equal("甲", p.Line!.Speaker);            // all there, but still being spoken
        stage.Voice = 0;
        for (int i = 0; i < 12; i++) p.Update(.1f);
        Assert.Equal("第二句", p.Line!.Text);
        Assert.Contains("speak 1", stage.Did);
    }

    [Fact]
    public void EveryLanguageHasALineForEveryLine()
    {
        var s = Story.Load(Path.Combine(Root, "stories", "last-bus"), Assets);
        Assert.Equal(3, s.Spoken.Count);
        Assert.All(s.Spoken.Values, l => Assert.Equal(s.Script.Lines.Count, l.Count));
        Assert.Equal(s.Spoken[VoiceLanguage.Mandarin].Select(l => l.Speaker), s.Spoken[VoiceLanguage.Cantonese].Select(l => l.Speaker));
        Assert.Contains("唔好意思", s.Spoken[VoiceLanguage.Cantonese][3].Text);
    }

    [Fact]
    public void TextBreaksWhereItShould()
    {
        List<string> W(string s, float w) => TextWrap.Lines(s, w, c => c < 0x250 ? 1 : 2);
        Assert.Equal(["一二三", "四五"], W("一二三四五", 6));
        Assert.Equal(["一二", "三。四"], W("一二三。四", 6));
        Assert.Equal(["一二", "「三」"], W("一二「三」", 6));
        Assert.Equal(["take the", "bus"], W("take the bus", 8));
        Assert.Equal(["abcdef", "gh"], W("abcdefgh", 6));
        Assert.Empty(W("", 6));
        for (int w = 4; w < 40; w++) Assert.Equal("凌晨，N28「尾班車」開了……你聽到hello嗎？", string.Concat(W("凌晨，N28「尾班車」開了……你聽到hello嗎？", w)));
    }

    [Fact]
    public void TheBusWaitsAtTheLastStopDuringAStory()
    {
        var r = new Ride(Route.Default) { WaitAtEnd = true };
        for (int i = 0; i < 20 * 400; i++) r.Update(1 / 20f);
        Assert.Equal((RidePhase.DoorsOpen, 1, 0), (r.Phase, r.Doors, r.Ended));
        r.WaitAtEnd = false;
        for (int i = 0; i < 20 * 20; i++) r.Update(1 / 20f);
        Assert.Equal(RidePhase.Ended, r.Phase);
    }
}
