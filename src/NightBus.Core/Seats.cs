using System.Numerics;
using System.Text.Json;

namespace NightBus.Core;

/// <summary>Position is the seat base in bus space: x right, y up from the road, z towards the front.</summary>
public sealed record Seat(string Id, string Deck, float X, float Y, float Z, bool Window, bool Occupied, float YawLimit)
{
    public const float EyeHeight = 1.18f;
    public Vector3 Eye => new(X, Y + EyeHeight, Z + 0.05f);

    public static List<Seat> Load(string path)
        => JsonSerializer.Deserialize<List<Seat>>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
}
