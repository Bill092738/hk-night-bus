using System.Text.Json;
using System.Text.Json.Serialization;

namespace NightBus.Core;

/// <summary>A route somebody has laid out in the workbench: routes/ID.json. The seed fills it with houses, as in a scene of a story.</summary>
public sealed record RouteFile(string Name, ulong Seed, Route Route)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, WriteIndented = true, Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static RouteFile Load(string file) => JsonSerializer.Deserialize<RouteFile>(File.ReadAllText(file), Json) is { Route: not null } r ? r : throw new JsonException("no route in it");
}

/// <summary>What the workbench asks of the game window it has opened, one line of JSON each: a place in a street, or a line of a story.</summary>
/// <param name="Line">Of script.txt, counted from 1; 0 is the beginning.</param>
/// <param name="Eye">Metres along, right of the middle, up.</param>
public sealed record PreviewOrder(string? Story = null, int Line = 0, ulong Seed = 1234, Route? Route = null, float? At = null, float[]? Eye = null, float Yaw = 0, bool English = false);
