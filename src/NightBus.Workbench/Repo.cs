using System.Text.RegularExpressions;
using NightBus.Core;
using Route = NightBus.Core.Route;

namespace NightBus.Workbench;

/// <summary>Somebody else has changed the file in the meantime.</summary>
public sealed class ConflictException(string message) : IOException(message);

public static class Guard
{
    public static bool Allows(string? host, string method, string? header, int port)
        => (host == $"localhost:{port}" || host == $"127.0.0.1:{port}") && (method is "GET" or "HEAD" || header == "1");
}

/// <summary>The files of the repo the workbench may read, and the few places it writes to: routes/, stories/ and art/review.json.</summary>
public sealed partial class Repo(string root)
{
    public string Root => root;
    public string Assets => Path.Combine(root, "assets");
    public string Web => Path.Combine(root, "src", "NightBus.Workbench", "web");
    public string RoutesFolder => Path.Combine(root, "routes");
    public string StoriesFolder => Path.Combine(root, "stories");
    public string ReviewFile => Path.Combine(root, "art", "review.json");

    public static Repo Find()
    {
        foreach (string from in (string[])[Directory.GetCurrentDirectory(), AppContext.BaseDirectory])
            for (var d = new DirectoryInfo(from); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "NightBus.slnx"))) return new(d.FullName);
        throw new DirectoryNotFoundException("run it inside the repo");
    }

    /// <summary>A name that is a file name everywhere and leads nowhere else.</summary>
    public static string Id(string id) => Plain().IsMatch(id) ? id : throw new ArgumentException($"{id}: a name has 1 to 40 small letters, digits and hyphens");
    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$")] private static partial Regex Plain();

    /// <summary>Whole or not at all.</summary>
    public static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".new", text.ReplaceLineEndings("\n"));
        File.Move(file + ".new", file, true);
    }

    public object Routes() => Directory.Exists(RoutesFolder)
        ? Directory.GetFiles(RoutesFolder, "*.json").Order(StringComparer.Ordinal).Select(f =>
        {
            string id = Path.GetFileNameWithoutExtension(f);
            try { var r = RouteFile.Load(f); return (object)new { id, name = r.Name, seed = r.Seed, route = r.Route }; }
            catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { return new { id, error = Words.Of(e.Message) }; }
        }).ToArray()
        : [];

    public object KeepRoute(string id, RouteFile r)
    {
        // An unfinished route may be kept; the list of what is wrong with it stays on the page.
        Write(Path.Combine(RoutesFolder, Id(id) + ".json"), System.Text.Json.JsonSerializer.Serialize(r, RouteFile.Json) + "\n");
        return new { id };
    }
}
