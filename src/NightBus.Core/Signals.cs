namespace NightBus.Core;

/// <summary>Lamps in the order the module materials name them; the shader multiplies each lens by its state.</summary>
public enum Lens { MainRed, MainAmber, MainGreen, SideRed, SideAmber, SideGreen, PedRed, PedGreen }

/// <summary>Fixed-time control: green, amber, red, then red with amber. The green man flashes before he goes out.</summary>
public static class Signals
{
    public const float Cycle = 48, MainGreen = 20, Amber = 3, AllRed = 2, SideFrom = 25, SideTo = 41, RedAmberFrom = 46;
    public const float PedFlashFrom = 35;
    private const float PedTo = PedFlashFrom, PedFlashTo = 41;

    public static float Phase(float clock, float offset) => ((clock + offset) % Cycle + Cycle) % Cycle;

    public static bool MainMayGo(float phase) => phase < MainGreen;
    public static bool SideMayGo(float phase) => phase is >= SideFrom and < SideTo;

    public const float WalkSpeed = 1.25f, WalkDistance = 6;
    public const int Walkers = 6;

    /// <summary>
    /// Where a walker is on the crossing: 0 left kerb, 1 right kerb. They set off a little after the green man
    /// appears and come back the other way next time round, so nobody ever jumps.
    /// </summary>
    public static float WalkerAt(float clock, float offset, int walker)
    {
        int round = (int)MathF.Floor((clock + offset) / Cycle);
        float t = Phase(clock, offset) - SideFrom - 1.5f - walker * .45f;
        float gone = Math.Clamp(t * WalkSpeed / WalkDistance, 0, 1);
        return ((round + walker) & 1) == 0 ? gone : 1 - gone;
    }

    public static bool On(Lens lens, float t) => lens switch
    {
        Lens.MainGreen => t < MainGreen,
        Lens.MainAmber => t is >= MainGreen and < MainGreen + Amber || t >= RedAmberFrom,
        Lens.MainRed => t >= MainGreen + Amber,
        Lens.SideGreen => SideMayGo(t),
        Lens.SideAmber => t is >= SideTo and < SideTo + Amber || t is >= SideFrom - 2 and < SideFrom,
        Lens.SideRed => t < SideFrom || t >= SideTo + Amber,
        Lens.PedGreen => t is >= SideFrom and < PedTo || t is >= PedTo and < PedFlashTo && t * 2 % 1 < .5f,
        _ => t is < SideFrom or >= PedFlashTo,
    };
}
