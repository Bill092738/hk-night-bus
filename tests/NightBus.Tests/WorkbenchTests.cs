using System.Text.Json;
using NightBus.Core;
using NightBus.Workbench;
using Xunit;

namespace NightBus.Tests;

public class WorkbenchTests
{
    private static readonly string Root = Find();
    private static string Find() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static IEnumerable<Story> All => Directory.GetDirectories(Path.Combine(Root, "stories")).Select(f => Story.Load(f, Path.Combine(Root, "assets")));

    private sealed class Stage : IStage
    {
        public int Loads; public string Seat = "";
        public bool Loading => false;
        public Ride Ride { get; private set; } = new(Route.Default);
        public Scene Scene { get; private set; } = new();
        public void Load(Scene s) { Loads++; Scene = s; Ride = new(s.Route) { WaitAtEnd = true }; if (s.At is { } at) Ride.Start(at); }
        public void SetWeather(WeatherMode mode) { }
        public void SetRain(float strength) { }
        public void Sit(string seat) => Seat = seat;
        public void Look(float right, float up, float seconds) { }
        public void Camera(string kind, float[] at) { }
        public void Hold(string? preset) { }
        public void Fade(bool visible, float seconds) { }
    }

    [Fact]
    public void AStoryCanBeginAtAnyOfItsLines()
    {
        foreach (var story in All)
            foreach (var say in story.Script.Lines)
            {
                var stage = new Stage(); var p = new StoryPlayer(story, stage);
                int step = story.Script.StepAt(say.Line);
                p.StartAt(step);
                for (int i = 0; i < 400 && p.Line == null; i++) { p.Update(.1f); stage.Ride.Update(.1f); }
                Assert.True(p.Line == say, $"{story.Id}: asked for line {say.Line}, got {p.Line?.Line}");
                Assert.Equal(1, stage.Loads);       // only the scene it is in
            }
    }

    [Fact]
    public void OptionsAreFoundByTheirLineAndNothingLeadsNowhere()
    {
        var story = All.First(s => s.Id == "last-bus");
        var choice = story.Script.Steps.OfType<Choose>().First();
        for (int i = 0; i < choice.Options.Count; i++) Assert.Same(choice, story.Script.Steps[story.Script.StepAt(choice.Line + i)]);
        string[] lines = ["@scene a", "甲", "@end", "== lost ==", "乙"];
        var s = Script.Parse(lines, "t", new Dictionary<string, Scene> { ["a"] = new() }, new HashSet<string>(), new HashSet<string>());
        Assert.NotNull(Script.Way(s, 1)); Assert.Null(Script.Way(s, 3));
    }

    [Fact]
    public void WhatIsWrongWithARouteIsSaidInBothLanguages()
    {
        var d = Route.Default; var fast = RouteMaker.Make(23); var h = fast.Highway!;
        Route[] wrong =
        [
            d with { Stops = [] }, d with { Length = 5000 }, d with { WalledFrom = 100 }, d with { WalledFrom = 421, Length = 450 }, d with { Stops = [d.Stops[0] with { Shelter = false, Name = "" }, .. d.Stops.Skip(1)] },
            d with { Stops = [d.Stops[0], new("甲", "A", 90, true), new("乙", "B", 210, true), new("丙", "C", 425, true), new("丁", "D", 760, true)] },
            d with { Junctions = [new(120, false, false, true, "", ""), new(150, true, false, true, "乙", "B") { Turn = Turn.Left, Flyover = true }, new(163, true, true, true, "丙", "C") { Turn = Turn.Left }] },
            d with { Footbridges = [20, 30, 215], Happenings = [new(HappeningKind.Taxi, 262), new(HappeningKind.Works, 270), new(HappeningKind.Dark, 790)] },
            fast with { Highway = h with { Lanes = 5, From = h.From + 1, To = h.To - 30, Interchange = 100, TunnelFrom = 90, TunnelTo = 110 } }, fast with { Highway = h with { Interchange = h.From + 5, TunnelFrom = h.From + 1, TunnelTo = h.From + 9 } },
            fast with { Highway = h with { From = 120 }, Stops = [.. fast.Stops, new("戊", "E", h.From + 30, false)], Footbridges = [h.From + 5] },
        ];
        int said = 0;
        foreach (string text in wrong.SelectMany(r => r.Problems()).Distinct()) { said++; Assert.True(Words.Chinese(text) != null, "no Chinese for: " + text); }
        Assert.True(said > 25, $"only {said} different mistakes");
        var word = Words.Of("scene night: s=12: lamp in bus envelope");
        Assert.Equal((12f, "場景 night：街燈擋住了巴士"), (word.S!.Value, word.Zh));
        Assert.Equal((9, "script.txt"), (Words.Of("last-bus/script.txt: line 9: @end stands alone").Line!.Value, Words.Of("last-bus/script.txt: line 9: @end stands alone").File));
    }

    [Fact]
    public void WhatIsWrongWithAScriptIsSaidInBothLanguages()
    {
        string[] lines = ["甲：", "* ", "* " + new string('長', 30) + " -> no", "== ==", "== a ==", "== a ==", "@", "@goto", "@if x", "@set x", "@fly", "@scene b", "@title", "@weather hot", "@rain 9", "@seat X", "@look 1", "@camera sky", "@preset no", "@bus fly", "@fade", "@wait", "@wait stop 無", "@riders few", "@vanish me", "@have moon", "@lose moon", "@end now", new string('字', 120)];
        var e = Assert.Throws<StoryException>(() => Script.Parse(lines, "t/script.txt", new Dictionary<string, Scene> { ["a"] = new() }, new HashSet<string>(), new HashSet<string>()));
        foreach (string part in e.Message.Split('\n', StringSplitOptions.TrimEntries).Skip(1)) { string text = part.StartsWith("line ") ? part[(part.IndexOf(": ") + 2)..] : part; Assert.True(Words.Chinese(text) != null, "no Chinese for: " + text); }
    }

    [Fact]
    public void OnlyThePageItselfIsLetIn()
    {
        Assert.True(Guard.Allows("localhost:5173", "GET", null, 5173)); Assert.True(Guard.Allows("127.0.0.1:5173", "PUT", "1", 5173));
        Assert.False(Guard.Allows("evil.example", "GET", null, 5173)); Assert.False(Guard.Allows("localhost:80", "GET", null, 5173)); Assert.False(Guard.Allows("localhost:5173", "POST", null, 5173));
        foreach (string id in (string[])["../x", "a/b", "", "A", "a.json", "-a", new string('a', 41)]) Assert.Throws<ArgumentException>(() => Repo.Id(id));
    }

    [Fact]
    public void FilesAreKeptOnlyWhereTheyBelong()
    {
        string root = Directory.CreateTempSubdirectory("nightbus").FullName;
        try
        {
            foreach (string f in (string[])["assets", "stories/a", "art"]) Directory.CreateDirectory(Path.Combine(root, f));
            foreach (string f in (string[])["seats.json"]) File.Copy(Path.Combine(Root, "assets", f), Path.Combine(root, "assets", f));
            File.WriteAllText(Path.Combine(root, "stories/a/story.json"), "{}"); File.WriteAllText(Path.Combine(root, "stories/a/script.txt"), "old\n");
            var repo = new Repo(root); var stories = new Stories(repo);
            string old = JsonSerializer.SerializeToElement(stories.Open("a")).GetProperty("base").GetProperty("script.txt").GetString()!;
            // Written by hand after the page was opened: it stays, and the page is told.
            File.WriteAllText(Path.Combine(root, "stories/a/script.txt"), "by hand\n");
            Assert.Throws<ConflictException>(() => stories.Keep("a", new(new() { ["script.txt"] = "from the page\n" }, new() { ["script.txt"] = old })));
            Assert.Equal("by hand\n", File.ReadAllText(Path.Combine(root, "stories/a/script.txt")));
            Assert.Throws<ArgumentException>(() => stories.Keep("a", new(new() { ["../../x.txt"] = "x" })));
            var route = RouteMaker.Make(7); repo.KeepRoute("mine", new("N7", 7, route));
            var back = RouteFile.Load(Path.Combine(root, "routes/mine.json"));
            Assert.Equal(new StreetLayout(7, route).Fingerprint(), new StreetLayout(back.Seed, back.Route).Fingerprint());
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void EveryModelNamesItsMaterials()
    {
        foreach (string f in Directory.GetFiles(Path.Combine(Root, "assets", "modules"), "*.glb")) Assert.NotEmpty(Library.MaterialsOf(f));
    }
}
