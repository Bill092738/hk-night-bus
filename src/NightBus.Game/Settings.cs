using System.Text.Json;

namespace NightBus.Game;

/// <summary>What belongs to the player's own screen rather than to the look of the game.</summary>
public sealed class Settings
{
    public const float Min = .6f, Max = 1.8f;
    public float Gamma { get; set; } = 1;

    private static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "hk-night-bus", "settings.json");

    /// <summary>Null on the very first start.</summary>
    public static Settings? Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File));
            if (s != null) s.Gamma = float.IsFinite(s.Gamma) ? Math.Clamp(s.Gamma, Min, Max) : 1;
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this) + "\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"settings not saved: {e.Message}"); }
    }
}
