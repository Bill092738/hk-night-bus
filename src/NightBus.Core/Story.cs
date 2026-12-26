using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NightBus.Core;

/// <summary>Something wrong in a story folder, in words its author can act on.</summary>
public sealed class StoryException(string message) : Exception(message);

/// <summary>Someone standing in the street. At: metres along, X: right of the middle of the road, Turn: degrees clockwise from the way the bus travels.</summary>
/// <param name="Loose">Not built into the street, so that @vanish can take them away.</param>
public sealed record Bystander(string Who, float At, float X, float Turn = 0, bool Umbrella = false, bool Loose = false);

/// <summary>The passengers of the upper deck: in their seats and in the window panes, only in the panes, or in neither.</summary>
public enum Riders { All, Glass, Gone }

/// <summary>One street with its weather and where the player starts. Everything has a default.</summary>
public sealed record Scene
{
    public ulong Seed { get; init; } = 1234;
    public Route Route { get; init; } = Route.Default;
    /// <summary>Metres along the street. Null starts at the terminus with the doors open; elsewhere the bus is already moving.</summary>
    public float? At { get; init; }
    public string Seat { get; init; } = "U01A";
    public WeatherMode Weather { get; init; }
    /// <summary>Holds the rain at a strength, 0 to 1.</summary>
    public float? Rain { get; init; }
    /// <summary>Holds one look instead of blending by district.</summary>
    public string? Preset { get; init; }
    /// <summary>Lets the player change seats and weather, as in a free ride.</summary>
    public bool Roam { get; init; }
    public IReadOnlyList<Bystander> People { get; init; } = [];

    public StreetLayout Build()
    {
        var l = new StreetLayout(Seed, Route);
        foreach (var p in People)
        {
            var (at, facing) = Stand(p, l.Path);
            l.Modules.RemoveAll(m => (m.Module is "ped" or "ped_umbrella" || m.Module.StartsWith("dt_")) && Vector3.Distance(m.Pos, at) < .8f);
            if (!p.Loose) l.Modules.Add(new(p.Umbrella ? "ped_umbrella" : "ped", at, facing, Vector3.One, Array.IndexOf(Cast.Street, p.Who), 0, 0));
        }
        return l;
    }

    /// <summary>Where somebody's feet are, and which way they face.</summary>
    public (Vector3 At, Vector3 Facing) Stand(Bystander p, StreetPath path)
    {
        var f = path.At(p.At);
        var (sin, cos) = MathF.SinCos(p.Turn * MathF.PI / 180);
        return (f.At(p.X, Math.Abs(p.X) > Route.RoadHalf(p.At) ? StreetLayout.KerbHeight : 0), Vector3.Normalize(f.Forward * cos + f.Right * sin));
    }
}

/// <summary>What the menu shows in English. The words of the story are in script.en.txt.</summary>
public sealed record Translation(string Title, string About = "");

/// <summary>A folder with story.json (title and scenes) and script.txt (what is said and what happens). See docs/stories.md.</summary>
public sealed record Story
{
    public string Title { get; init; } = "";
    public string About { get; init; } = "";
    public string Author { get; init; } = "";
    /// <summary>Set if the story can also be played in English.</summary>
    public Translation? English { get; init; }
    /// <summary>The colours of its bus at the terminus.</summary>
    public Livery Livery { get; init; } = Livery.Green;
    /// <summary>What each speaker sounds like, for scripts/make_voices.py. 旁白 is the narrator.</summary>
    public Dictionary<string, string> Voices { get; init; } = [];
    public Dictionary<string, Scene> Scenes { get; init; } = [];
    [JsonIgnore] public string Id { get; private set; } = "";
    [JsonIgnore] public Script Script { get; private set; } = null!;
    /// <summary>script.txt, whatever language Script is in. Both have the same steps.</summary>
    [JsonIgnore] public Script Original { get; private set; } = null!;
    [JsonIgnore] public string Folder { get; private set; } = "";
    /// <summary>Every line as it is spoken, by language and then in the order of the script.</summary>
    [JsonIgnore] public IReadOnlyDictionary<VoiceLanguage, IReadOnlyList<Spoken>> Spoken { get; private set; } = new Dictionary<VoiceLanguage, IReadOnlyList<Spoken>>();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <param name="assets">The assets folder, for the names of seats and looks.</param>
    /// <param name="english">Take the English words, if the story has them.</param>
    public static Story Load(string folder, string assets, bool english = false)
    {
        string file = Path.Combine(folder, "story.json"), id = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        Story s;
        try { s = JsonSerializer.Deserialize<Story>(File.ReadAllText(file), Json) ?? throw new StoryException($"{id}/story.json is empty"); }
        catch (JsonException e) { throw new StoryException($"{id}/story.json: {e.Message}"); }
        catch (IOException e) { throw new StoryException($"{id}: {e.Message}"); }
        (s.Id, s.Folder) = (id, folder);
        var seats = Seat.Load(Path.Combine(assets, "seats.json")).Where(x => !x.Occupied).Select(x => x.Id).ToHashSet();
        var looks = Directory.GetFiles(Path.Combine(assets, "presets"), "*.json").Select(x => Path.GetFileNameWithoutExtension(x)!).ToHashSet();
        var wrong = new List<string>();
        if (string.IsNullOrWhiteSpace(s.Title)) wrong.Add("no title");
        foreach (var (name, scene) in s.Scenes)
        {
            foreach (string p in scene.Route.Problems()) wrong.Add($"scene {name}: {p}");
            if (!seats.Contains(scene.Seat)) wrong.Add($"scene {name}: no free seat {scene.Seat}");
            if (scene.Preset != null && !looks.Contains(scene.Preset)) wrong.Add($"scene {name}: no preset {scene.Preset}");
            if (scene.Rain is < 0 or > 1) wrong.Add($"scene {name}: rain goes from 0 to 1");
            if (scene.At is { } at && (at < Route.TerminusStop || at > scene.Route.Stops[^1].S)) wrong.Add($"scene {name}: at {at} is not between the first stop and the last");
            foreach (var p in scene.People)
            {
                if (!Cast.Street.Contains(p.Who)) wrong.Add($"scene {name}: nobody called {p.Who}; there are {string.Join(", ", Cast.Street)}");
                if (p.At < 0 || p.At > scene.Route.Length) wrong.Add($"scene {name}: {p.Who} stands off the street");
            }
        }
        if (wrong.Count > 0) throw new StoryException($"{id}/story.json: {string.Join("\n  ", wrong)}");
        Script Read(string name)
        {
            string path = Path.Combine(folder, name);
            return File.Exists(path) ? Script.Parse(File.ReadAllLines(path), $"{id}/{name}", s.Scenes, seats, looks) : throw new StoryException($"{id}: no {name}");
        }
        s.Script = s.Original = Read("script.txt");
        var original = s.Script.Lines;
        List<Spoken> Speaks(Script x) => [.. x.Lines.Select((l, i) => new Spoken(original[i].Speaker ?? Core.Spoken.Narrator, l.Text))];
        var spoken = new Dictionary<VoiceLanguage, IReadOnlyList<Spoken>> { [VoiceLanguage.Mandarin] = Speaks(s.Script) };
        s.Spoken = spoken;
        if (File.Exists(Path.Combine(folder, "script.yue.txt")))
        {
            var cantonese = Read("script.yue.txt");
            if (Script.Difference(s.Script, cantonese, true) is { } y) throw new StoryException($"{id}/script.yue.txt: {y}");
            spoken[VoiceLanguage.Cantonese] = Speaks(cantonese);
        }
        if (s.English is not { } e2) return File.Exists(Path.Combine(folder, "script.en.txt")) ? throw new StoryException($"{id}: script.en.txt needs \"english\": {{ \"title\": ... }} in story.json") : s;
        var translated = Read("script.en.txt");
        if (Script.Difference(s.Script, translated) is { } d) throw new StoryException($"{id}/script.en.txt: {d}");
        spoken[VoiceLanguage.English] = Speaks(translated);
        return english ? s with { Title = e2.Title, About = e2.About, Script = translated } : s;
    }
}
