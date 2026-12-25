namespace NightBus.Core;

/// <summary>
/// What the front of one building does above its shops: which module every bay repeats, how far each bay stands out or
/// back, where the top floors step back, and what hangs on it. docs/references.md says what this follows.
/// </summary>
public sealed class Facade
{
    public enum Kind { Plain, Balconies, Oriels, LightWell, Jutting, Ribbon, StairTower }

    public Kind Style { get; private init; }
    /// <summary>Per bay: the module of its floors, and metres before (or, below 0, behind) the street wall.</summary>
    public string[] Column { get; private init; } = [];
    public float[] Out { get; private init; } = [];
    /// <summary>Floors from this one up stand Back metres behind the wall. Equal to the number of floors if none do.</summary>
    public int StepFrom { get; private init; }
    public const float Back = 1.9f;
    public bool Canopy { get; private init; }
    /// <summary>The bay with the fire escape, or -1.</summary>
    public int Escape { get; private init; } = -1;
    /// <summary>Every other floor of a balcony front is a plain one, shifted from bay to bay.</summary>
    public bool Staggered { get; private init; }

    private static readonly string[] Plains = ["tl_floor_a", "tl_floor_b", "tl_floor_c"];

    /// <param name="flank">The side of a corner building: nothing may cut into it.</param>
    public static Facade Of(ref Rand r, int bays, int floors, bool flank)
    {
        int n = r.Int(0, 99);
        // Narrow towers are mostly about their light well and what juts out beside it.
        var kind = floors > 10
            ? n < 45 ? Kind.LightWell : n < 70 ? Kind.Jutting : n < 88 ? Kind.Balconies : Kind.StairTower
            : n < 14 ? Kind.Plain : n < 32 ? Kind.Balconies : n < 45 ? Kind.Oriels : n < 63 ? Kind.LightWell : n < 80 ? Kind.Jutting : n < 90 ? Kind.Ribbon : Kind.StairTower;
        if (flank && kind is Kind.LightWell or Kind.StairTower) kind = r.Percent(50) ? Kind.Plain : Kind.Balconies;
        string main = r.Pick(Plains);
        var column = Enumerable.Repeat(main, bays).ToArray();
        var dist = new float[bays];
        int middle = bays == 2 ? r.Int(0, 1) : bays / 2 - (bays % 2 == 0 && r.Percent(50) ? 1 : 0);
        switch (kind)
        {
            case Kind.Balconies:
                bool all = r.Percent(55);
                for (int b = 0; b < bays; b++) if (all || b != middle) column[b] = "tl_floor_d";
                break;
            case Kind.Oriels:
                for (int b = 0; b < bays; b++) if ((b + middle) % 2 == 1 || bays == 2 && b == middle) column[b] = "tl_oriel";
                break;
            case Kind.LightWell:
                for (int b = 0; b < bays; b++) dist[b] = b == middle ? -r.Int(12, 18) * .1f : r.Percent(50) ? .45f : 0;
                column[middle] = "tl_floor_f";
                break;
            case Kind.Jutting:
                for (int b = 0; b < bays; b++) if (b != middle || bays == 2 && r.Percent(35)) { dist[b] = r.Int(6, 10) * .1f; if (column[b] == "tl_floor_b") column[b] = "tl_floor_c"; }
                break;
            case Kind.Ribbon:
                Array.Fill(column, "tl_floor_e");
                break;
            case Kind.StairTower:
                column[middle] = "tl_stair_tower";
                dist[middle] = r.Percent(50) ? .3f : 0;
                break;
        }
        int step = !flank && floors > 4 && r.Percent(38) ? floors - r.Int(1, 2) : floors;
        int escape = -1;
        if (kind is Kind.Plain or Kind.LightWell && floors < 11 && r.Percent(kind == Kind.Plain ? 55 : 22)) escape = Array.FindIndex(dist, d => d == 0);
        if (escape >= 0) column[escape] = r.Percent(50) ? "tl_floor_a" : "tl_floor_c";
        return new() { Style = kind, Column = column, Out = dist, StepFrom = step, Canopy = r.Percent(45), Escape = escape, Staggered = kind == Kind.Balconies && r.Percent(30) };
    }

    public string Module(int floor, int bay) => Staggered && Column[bay] == "tl_floor_d" && (floor + bay) % 2 == 1 ? "tl_floor_c" : Column[bay];
    public float OutAt(int floor, int bay) => floor >= StepFrom ? -Back : Out[bay];

    /// <summary>How far anything of a bay reaches over the pavement.</summary>
    public float Reach(int bay) => Math.Max(0, Out[bay]) + (bay == Escape ? 1.05f : Column[bay] switch { "tl_floor_d" => 1.0f, "tl_floor_b" or "tl_oriel" => .8f, "tl_floor_e" => .5f, "tl_floor_c" => .55f, _ => .4f });
}
