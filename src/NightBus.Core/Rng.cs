namespace NightBus.Core;

/// <summary>Integer-only hashing. Never HashCode.Combine: that is randomised per process.</summary>
public static class Hash
{
    public static ulong Mix(ulong x)
    {
        unchecked
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }

    public static ulong Of(ulong seed, Layer layer, int x, int y = 0)
        => Mix(Mix(Mix(seed) ^ (ulong)layer) ^ ((ulong)(uint)x << 32 | (uint)y));
}

/// <summary>Each generator layer draws from its own stream, so changing one leaves the others alone.</summary>
public enum Layer { Path = 1, Plot = 2, Facade = 3, Sign = 4, Lamp = 5, Prop = 6, Wire = 7, Skyline = 8, Junction = 9, Clutter = 10, Weather = 11, Shop = 12, Person = 13, Route = 14, Detail = 15, Highway = 16, Bridge = 17, Lane = 18 }

/// <summary>Small deterministic stream. Structural decisions use the integer methods only.</summary>
public struct Rand(ulong state)
{
    private ulong _s = state;

    public static Rand For(ulong seed, Layer layer, int x, int y = 0) => new(Hash.Of(seed, layer, x, y));

    public ulong Next() { unchecked { _s += 0x9E3779B97F4A7C15UL; } return Hash.Mix(_s); }

    /// <summary>Inclusive on both ends.</summary>
    public int Int(int min, int max) => min + (int)(Next() % (ulong)(max - min + 1));

    public bool Percent(int p) => Int(0, 99) < p;

    public T Pick<T>(IReadOnlyList<T> items) => items[Int(0, items.Count - 1)];

    /// <summary>For cosmetics and positions; quantised to 1/1024 so it converts exactly.</summary>
    public float Unit() => Int(0, 1023) / 1024f;

    public float Range(float a, float b) => a + (b - a) * Unit();
}
