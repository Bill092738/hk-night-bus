using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class BagTests
{
    private static Bag Opened() { var b = new Bag(); b.Unpack(); Run(b, 2); return b; }
    private static void Run(Bag b, float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) b.Update(1 / 60f); }

    [Fact]
    public void EverybodyHasAMusicPlayerAndKeysAndNothingShowsUntilTheBagIsOpen()
    {
        var b = new Bag();
        Assert.Equal((Thing.Player, Thing.Keys), (b[0], b[1]));
        Assert.All(Enumerable.Range(2, Bag.Slots - 2), i => Assert.Null(b[i]));
        Assert.True(!b.Open && b.Shown == 0);
        Assert.False(b.Step(1) || b.Pick(2) || b.Take());
        Assert.All(Enumerable.Range(0, Bag.Slots), i => Assert.Equal(0, b.Place(i).Alpha));
    }

    [Fact]
    public void TurningGoesRoundBothWaysAndNeverJumps()
    {
        foreach (int way in (int[])[1, -1])
        {
            var b = Opened();
            for (int n = 1; n <= 11; n++)
            {
                Assert.True(b.Step(way * 3));       // a wheel that jumps still turns by one
                Assert.Equal(((n * way) % 5 + 5) % 5, b.Chosen);
                var before = Enumerable.Range(0, 5).Select(i => b.Place(i)).ToArray();
                for (int f = 0; f < 90; f++)
                {
                    b.Update(1 / 60f);
                    var now = Enumerable.Range(0, 5).Select(i => b.Place(i)).ToArray();
                    // Whoever leaves on one side and comes back on the other cannot be seen while doing so.
                    for (int i = 0; i < 5; i++) if (Vector2.Distance(now[i].At, before[i].At) > .15f) Assert.True(Math.Min(now[i].Alpha, before[i].Alpha) < .2f);
                    before = now;
                }
                Assert.Equal(0, b.Place(b.Chosen).Aside, 2);
                Assert.Equal(1, b.Settled, 2);
            }
        }
    }

    [Fact]
    public void NumbersTakeTheShorterWay()
    {
        var b = Opened();
        Assert.True(b.Pick(4));
        b.Update(1 / 60f);
        Assert.InRange(b.Place(4).Aside, -1, 0);        // it was next door on the left
        Run(b, 2);
        Assert.Equal(4, b.Chosen);
        Assert.False(b.Pick(4) || b.Pick(5) || b.Pick(-1));
    }

    [Fact]
    public void OnlyAThingCanBeTakenAndItGoesBackBeforeTheBagCloses()
    {
        var b = Opened();
        b.Pick(2); Assert.False(b.Take());
        b.Pick(0); Run(b, 1);
        Assert.True(b.Take()); Run(b, 1);
        Assert.Equal(1, b.Near);
        Assert.False(b.Step(1) || b.Pick(3));
        Assert.True(b.Place(0).Size > .75f);
        Assert.All(Enumerable.Range(1, 4), i => Assert.Equal(0, b.Place(i).Alpha));
        b.Spin(9, 9);
        Assert.InRange(b.Pitch, 0, 1.5f); Assert.InRange(b.Yaw, -MathF.PI, MathF.PI);
        b.Back(); Assert.True(b.Open && !b.Held);
        Run(b, 2); Assert.Equal(Bag.RestYaw, b.Yaw, 2);
        b.Back(); Run(b, 1);
        Assert.True(!b.Open && b.Shown == 0);
    }

    [Fact]
    public void AnEveningOfScrollingStaysExact()
    {
        var b = Opened();
        for (int i = 0; i < 5000; i++) { b.Step(1); b.Update(1 / 60f); }
        Run(b, 3);
        Assert.Equal(0, b.Chosen); Assert.Equal(0, b.Place(0).Aside);
    }

    [Theory]
    [InlineData(4 / 3f)]
    [InlineData(16 / 9f)]
    [InlineData(21 / 9f)]
    public void EverythingStaysInThePicture(float aspect)
    {
        var b = Opened();
        for (int i = 0; i < 5; i++) { var p = b.Place(i, aspect); Assert.True(Math.Abs(p.At.X) + p.Size * .4f < aspect / 2 + .02f); Assert.True(Math.Abs(p.At.Y) + p.Size / 2 < .5f); }
        b.Take(); Run(b, 1);
        var h = b.Place(0, aspect); Assert.True(Math.Abs(h.At.Y) + h.Size / 2 < .5f);
    }

    [Fact]
    public void EveryThingHasItsModelAndItsWords() => Assert.All(Thing.All, t =>
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent;
        Assert.True(File.Exists(Path.Combine(d.FullName, "assets/modules", t.Model + ".glb")), t.Model);
        Assert.Single(new[] { ".png", ".jpg" }, x => File.Exists(Path.Combine(d.FullName, "assets/textures", t.Model + x)));
        Assert.All((string[])[t.Name, t.English, .. t.Pages.SelectMany(p => new[] { p.Word, p.WordEnglish })], w => Assert.NotEmpty(w));
        Assert.Equal(0, t.PageOf(""));
        Assert.Equal(t.Pages.Length, t.Pages.Select(p => p.Key).Distinct().Count());
    });

    [Fact]
    public void ThingsComeTurnTheirPagesAndGoAgain()
    {
        var b = Opened();
        b.Have("board"); b.Have("board", "7"); b.Have("board", "no such page"); b.Have("nothing");
        Assert.Equal((Thing.Board, "7"), (b[2], b.PageAt(2)!.Key));
        Assert.Null(b[3]);
        Assert.Equal(new() { ["board"] = "7" }, b.Extra);
        b.Pick(2); Assert.True(b.Take());
        b.Lose("board"); Assert.True(!b.Held && b.Open && b[2] == null);
        Assert.Empty(b.Extra);
        b.Have("board"); b.Reset();
        Assert.True(!b.Open && b[2] == null && b[1] == Thing.Keys && b[0] == Thing.Player && b.Chosen == 0);
    }

    private sealed class Stage : IStage
    {
        public Bag Bag { get; } = new();
        public bool Loading => false;
        public Ride Ride { get; private set; } = new(Route.Default);
        public Scene Scene { get; private set; } = new();
        public void Load(Scene s) => (Scene, Ride) = (s, new(s.Route) { WaitAtEnd = true });
        public void Have(string thing, string page) => Bag.Have(thing, page);
        public void Lose(string thing) => Bag.Lose(thing);
        public void SetWeather(WeatherMode mode) { }
        public void SetRain(float strength) { }
        public void Sit(string seat) { }
        public void Look(float right, float up, float seconds) { }
        public void Camera(string kind, float[] at) { }
        public void Hold(string? preset) { }
        public void Fade(bool visible, float seconds) { }
    }

    /// <summary>What the inspector has written always agrees with what was just said.</summary>
    [Theory]
    [InlineData(0, "7", "7-14")]
    [InlineData(1, "8-7", "8-7-14")]
    [InlineData(2, "7", "7-14")]
    public void TheBoardFollowsTheStory(int counted, string first, string then)
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent;
        var story = Story.Load(Path.Combine(d.FullName, "stories/fourteen"), Path.Combine(d.FullName, "assets"));
        for (int ending = 0; ending < 3; ending++)
        {
            var stage = new Stage(); var p = new StoryPlayer(story, stage) { Auto = true };
            var pages = new List<string>(); int asked = 0;
            for (float t = 0; !p.Finished && t < 900; t += .1f)
            {
                p.Update(.1f); stage.Ride.Update(.1f);
                string now = stage.Bag.Extra.GetValueOrDefault("board", "gone");
                if (pages.Count == 0 || pages[^1] != now) pages.Add(now);
                if (p.Line is { Text: var line }) { if (line.Contains("七個。你寫在板上")) Assert.Equal("7", now); if (line.Contains("你把「十四」寫在板上")) Assert.Equal(then, now); if (line.Contains("你低頭看記錄板")) Assert.Equal("all", now); }
                if (p.Choice != null) p.Pick(asked++ switch { 0 => 1, 1 => counted, 2 => 1, _ => ending });
            }
            Assert.True(p.Finished);
            string[] all = ["gone", "", first, then, .. ending == 0 ? ["all", ""] : ending == 1 ? (string[])["gone"] : []];
            Assert.Equal(all, pages);
        }
    }

    [Fact]
    public void ASaveKeepsWhatIsInTheBag()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bag" + Guid.NewGuid().ToString("N"));
        try
        {
            var kept = new SaveFolder(folder);
            Assert.True(kept.Store(new() { Story = "fourteen", Stage = new() { Bag = new() { ["board"] = "8-7" } } }));
            Assert.Equal("8-7", new SaveFolder(folder).Load("story-fourteen")!.Stage!.Bag!["board"]);
        }
        finally { Directory.Delete(folder, true); }
    }
}
