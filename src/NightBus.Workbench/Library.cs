using System.Buffers.Binary;
using System.Text.Encodings.Web;
using System.Text.Json;
using NightBus.Core;

namespace NightBus.Workbench;

/// <param name="Mark">fix: something is wrong with it. improve: it could be better. Empty takes the mark away.</param>
/// <param name="Priority">1 soon, 2 some time, 3 perhaps.</param>
public sealed record Review(string Mark, int Priority = 2, string Note = "", string Date = "");

/// <summary>The models and textures of the game, and which of them somebody wants to see changed: art/review.json.</summary>
public static class Library
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] Pictures = [".png", ".jpg"];
    private static readonly Lock Writing = new();

    private static SortedDictionary<string, Review> Reviews(Repo repo)
        => new((File.Exists(repo.ReviewFile) ? JsonSerializer.Deserialize<Dictionary<string, Review>>(File.ReadAllText(repo.ReviewFile), Json) : null) ?? [], StringComparer.Ordinal);

    private static string? FileOf(Repo repo, string id)
    {
        if (id.Split('/') is not [("modules" or "textures") and var kind, var name] || name.Length == 0 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-'))) return null;
        return (kind == "modules" ? [".glb"] : Pictures).Select(e => Path.Combine(repo.Assets, kind, name + e)).FirstOrDefault(File.Exists);
    }

    public static object Mark(Repo repo, string id, Review r)
    {
        if (FileOf(repo, id) == null) throw new ArgumentException($"there is no asset {id}");
        if (r.Mark is not ("" or "fix" or "improve") || r.Priority is < 1 or > 3 || r.Note.Length > 2000) throw new ArgumentException("a mark is fix or improve, with a priority from 1 to 3");
        lock (Writing)
        {
            var all = Reviews(repo);
            if (r.Mark == "") all.Remove(id); else all[id] = r with { Date = DateTime.Now.ToString("yyyy-MM-dd") };
            Repo.Write(repo.ReviewFile, JsonSerializer.Serialize(all, Json) + "\n");
            return new { review = all.GetValueOrDefault(id) };
        }
    }

    /// <summary>The names of the materials in a model: the first chunk of a .glb is JSON.</summary>
    public static string[] MaterialsOf(string file)
    {
        using var s = File.OpenRead(file);
        Span<byte> head = stackalloc byte[20];
        s.ReadExactly(head);
        var json = new byte[BinaryPrimitives.ReadInt32LittleEndian(head[12..])];
        s.ReadExactly(json);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("materials", out var m) ? [.. m.EnumerateArray().Select(x => x.GetProperty("name").GetString()!)] : [];
    }

    public static object List(Repo repo)
    {
        var reviews = Reviews(repo);
        string textures = Path.Combine(repo.Assets, "textures");
        var pictures = Directory.GetFiles(textures).Where(f => Pictures.Contains(Path.GetExtension(f))).Order(StringComparer.Ordinal).ToArray();
        var known = pictures.ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => Path.GetFileName(f));
        var modules = Directory.GetFiles(Path.Combine(repo.Assets, "modules"), "*.glb").Order(StringComparer.Ordinal).AsParallel().AsOrdered().Select(f =>
        {
            string name = Path.GetFileNameWithoutExtension(f), meta = Path.ChangeExtension(f, ".json");
            using var doc = File.Exists(meta) ? JsonDocument.Parse(File.ReadAllText(meta)) : null;
            JsonElement? Get(string p) => doc?.RootElement.TryGetProperty(p, out var v) == true ? v : null;
            var materials = MaterialsOf(f); string type = Get("type")?.GetString() ?? "";
            return new
            {
                id = "modules/" + name, name, file = $"modules/{name}.glb", bytes = new FileInfo(f).Length,
                type, tier = Get("tier")?.GetString() ?? "", triangles = Get("triangles")?.GetInt32() ?? 0,
                tags = Get("tags")?.EnumerateArray().Select(t => t.GetString()!).ToArray() ?? [], size = Get("size")?.EnumerateArray().Select(t => t.GetSingle()).ToArray() ?? [],
                // Which texture each material of it takes, null for a plain colour. Vehicles and things in the bag have sheets the game lays over them.
                materials = materials.ToDictionary(m => m, m => Materials.Of(m) is var (tech, tex) && known.TryGetValue(tex, out string? file) && !(type is "vehicle" or "item" && tech == "Surface") ? new { tech, file = (string?)file } : new { tech, file = (string?)null }),
                review = reviews.GetValueOrDefault("modules/" + name),
            };
        }).ToArray();
        var users = modules.SelectMany(m => m.materials.Values.Where(v => v.file != null).Select(v => (v.file, m.name))).Distinct().ToLookup(x => x.file!, x => x.name);
        // file(;file)*,source,author,license,date,notes
        var licences = File.ReadAllLines(Path.Combine(repo.Assets, "LICENSES.csv")).Skip(1).Select(x => x.Split(',', 6)).Where(x => x.Length >= 4)
            .SelectMany(x => x[0].Split(';').Select(f => (File: Path.GetFileName(f), Row: new { source = x[1], author = x[2], license = x[3] }))).GroupBy(x => x.File).ToDictionary(g => g.Key, g => g.First().Row);
        return new
        {
            modules,
            textures = pictures.Select(f => new { id = "textures/" + Path.GetFileNameWithoutExtension(f), name = Path.GetFileNameWithoutExtension(f), file = "textures/" + Path.GetFileName(f), bytes = new FileInfo(f).Length, users = users[Path.GetFileName(f)], licence = licences.GetValueOrDefault(Path.GetFileName(f)), review = reviews.GetValueOrDefault("textures/" + Path.GetFileNameWithoutExtension(f)) }),
        };
    }
}
