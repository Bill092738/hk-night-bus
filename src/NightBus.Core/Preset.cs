using System.Text.Json;

namespace NightBus.Core;

/// <summary>Every look parameter the author tunes. Saved as JSON, blended between districts.</summary>
public sealed class Preset
{
    public float FogDensity { get; set; } = 0.018f;
    public float[] FogColor { get; set; } = [0.045f, 0.040f, 0.050f];
    /// <summary>Metres until everything has faded into the night.</summary>
    public float ViewDistance { get; set; } = 90f;
    public float GlowAmount { get; set; } = 1f;
    public float SodiumWarmth { get; set; } = 0.75f;
    public float SodiumIntensity { get; set; } = 1f;
    public float NeonIntensity { get; set; } = 1f;
    public float WindowIntensity { get; set; } = 1f;
    public float Ambient { get; set; } = 1f;
    /// <summary>The city's own light thrown back by low cloud and haze. It comes from one side, so whatever stands out of a front shows.</summary>
    public float CityGlow { get; set; } = .5f;
    public float BloomThreshold { get; set; } = 1f;
    public float BloomAmount { get; set; } = 0.6f;
    public float Wetness { get; set; } = 0.8f;
    /// <summary>How deep the stones and joints of the ground look; 0 is flat.</summary>
    public float GroundRelief { get; set; } = 1f;
    /// <summary>Shine of the wet ground between the puddles; the puddles themselves always mirror.</summary>
    public float GroundGloss { get; set; } = 1f;
    public float StreakLength { get; set; } = 1f;
    public float WaterReflection { get; set; } = 1f;
    /// <summary>How much of the weather's rain reaches this district; 1 is all of it.</summary>
    public float RainAmount { get; set; } = 1f;
    /// <summary>Visibility of falling rain, spray and splashes.</summary>
    public float RainStreaks { get; set; } = 1f;
    /// <summary>Depth of the running sheet of water on the windows.</summary>
    public float GlassWater { get; set; } = 1f;
    public float Puddles { get; set; } = 1f;
    /// <summary>Extra mist per unit of rain.</summary>
    public float RainFog { get; set; } = 0.5f;
    public float DropSize { get; set; } = 1f;
    public float CabinLight { get; set; } = 0.35f;
    /// <summary>Colour of the ceiling tubes: 0 cold white, 1 like a filament lamp.</summary>
    public float CabinWarmth { get; set; } = 0.55f;
    /// <summary>Strength of the street lights that sweep through the cabin; 1 is what the street itself gets.</summary>
    public float CabinStreetLight { get; set; } = 2.5f;
    /// <summary>How clearly the lit cabin shows in its own windows; 1 is real glass.</summary>
    public float WindowReflection { get; set; } = 1f;
    /// <summary>For the furnished room: its light against that of its map, and how much shiny things mirror.</summary>
    public float RoomBright { get; set; } = 1f;
    public float RoomReflections { get; set; } = 1f;
    public float Exposure { get; set; } = 1f;
    public float Temperature { get; set; }
    public float Contrast { get; set; } = 1.05f;
    public float Grain { get; set; } = 0.035f;
    public float Vignette { get; set; } = 0.35f;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Preset Load(string path) => JsonSerializer.Deserialize<Preset>(File.ReadAllText(path), Json)!;
    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Json) + "\n");

    public static Preset Lerp(Preset a, Preset b, float t)
    {
        var r = new Preset();
        foreach (var p in typeof(Preset).GetProperties())
        {
            if (p.PropertyType == typeof(float))
                p.SetValue(r, (float)p.GetValue(a)! + ((float)p.GetValue(b)! - (float)p.GetValue(a)!) * t);
            else if (p.PropertyType == typeof(float[]))
                p.SetValue(r, ((float[])p.GetValue(a)!).Zip((float[])p.GetValue(b)!, (x, y) => x + (y - x) * t).ToArray());
        }
        return r;
    }
}
