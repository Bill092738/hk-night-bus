namespace NightBus.Core;

/// <summary>Where the ears are and what goes on around them.</summary>
public readonly record struct Hearing(bool Inside, bool UpperDeck, float Rain, float Wet, float Speed, float Doors, bool Storm)
{
    /// <summary>In a parked taxi: an engine somewhere outside, and the roof close above.</summary>
    public bool Taxi { get; init; }
    /// <summary>On the way up to a room behind thick walls and shut windows: 0 is still the street, and at 1, in the room, the night is hardly more
    /// than a breath. Doors is then the door of the room.</summary>
    public float Muffled { get; init; }
    /// <summary>The window of that room, 0 shut to 1 wide open: some of the rain comes back, never all of it.</summary>
    public float Window { get; init; }
    public Hearing Outdoors => this with { Muffled = 0, Inside = false };
}

/// <summary>How loud, how muffled and how fast each loop plays, and when the single sounds are due. No sound is made here.</summary>
public static class Soundscape
{
    public readonly record struct Level(float Gain, float Cut = 20000, float Speed = 1);

    /// <summary>From one level to another in steps the ear finds even, so that nothing jumps on the way.</summary>
    private static Level Between(Level a, Level b, float t)
    {
        float Even(float x, float y) => x <= 0 || y <= 0 ? float.Lerp(x, y, t) : x * MathF.Pow(y / x, t);
        return new(Even(a.Gain, b.Gain), Even(a.Cut, b.Cut), float.Lerp(a.Speed, b.Speed, t));
    }

    /// <summary>Rain on the street: behind glass until the doors open.</summary>
    public static Level Street(Hearing h)
    {
        if (h.Muffled > 0) return Between(Street(h.Outdoors), new(MathF.Pow(h.Rain, .7f) * float.Lerp(float.Lerp(.030f, .055f, h.Doors), .19f, h.Window), float.Lerp(float.Lerp(1500, 2400, h.Doors), 7500, h.Window)), h.Muffled);
        float open = h.Inside ? h.Doors * (h.UpperDeck ? .35f : 1) : 1;
        return new(MathF.Pow(h.Rain, .7f) * float.Lerp(.30f, .85f, open), float.Lerp(700, 20000, open * open));
    }

    /// <summary>Rain on the roof, right above the upper deck.</summary>
    public static Level Roof(Hearing h) => new(h.Inside && h.Muffled == 0 ? MathF.Pow(h.Rain, .8f) * (h.UpperDeck ? .85f : h.Taxi ? .70f : .22f) : 0, h.UpperDeck ? 20000 : h.Taxi ? 9000 : 1500);

    /// <summary>The night when it is not raining over it.</summary>
    public static Level City(Hearing h) => h.Muffled > 0 ? Between(City(h.Outdoors), new((1 - .7f * h.Rain) * float.Lerp(.05f, .26f, h.Window), float.Lerp(900, 5000, h.Window)), h.Muffled) : new((1 - .7f * h.Rain) * (h.Inside ? .35f + .35f * h.Doors : .8f), h.Inside ? float.Lerp(900, 12000, h.Doors) : 20000);

    /// <summary>The same for single sounds.</summary>
    public static float Muffle(Hearing h, float outside, float room) => Between(new(outside), new(room), h.Muffled).Gain;

    private static readonly float[] Gears = [0, 1.9f, 3.6f, 5.4f, 8.1f, 11.8f];

    /// <summary>Engine speed against idling: climbs through each gear and drops at the change.</summary>
    public static float Revs(float speed)
    {
        if (speed < .05f) return 1;
        int g = 0;
        while (g + 1 < Gears.Length && speed >= Gears[g + 1]) g++;
        float to = g + 1 < Gears.Length ? Gears[g + 1] : Highway.Limit + .6f, k = Math.Clamp((speed - Gears[g]) / (to - Gears[g]), 0, 1);
        return (g == 0 ? 1 : 1.12f) + (g == 0 ? .42f : .30f) * k;
    }

    /// <summary>The engine sits at the back of the lower deck.</summary>
    public static Level Engine(Hearing h)
    {
        if (h.Muffled > 0) return new(0, 900, .9f);
        if (h.Taxi) return new(.10f, 900, .9f);
        float r = Revs(h.Speed), work = Math.Clamp(h.Speed / 3, 0, 1);
        return new((h.UpperDeck ? .36f : .55f) * (h.Inside ? 1 : 0) * (.75f + .35f * work), h.UpperDeck ? 1800 : 6000, r);
    }
    public static Level EngineOutside(Hearing h, float metres) => h.Muffled > 0 ? Between(EngineOutside(h.Outdoors, metres), new(.01f, 1200, Revs(h.Speed)), h.Muffled) : new(h.Inside ? .10f * h.Doors : 2.2f / (3 + Math.Max(0, metres - 4)), h.Inside ? 1200 : 20000, Revs(h.Speed));

    public enum Knock { Red, Green, Flashing }

    /// <summary>What the box at the crossing says: fast knocks for the green man, slower ones while he flashes, a few for red.</summary>
    public static Knock Knocks(float phase) => Signals.On(Lens.PedRed, phase) ? Knock.Red : phase < Signals.PedFlashFrom ? Knock.Green : Knock.Flashing;

    /// <summary>Somebody presses the bell before most stops, always the same ones on the same street.</summary>
    public static bool Rings(ulong seed, int stop) => Rand.For(seed, Layer.Weather, stop, 77).Percent(70);
    public const float BellDistance = 48;
}
