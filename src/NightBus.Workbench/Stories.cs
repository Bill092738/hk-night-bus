using System.Text.Json;
using NightBus.Core;
using Route = NightBus.Core.Route;

namespace NightBus.Workbench;

public sealed record NewStory(string Title);
/// <param name="Files">Their text by name.</param>
/// <param name="Base">What each of them was when it was opened, so that nothing written by hand meanwhile is lost.</param>
public sealed record Manuscript(Dictionary<string, string> Files, Dictionary<string, string>? Base = null);

/// <summary>The text files of the stories. They stay what they are: whatever the page does can also be done in any editor.</summary>
public sealed class Stories(Repo repo)
{
    public static readonly string[] Names = ["story.json", "script.txt", "script.en.txt", "script.yue.txt"];
    private readonly HashSet<string> _seats = [.. Seat.Load(Path.Combine(repo.Assets, "seats.json")).Where(s => !s.Occupied).Select(s => s.Id)];
    private string[] Looks => [.. Directory.GetFiles(Path.Combine(repo.Assets, "presets"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal)];

    private string Folder(string id) => Path.Combine(repo.StoriesFolder, Repo.Id(id)) is var f && File.Exists(Path.Combine(f, "story.json")) ? f : throw new ArgumentException($"there is no story {id}");
    private static string Print(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16];

    public object List() => Directory.GetDirectories(repo.StoriesFolder).Where(f => File.Exists(Path.Combine(f, "story.json"))).Order(StringComparer.Ordinal).Select(f =>
    {
        string title = "";
        try { using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(f, "story.json")), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); title = d.RootElement.GetProperty("title").GetString() ?? ""; }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        return new { id = Path.GetFileName(f), title };
    });

    public object Open(string id)
    {
        string folder = Folder(id);
        var files = Names.Where(n => File.Exists(Path.Combine(folder, n))).ToDictionary(n => n, n => File.ReadAllText(Path.Combine(folder, n)));
        return new { id, files, @base = files.ToDictionary(f => f.Key, f => Print(f.Value)) };
    }

    public object Create(string id, string title)
    {
        string folder = Path.Combine(repo.StoriesFolder, Repo.Id(id));
        if (Directory.Exists(folder)) throw new ArgumentException($"there is a story {id} already");
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("no title");
        // The fixed route, so that it plays at once.
        Repo.Write(Path.Combine(folder, "story.json"), JsonSerializer.Serialize(new { title, about = "", scenes = new { night = new { seed = 28, seat = "U01A", weather = "light" } } }, RouteFile.Json) + "\n");
        Repo.Write(Path.Combine(folder, "script.txt"), $"@scene night\n@title {title.ReplaceLineEndings(" ")}\n凌晨一點，海旁總站。\n@bus go\n@wait drive\n司機：坐好。\n@end\n");
        return Open(id);
    }

    public object Keep(string id, Manuscript m)
    {
        string folder = Folder(id);
        foreach (string name in m.Files.Keys) if (!Names.Contains(name)) throw new ArgumentException($"no file {name} in a story");
        foreach (var (name, text) in m.Files)
        {
            string now = File.Exists(Path.Combine(folder, name)) ? Print(File.ReadAllText(Path.Combine(folder, name))) : "";
            if (now != (m.Base?.GetValueOrDefault(name) ?? "") && now != Print(text)) throw new ConflictException($"{name} has been changed outside the workbench; open the story again");
        }
        foreach (var (name, text) in m.Files) Repo.Write(Path.Combine(folder, name), text.ReplaceLineEndings("\n"));
        return Open(id);
    }

    /// <summary>Looks at a story as it is on the page, saved or not.</summary>
    public object Check(string id, Manuscript m)
    {
        string voices = Path.Combine(Folder(id), "voice"), work = Path.Combine(Path.GetTempPath(), $"nightbus-{Guid.NewGuid():N}"), folder = Path.Combine(work, id);
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var (name, text) in m.Files) if (Names.Contains(name)) File.WriteAllText(Path.Combine(folder, name), text);
            Story s;
            try { s = Story.Load(folder, repo.Assets); }
            catch (StoryException e) { return new { problems = Split(e.Message, id) }; }
            var r = StoryCheck.Run(s, 40);
            // Which lines nobody has recorded yet. A story without any recordings is not meant to have them.
            var silent = s.Spoken.Where(v => Directory.Exists(Path.Combine(voices, Spoken.Code(v.Key)))).ToDictionary(v => Spoken.Code(v.Key), v => v.Value.Select((x, i) => (x, i)).Where(x => !File.Exists(Path.Combine(voices, x.x.File(v.Key)))).Select(x => s.Original.Lines[x.i].Line));
            return new { problems = r.Problems.Distinct().Select(p => Words.Of(p, file: "script.txt")), notes = r.Notes.Select(p => Words.Of(p, file: "script.txt")), seconds = new[] { r.Seconds.Min, r.Seconds.Max }, silent };
        }
        finally { Directory.Delete(work, true); }
    }

    /// <summary>The message of a loader has a file and then one mistake to a line.</summary>
    private static IEnumerable<Word> Split(string message, string id)
    {
        string file = "";
        foreach (string part in message.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string text = part;
            foreach (string name in Names) if (text.StartsWith($"{id}/{name}:")) { file = name; text = text[(id.Length + name.Length + 2)..].Trim(); }
            if (text.Length > 0) yield return Words.Of(text, file);
        }
    }

    /// <summary>What a script may ask for, for the lists on the page.</summary>
    public object Vocabulary() => new
    {
        seats = _seats, looks = Looks, cast = Cast.Street, weather = Enum.GetNames<WeatherMode>().Select(x => x.ToLowerInvariant()), riders = Enum.GetNames<Riders>().Select(x => x.ToLowerInvariant()), liveries = Enum.GetNames<Livery>().Select(x => x.ToLowerInvariant()),
        things = Thing.All.Select(t => new { id = t.Id, pages = t.Pages.Select(p => p.Key) }), longestLine = Script.LongestLine, longestChoice = Script.LongestChoice, mostChoices = Script.MostChoices,
        fallback = Route.Default,
    };
}
