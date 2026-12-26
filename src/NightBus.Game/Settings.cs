using System.Text.Json;
using System.Text.Json.Serialization;
using NightBus.Core;

namespace NightBus.Game;

[JsonConverter(typeof(JsonStringEnumConverter<HintPlace>))]
public enum HintPlace { Bottom, Top, Off }

/// <summary>What belongs to the player and their computer rather than to the look of the game.</summary>
public sealed class Settings
{
    public const float Min = .6f, Max = 1.8f;
    public static readonly float[] Scales = [.5f, .75f, 1, 1.25f, 1.5f, 2];
    /// <summary>0 follows the screen.</summary>
    public static readonly int[] Rates = [0, 60, 30, 24];
    /// <summary>Low, medium, high (the default) and highest.</summary>
    public static readonly (float Scale, int Mirrors, bool Shadows, int Rain)[] Levels = [(.5f, 0, false, 0), (1, 1, true, 1), (1.5f, 2, true, 2), (2, 2, true, 2)];

    public bool English { get; set; }
    /// <summary>What the people on the bus speak, whatever the language of the text.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<VoiceLanguage>))] public VoiceLanguage Voice { get; set; }
    /// <summary>Loudness of the voices and of everything else, 0 to 10.</summary>
    public int VoiceVolume { get; set; } = 8;
    public int SoundVolume { get; set; } = 7;
    public float Gamma { get; set; } = 1;
    /// <summary>Pixels drawn per pixel shown, each way.</summary>
    public float Scale { get; set; } = 1.5f;
    /// <summary>The cabin seen in its windows: 0 off, 1 coarse, 2 fine.</summary>
    public int Mirrors { get; set; } = 2;
    /// <summary>Shadows that sweep through the bus as it passes lights.</summary>
    public bool Shadows { get; set; } = true;
    /// <summary>Drops in the air: 0 few, 1 some, 2 all.</summary>
    public int Rain { get; set; } = 2;
    public int Fps { get; set; }
    public bool Fullscreen { get; set; }
    public HintPlace Hints { get; set; }
    /// <summary>The white dot in the middle.</summary>
    public bool Dot { get; set; } = true;
    /// <summary>The picture sways with every step while walking to another seat.</summary>
    public bool Bobbing { get; set; } = true;

    /// <summary>Which of the levels this is, or -1.</summary>
    [JsonIgnore] public int Level
    {
        get => Array.IndexOf(Levels, (Scale, Mirrors, Shadows, Rain));
        set => (Scale, Mirrors, Shadows, Rain) = Levels[value];
    }

    /// <summary>~/.config/hk-night-bus on Linux, %APPDATA%\hk-night-bus on Windows, ~/Library/Application Support/hk-night-bus on a Mac. Saves are in it too.</summary>
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "hk-night-bus");
    private static string File => Path.Combine(Folder, "settings.json");

    /// <summary>Null on the very first start.</summary>
    public static Settings? Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File));
            if (s == null) return null;
            // The file may have been edited by hand.
            s.Gamma = float.IsFinite(s.Gamma) ? Math.Clamp(s.Gamma, Min, Max) : 1;
            s.Scale = float.IsFinite(s.Scale) ? Math.Clamp(s.Scale, .25f, 2) : 1.5f;
            (s.Mirrors, s.Rain) = (Math.Clamp(s.Mirrors, 0, 2), Math.Clamp(s.Rain, 0, 2));
            (s.VoiceVolume, s.SoundVolume) = (Math.Clamp(s.VoiceVolume, 0, 10), Math.Clamp(s.SoundVolume, 0, 10));
            if (!Enum.IsDefined(s.Voice)) s.Voice = VoiceLanguage.Cantonese;
            if (!Rates.Contains(s.Fps)) s.Fps = 0;
            if (!Enum.IsDefined(s.Hints)) s.Hints = HintPlace.Bottom;
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public Settings Copy() => (Settings)MemberwiseClone();

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            System.IO.File.WriteAllText(File + ".new", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }) + "\n");
            System.IO.File.Move(File + ".new", File, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"settings not saved: {e.Message}"); }
    }
}
