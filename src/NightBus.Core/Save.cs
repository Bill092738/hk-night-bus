using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NightBus.Core;

/// <summary>Everything about a ride that the route and the clock do not already say.</summary>
public sealed record RideState(float S, float Speed, float Clock, RidePhase Phase, int NextStop, float Doors, float Dwell, bool Paused, bool Committed);

/// <summary>Where the player is and what the script has done to the picture. Angles in degrees.</summary>
public sealed record StageState
{
    public string Seat { get; init; } = "U01A";
    public WeatherMode Weather { get; init; }
    public float? Rain { get; init; }
    public string? Preset { get; init; }
    public bool Outside { get; init; }
    /// <summary>Standing in the street: metres along, right of the middle, up.</summary>
    public float[]? Street { get; init; }
    public float LookRight { get; init; }
    public float LookUp { get; init; }
    /// <summary>The passengers of the upper deck, if the script has done something to them.</summary>
    public Riders? Riders { get; init; }
    /// <summary>Bystanders the script has taken away.</summary>
    public List<string>? Vanished { get; init; }
    /// <summary>What a script has put into the bag, and the page it shows.</summary>
    public Dictionary<string, string>? Bag { get; init; }
    /// <summary>The script has faded the picture to black.</summary>
    public bool Dark { get; init; }
}

/// <summary>A line read or, with an option, a choice taken; the text of a choice is there for people who read the file.</summary>
public sealed record Entry(int Step, int? Option = null, string? Text = null);

/// <summary>Once through a story, to the end.</summary>
public sealed record Ending(DateTimeOffset At, IReadOnlyList<Entry> Choices);

/// <summary>Where a story stands. Text is the line in script.txt, to find the place again if the script has been changed since.</summary>
public sealed record StoryProgress
{
    public string Scene { get; init; } = "";
    public int Step { get; init; }
    public string Text { get; init; } = "";
    /// <summary>Tells whether the script is still the same.</summary>
    public string Script { get; init; } = "";
    public Dictionary<string, int> Counters { get; init; } = [];
    /// <summary>All that was read and chosen, in order. The game writes its log from this, in whatever language is set.</summary>
    public List<Entry> History { get; init; } = [];
    [JsonIgnore] public IEnumerable<Entry> Choices => History.Where(e => e.Option != null);

    public static StoryProgress From(Story story, Bookmark b)
    {
        var steps = story.Original.Steps;
        return new()
        {
            Scene = b.Scene, Step = b.Step, Text = b.Step < steps.Count ? Save.Words(steps[b.Step]) : "", Script = story.Original.Fingerprint, Counters = new(b.Counters),
            History = [.. b.History.Select(h => new Entry(h.Step, h.Option, h.Option is { } o && steps[h.Step] is Choose c ? c.Options[o].Text : null))],
        };
    }
}

/// <summary>
/// One save: a story, or the free ride. The file is meant to be read and, if need be, mended by hand; docs/saves.md
/// describes it. Version goes up when old files can no longer be read as they are.
/// </summary>
public sealed record Save
{
    public const int Current = 1;
    public int Version { get; init; } = Current;
    public DateTimeOffset Saved { get; init; }
    /// <summary>Null for the free ride.</summary>
    public string? Story { get; init; }
    /// <summary>Which street, on a free ride.</summary>
    public ulong? Seed { get; init; }
    /// <summary>Null when a story has been finished and not begun again.</summary>
    public StoryProgress? Progress { get; init; }
    public StageState? Stage { get; init; }
    public RideState? Ride { get; init; }
    public List<Ending> Endings { get; init; } = [];

    [JsonIgnore] public bool CanGoOn => Stage != null && Ride != null && (Progress != null || Story == null && Seed != null);

    /// <summary>The place in the story, in the script as it is now. Null means that nothing in the save still fits: begin at the start.</summary>
    public Bookmark? Find(Story story)
    {
        if (Progress is not { } p) return null;
        var steps = story.Original.Steps;
        bool same = p.Script == story.Original.Fingerprint && p.Step >= 0 && p.Step <= steps.Count;
        if (same && story.Scenes.ContainsKey(p.Scene)) return new(p.Scene, p.Step, p.Counters, [.. p.History.Select(e => new Passed(e.Step, e.Option))]);
        // The script has changed. The same words in the same scene, or else the start of that scene.
        string scene = "";
        int? line = null, start = null;
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i] is Direct { Name: "scene" } d) scene = d.Args[0];
            if (scene != p.Scene || steps[i] is Direct { Name: "scene" }) continue;
            start ??= i;
            if (p.Text != "" && Words(steps[i]) == p.Text && (line == null || Math.Abs(i - p.Step) < Math.Abs(line.Value - p.Step))) line = i;
        }
        return (line ?? start) is { } at ? new(p.Scene, at, p.Counters, []) : null;
    }

    /// <summary>What identifies a step to a reader.</summary>
    public static string Words(Step s) => s switch { Say x => x.Speaker == null ? x.Text : $"{x.Speaker}：{x.Text}", Choose c => string.Join(" / ", c.Options.Select(o => o.Text)), _ => "" };
}

/// <summary>Reads and writes saves, one file each. Writing is done beside the old file and then put in its place, so a power cut costs a line at most.</summary>
public sealed class SaveFolder(string folder)
{
    public const string RideName = "ride";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Converters = { new JsonStringEnumConverter() },
    };

    public string Folder => folder;
    private string File(string name) => Path.Combine(folder, name + ".json");
    public static string NameOf(Save s) => s.Story == null ? RideName : "story-" + s.Story;

    /// <summary>Null if there is none that can be read. A damaged file is put aside as .bad, never thrown away; one from a newer game is left alone.</summary>
    public Save? Load(string name, Action<string>? complain = null)
    {
        string file = File(name);
        if (!System.IO.File.Exists(file)) return null;
        try
        {
            var s = JsonSerializer.Deserialize<Save>(System.IO.File.ReadAllText(file), Json) ?? throw new JsonException("empty");
            if (s.Version > Save.Current) { complain?.Invoke($"{file} was written by a newer version of the game"); return null; }
            if (s.Stage?.Street is { Length: not 3 }) throw new JsonException("street needs three numbers");
            return s;
        }
        catch (JsonException e)
        {
            complain?.Invoke($"{file} cannot be read and is kept as .bad: {e.Message}");
            try { System.IO.File.Move(file, file + ".bad", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { complain?.Invoke($"{file}: {e.Message}"); }
        return null;
    }

    /// <summary>False if it could not be written. Does not overwrite the save of a newer game.</summary>
    public bool Store(Save s, Action<string>? complain = null)
    {
        string file = File(NameOf(s));
        try
        {
            Directory.CreateDirectory(folder);
            if (_foreign.Contains(file)) return false;
            if (!_known.Contains(file) && System.IO.File.Exists(file) && Newer(file)) { _foreign.Add(file); complain?.Invoke($"{file} belongs to a newer version of the game; nothing is saved over it"); return false; }
            _known.Add(file);
            System.IO.File.WriteAllText(file + ".new", JsonSerializer.Serialize(s, Json) + "\n");
            System.IO.File.Move(file + ".new", file, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { complain?.Invoke($"not saved: {e.Message}"); return false; }
    }

    private readonly HashSet<string> _known = [], _foreign = [];
    private static bool Newer(string file)
    {
        try { return JsonDocument.Parse(System.IO.File.ReadAllText(file)).RootElement.TryGetProperty("version", out var v) && v.TryGetInt32(out int n) && n > Save.Current; }
        catch (JsonException) { return false; }
    }
}
