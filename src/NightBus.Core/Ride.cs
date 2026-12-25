namespace NightBus.Core;

/// <summary>The bus along the street: pull away, cruise slower in the walled block, stop at the end.</summary>
public sealed class Ride
{
    public const float FadeSeconds = 2.5f;
    private const float Accel = 0.9f, Creep = 0.4f;

    public float S { get; private set; } = StreetLayout.RideFrom;
    public float Speed { get; private set; }
    public float Clock { get; private set; }
    public bool Paused { get; set; }
    /// <summary>Counts up once the bus has stopped at the end; the game changes seed when it passes FadeSeconds.</summary>
    public float Ended { get; private set; }

    public float Fade => Math.Clamp(Clock / FadeSeconds, 0, 1) * Math.Clamp(1 - Ended / FadeSeconds, 0, 1);

    public static float CruiseAt(float s) => 6.4f - 1.0f * StreetLayout.WalledBlend(s);

    /// <summary>Jump to a point already at cruising speed, for screenshots and clips.</summary>
    public void Start(float s)
    {
        S = Math.Clamp(s, StreetLayout.RideFrom, StreetLayout.RideTo);
        Speed = CruiseAt(S);
        Clock = FadeSeconds;
        Ended = 0;
    }

    public void Update(float dt)
    {
        Clock += dt;
        float left = StreetLayout.RideTo - S;
        float target = Paused ? 0 : Math.Min(CruiseAt(S), MathF.Sqrt(2 * Accel * Math.Max(left, 0)) + Creep);
        if (left <= 0) target = Speed = 0;
        Speed += Math.Clamp(target - Speed, -2.2f * dt, Accel * dt);
        S = Math.Min(S + Speed * dt, StreetLayout.RideTo);
        if (S >= StreetLayout.RideTo) Ended += dt;
    }
}
