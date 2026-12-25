namespace NightBus.Core;

public enum WeatherMode { Auto, Clear, Light, Moderate, Heavy, Storm }

/// <summary>
/// One number, Rain, drives everything; the slower quantities follow it at their own pace. The street stays wet
/// and the puddles stay full long after the rain eases. The same seed always gives the same weather.
/// </summary>
public sealed class Weather
{
    /// <summary>Automatic weather drifts between these, with a cloudburst now and then.</summary>
    public const float Low = .55f, High = .90f;
    private const float Swell = 14, BurstEvery = 75;

    private readonly ulong _seed;
    private double _clock;
    private WeatherMode _mode;

    public Weather(ulong seed, WeatherMode mode = WeatherMode.Auto) { _seed = seed; _mode = mode; Settle(); }

    public WeatherMode Mode { get => _mode; set { _mode = value; Fixed = null; } }
    /// <summary>Set to hold the rain at any strength, 0 to 1, whatever the mode.</summary>
    public float? Fixed { get; set; }

    /// <summary>Rain falling now, 0 to 1.</summary>
    public float Rain { get; private set; }
    /// <summary>Water film on the ground.</summary>
    public float Wet { get; private set; }
    /// <summary>Standing water.</summary>
    public float Puddles { get; private set; }
    /// <summary>Water on the bus windows.</summary>
    public float Glass { get; private set; }
    /// <summary>
    /// Accumulated travel of the runs on the windows. Shaders must animate from this, never from time multiplied
    /// by a rate: when the rate changes, that product jumps.
    /// </summary>
    public float GlassFlow { get; private set; }

    public float Target => Fixed ?? Mode switch
    {
        WeatherMode.Clear => 0, WeatherMode.Light => .25f, WeatherMode.Moderate => .5f, WeatherMode.Heavy => .75f, WeatherMode.Storm => 1,
        _ => Forecast(_clock),
    };

    /// <summary>Jump to the settled state for the current target, so a ride starts on a wet street.</summary>
    public void Settle()
    {
        Rain = Glass = Target;
        (Wet, Puddles) = (WetFor(Rain), PuddlesFor(Rain));
    }

    public void Update(float dt, float busSpeed)
    {
        _clock += dt;
        Rain = Ease(Rain, Target, dt, 4, 6);
        Wet = Ease(Wet, WetFor(Rain), dt, 8, 90);
        Puddles = Ease(Puddles, PuddlesFor(Rain), dt, 45, 150);
        Glass = Ease(Glass, Rain, dt, 3, 18);
        GlassFlow += dt * (.35f + .9f * Glass + .05f * busSpeed);
    }

    private static float WetFor(float rain) => Math.Clamp(rain * 4, 0, 1);
    private static float PuddlesFor(float rain) => Math.Clamp(rain * 1.05f, 0, 1);

    private static float Ease(float now, float to, float dt, float rise, float fall)
        => to + (now - to) * MathF.Exp(-dt / (to > now ? rise : fall));

    private float Forecast(double t)
    {
        double u = t / Swell;
        int i = (int)u;
        float f = Smooth((float)(u - i));
        float At(int k) => Rand.For(_seed, Layer.Weather, k).Unit();
        float rain = Low + (High - Low) * (At(i) + (At(i + 1) - At(i)) * f);
        // Roughly every other window holds one burst of about 20 seconds.
        int w = (int)(t / BurstEvery);
        var r = Rand.For(_seed, Layer.Weather, w, 1);
        if (!r.Percent(55)) return rain;
        float into = (float)(t - w * BurstEvery) - r.Int(5, 45);
        float burst = Smooth(Math.Clamp(into / 5, 0, 1)) * Smooth(Math.Clamp((24 - into) / 7, 0, 1));
        return rain + (1 - rain) * burst;
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
}
