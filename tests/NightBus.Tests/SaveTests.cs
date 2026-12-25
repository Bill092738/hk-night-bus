using NightBus.Core;

namespace NightBus.Tests;

public sealed class SaveTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("saves").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly string Root = FindRoot();
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }

    private Story Write(string script, string? english = null)
    {
        string dir = Path.Combine(_dir, "story");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "story.json"), """{ "title": "t", "english": { "title": "T" }, "scenes": { "a": {}, "b": { "seed": 5 } } }""");
        File.WriteAllText(Path.Combine(dir, "script.txt"), script);
        File.WriteAllText(Path.Combine(dir, "script.en.txt"), english ?? script);
        return Story.Load(dir, Path.Combine(Root, "assets"), english != null);
    }

    private sealed class Stage : IStage
    {
        public bool Loading => false;
        public Ride Ride { get; set; } = new(Route.Default);
        public Scene Scene { get; private set; } = new();
        public List<Bookmark> Marks { get; } = [];
        public void Load(Scene s) => Scene = s;
        public void SetWeather(WeatherMode m) { }
        public void SetRain(float r) { }
        public void Sit(string s) { }
        public void Look(float r, float u, float t) { }
        public void Camera(string k, float[] at) { }
        public void Hold(string? p) { }
        public void Fade(bool v, float t) { }
        public void Mark(Bookmark m) => Marks.Add(m);
    }

    private const string Script = "@scene a\n甲：一\n問題\n* 左 -> l\n* 右 -> r\n== l ==\n@add n 1\n左邊\n@goto z\n== r ==\n@add n 2\n右邊\n== z ==\n@scene b\n@if n == 2 -> two\n一個\n@end\n== two ==\n兩個\n完";

    private static void Until(StoryPlayer p, Func<bool> done) { for (int i = 0; i < 500 && !done(); i++) { p.Update(.1f); if (!done()) p.Next(); } Assert.True(done()); }

    private static Save Keep(Story s, Bookmark b) => new() { Story = "x", Saved = DateTimeOffset.Now, Progress = StoryProgress.From(s, b), Stage = new(), Ride = new Ride(Route.Default).State };

    [Fact]
    public void AStoryGoesOnFromEveryPlaceItWasSaved()
    {
        var story = Write(Script);
        var stage = new Stage();
        var p = new StoryPlayer(story, stage);
        Until(p, () => p.Choice != null);
        p.Pick(1);
        Until(p, () => p.Finished);
        var words = p.Log.Select(l => l.Text).ToList();
        Assert.Equal(["一", "問題", "▶ 右", "右邊", "兩個", "完"], words);
        Assert.Equal(6, stage.Marks.Count);             // five lines and one choice

        var folder = new SaveFolder(Path.Combine(_dir, "saves"));
        foreach (var mark in stage.Marks)
        {
            Assert.True(folder.Store(Keep(story, mark)));
            var back = folder.Load("story-x")!.Find(story)!;
            var q = new StoryPlayer(story, new Stage());
            q.Resume(back);
            Until(q, () => q.Choice != null || q.Finished);
            if (q.Choice != null) { q.Pick(1); Until(q, () => q.Finished); }
            Assert.Equal(words, q.Log.Select(l => l.Text));
            Assert.Equal(2, q.Counters["n"]);
        }
    }

    [Fact]
    public void AChoiceIsKeptTheMomentItIsMade()
    {
        var story = Write(Script);
        var stage = new Stage();
        var p = new StoryPlayer(story, stage);
        Until(p, () => p.Choice != null);
        int before = stage.Marks.Count;
        p.Pick(0);
        var mark = stage.Marks[before];
        Assert.Contains(mark.History, h => h.Option == 0);
        var s = Keep(story, mark);
        Assert.Equal("左", Assert.Single(s.Progress!.Choices).Text);
    }

    [Fact]
    public void ASaveMadeInOneLanguageGoesOnInAnother()
    {
        var chinese = Write(Script);
        var stage = new Stage();
        var p = new StoryPlayer(chinese, stage);
        Until(p, () => p.Choice != null);
        p.Pick(1);
        var save = Keep(chinese, stage.Marks[^1]);
        var english = Write(Script, "@scene a\nA: One\nQuestion\n* Left -> l\n* Right -> r\n== l ==\n@add n 1\nLeft side\n@goto z\n== r ==\n@add n 2\nRight side\n== z ==\n@scene b\n@if n == 2 -> two\nOnly one\n@end\n== two ==\nBoth\nEnd");
        var q = new StoryPlayer(english, new Stage());
        q.Resume(save.Find(english)!);
        q.Update(.1f);
        Assert.Equal(["One", "Question", "▶ Right", "Right side"], q.Log.Select(l => l.Text));
    }

    [Fact]
    public void AChangedScriptIsTakenUpAtTheSameWordsOrTheSameScene()
    {
        var old = Write(Script);
        var stage = new Stage();
        var p = new StoryPlayer(old, stage);
        Until(p, () => p.Choice != null);
        p.Pick(1);
        var save = Keep(old, stage.Marks.Last(m => m.Step < old.Script.Steps.Count && Save.Words(old.Script.Steps[m.Step]) == "右邊"));

        var longer = Write(Script.Replace("甲：一", "甲：一\n甲：新的一句"));
        Assert.Equal("右邊", Save.Words(longer.Script.Steps[save.Find(longer)!.Step]));
        Assert.Equal(2, save.Find(longer)!.Counters["n"]);

        var other = Write(Script.Replace("右邊", "改了"));
        Assert.Equal("甲：一", Save.Words(other.Script.Steps[save.Find(other)!.Step]));

        Assert.Null(save.Find(Write("@scene b\n完")));
    }

    [Fact]
    public void ARideGoesOnWhereItWas()
    {
        var a = new Ride(Route.Default, 7);
        for (int i = 0; i < 20 * 260; i++)
        {
            a.Update(1 / 20f);
            if (i % 97 != 0 || a.Ended > 0 || a.Clock < Ride.FadeSeconds) continue;
            var b = new Ride(Route.Default, 7);
            b.Restore(a.State);
            Assert.Equal(a.State with { Dwell = 0 }, b.State with { Dwell = 0, Phase = b.Phase == RidePhase.Driving ? a.Phase : b.Phase });
            var c = new Ride(Route.Default, 7);
            c.Restore(a.State);
            var d = new Ride(Route.Default, 7);
            d.Restore(a.State);
            for (int k = 0; k < 20 * 30; k++) { c.Update(1 / 20f); d.Update(1 / 20f); }
            Assert.Equal(c.S, d.S);
        }
    }

    [Fact]
    public void ARideRestoredAnywhereStillServesEveryStop()
    {
        for (int i = 0; i < 200; i++)
        {
            var r = new Rand((ulong)i);
            var ride = new Ride(Route.Default, r.Range(0, 48));
            ride.Restore(new(r.Range(-50, 900), r.Range(0, 20), r.Range(0, 100), (RidePhase)r.Int(0, 3), r.Int(-2, 9), r.Range(-1, 2), r.Range(-5, 30), false, r.Percent(50)));
            int next = ride.NextStop;
            bool open = ride.Phase == RidePhase.DoorsOpen;
            Assert.InRange(ride.S, 46, 700);
            var served = new HashSet<int>();
            if (open) served.Add(next);         // perhaps about to leave
            for (int k = 0; k < 20 * 400 && ride.Ended <= 0; k++) { ride.Update(1 / 20f); if (ride.Phase == RidePhase.DoorsOpen) served.Add(ride.NextStop); }
            Assert.Equal(Enumerable.Range(next, 4 - next), served.Order());
        }
        var odd = new Ride(Route.Default);
        odd.Restore(new(float.NaN, float.NaN, float.PositiveInfinity, RidePhase.Driving, 1, float.NaN, float.NaN, false, false));
        odd.Update(.05f);
        Assert.True(float.IsFinite(odd.S) && float.IsFinite(odd.Speed));
    }

    [Fact]
    public void BadFilesAreKeptAsideAndNewerOnesLeftAlone()
    {
        var folder = new SaveFolder(_dir);
        var said = new List<string>();
        Assert.Null(folder.Load("ride", said.Add));
        Assert.Empty(said);
        string file = Path.Combine(_dir, "ride.json");
        File.WriteAllText(file, "{ \"version\": 1, \"seed\": ");
        Assert.Null(folder.Load("ride", said.Add));
        Assert.True(File.Exists(file + ".bad") && !File.Exists(file));
        File.WriteAllText(file, "{ \"version\": 99, \"seed\": 5 }");
        Assert.Null(folder.Load("ride", said.Add));
        Assert.False(folder.Store(new() { Seed = 7, Stage = new(), Ride = new Ride(Route.Default).State }, said.Add));
        Assert.Contains("99", File.ReadAllText(file));
        Assert.Equal(3, said.Count);
    }

    [Fact]
    public void TheFileIsReadable()
    {
        var folder = new SaveFolder(_dir);
        folder.Store(new() { Seed = 1234, Stage = new() { Seat = "L05D", Weather = WeatherMode.Storm }, Ride = new Ride(Route.Default).State });
        string text = File.ReadAllText(Path.Combine(_dir, "ride.json"));
        Assert.Contains("\"seat\": \"L05D\"", text);
        Assert.Contains("\"weather\": \"Storm\"", text);
        Assert.DoesNotContain("null", text);
        Assert.Equal(1234ul, folder.Load("ride")!.Seed);
    }
}
