using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The harbour terminus: five parallel lanes, each with its platform on the left. Buses come in from the street behind the
/// yard and leave by the front, so nobody reverses and no two ways cross. The platforms are set back one behind the other,
/// which gives every lane a gentle curve into the way out. Lane 0 lies next to the harbour; bays are lettered from the other
/// side, where people arrive. All places are X metres right of the way of the bus and S along it, as in Path.At(0).
/// </summary>
public static class Terminus
{
    public const int Bays = 5;
    /// <summary>Kerb to kerb, and a platform with a shelter, a queue and a way past behind them.</summary>
    public const float Lane = 3.5f, Platform = 2.7f, SetBack = 8;
    /// <summary>A platform reaches this far behind and ahead of the middle of its bus.</summary>
    public const float Behind = 32, Ahead = 22;
    /// <summary>The front edge of the forecourt, along the waterfront road.</summary>
    public const float Front = 94.5f;
    /// <summary>Where the way of every bus has become the way of the street.</summary>
    public const float Merged = 99;
    /// <summary>The way in, from a street behind the yard.</summary>
    public const float EntryX = -19.1f, EntryHalf = 6, EntryTo = -81;
    /// <summary>Where a spare bus stands, by the promenade, and the middles of the two places for one.</summary>
    public const float LayoverX = 6.4f;
    public static readonly float[] Layover = [27, 41];
    /// <summary>Middle of the crossing in front of a bus, ahead of the bus's own middle, and half its width.</summary>
    public const float CrossingAt = 10, CrossingHalf = 1.5f;

    public static float X(int lane) => -.5f - (Lane + Platform) * lane;
    public static float Stop(int lane) => Route.TerminusStop - SetBack * lane;
    /// <summary>The edge of the platform the doors open to.</summary>
    public static float Kerb(int lane) => X(lane) - Lane / 2;
    public static float Crossing(int lane) => Stop(lane) + CrossingAt;
    public static char Letter(int lane) => (char)('A' + Bays - 1 - lane);
    public static float From(int lane) => lane == Bays - 1 ? StreetLayout.TerminusBack : Stop(lane) - Behind;
    public static float To(int lane) => Stop(lane) + Ahead;
    /// <summary>The far edge of a platform. The last one runs up to the houses.</summary>
    public static float Rear(int lane) => lane == Bays - 1 ? StreetLayout.TerminusLeft : Kerb(lane) - Platform;

    /// <summary>How far right of the way of the street a bus from this lane is. Straight until it has cleared the platform beside it.</summary>
    public static float Way(int lane, float s)
    {
        float from = Stop(lane) + 30, t = Math.Clamp((s - from) / (Merged - from), 0, 1);
        return X(lane) * (1 - t * t * (3 - 2 * t));
    }

    /// <summary>The kerb of the forecourt: it follows the outermost bus on its way out, with room for its corners.</summary>
    public static float Forecourt(float s)
    {
        float from = Stop(Bays - 1) + 30, t = Math.Clamp((s - from) / (Merged - from), 0, 1);
        return Way(Bays - 1, s) - Lane / 2 - 1.1f * MathF.Sin(MathF.PI * t);
    }

    /// <summary>
    /// The block of houses behind the platforms. They are set back one behind the other, and what that leaves free is a triangle: its long
    /// side looks at the buses across the way in, a road leads round the other two. Walls: a straight side of 18 m beside the way in, 30 m
    /// at a slant, 42 m along the promenade, 18 m to the street behind; three, four and five, so that every wall is a whole number of shopfronts.
    /// </summary>
    public static readonly Vector2 BlockAt = new(-14.4f, -35.4f);
    public static readonly Vector2[] BlockWalls = [BlockAt, BlockAt + new Vector2(0, 18), BlockAt + new Vector2(18, 42), BlockAt + new Vector2(18, 0)];
    /// <summary>The sharp corner is cut off a bay before the point: two shop windows would meet in there.</summary>
    public static readonly Vector2[] BlockTip = [BlockAt + new Vector2(16.2f, 39.6f), BlockAt + new Vector2(18, 39)];
    public const float BlockTipTop = StreetLayout.GroundHeight + 9 * 3.2f + .9f;
    /// <summary>The long side: along it towards the harbour, and out from it.</summary>
    public static readonly Vector2 Slant = new(.6f, .8f), SlantOut = new(-.8f, .6f);
    /// <summary>The kerb round it, in the same order, with a blunt nose at the sharp corner.</summary>
    public static readonly Vector2[] BlockKerb = [new(-15.7f, -36.7f), new(-15.7f, -16.45f), new(3.7f, 9.42f), new(4.4f, 9.9f), new(4.9f, 9.4f), new(4.9f, -36.7f)];
    /// <summary>The far pavement of the road behind it.</summary>
    public const float BackKerb = -41, BackFrom = EntryX + 3.6f;

    private static bool OnBlock(Vector2 p)
    {
        for (int i = 0; i < BlockKerb.Length; i++)
        {
            Vector2 a = BlockKerb[i], d = BlockKerb[(i + 1) % BlockKerb.Length] - a, q = p - a;
            if (d.X * q.Y - d.Y * q.X > 0) return false;
        }
        return true;
    }

    /// <summary>On a platform, the forecourt, the promenade or the pavement across the road, a kerb higher than the tarmac.</summary>
    public static bool Raised(Vector2 p)
    {
        if (p.X <= StreetLayout.TerminusLeft || p.X > StreetLayout.PromenadeFrom || p.Y > Route.SeafrontTo - 2.4f && Math.Abs(p.X) > 3.15f) return true;
        if (p.Y < BackKerb && p.X > BackFrom || p.Y < 10 && OnBlock(p)) return true;
        if (p.Y >= To(Bays - 1) && p.Y < Front && p.X < Forecourt(p.Y)) return true;
        for (int i = 0; i < Bays; i++) if (p.X < Kerb(i) && p.X > Rear(i) && p.Y > From(i) && p.Y < To(i)) return true;
        return false;
    }

    /// <summary>Metres on foot to the front door of the bus in a lane, about: whoever stands on another platform has a road to cross for each one between.</summary>
    public static float Walk(Vector2 from, int lane)
    {
        float on = Math.Clamp(MathF.Round((Kerb(0) - Platform / 2 - from.X) / (Lane + Platform)), 0, Bays - 1);
        return Math.Abs(from.Y - Stop(lane) - BusStop.FrontDoor) + Math.Abs(on - lane) * (Lane + Platform + SetBack);
    }

    /// <summary>The colour of a bay on its sign, along its kerb and on the lines that lead to it.</summary>
    public static readonly Vector3[] Colours = [new(.70f, .10f, .06f), new(.62f, .33f, .02f), new(.30f, .12f, .46f), new(.05f, .22f, .56f), new(.02f, .36f, .16f)];

    /// <summary>The way on foot from the board to a bay: along the back of each platform, then over the crossing.</summary>
    public static List<Vector2> Path(int lane)
    {
        float Back(int i) => Rear(i) + (i == Bays - 1 ? 1.3f : .55f);
        var way = new List<Vector2> { Board + new Vector2(1.6f, 1.2f) };
        for (int i = Bays - 1; i > lane; i--) { way.Add(new(Back(i), way[^1].Y)); way.Add(new(Back(i), Crossing(i))); way.Add(new(Back(i - 1), Crossing(i))); }
        way.Add(new(Back(lane), Stop(lane) + BusStop.FrontDoor + 2.6f));
        way.Add(new(Kerb(lane) - .5f, Stop(lane) + BusStop.FrontDoor + 1));
        return way;
    }

    /// <summary>The board with the departures and a map, against the houses.</summary>
    public static readonly Vector2 Board = new(StreetLayout.TerminusLeft + 1.15f, 42);
    /// <summary>Where somebody arrives who has not chosen a bus yet, and where one who has: near the head of lane 0.</summary>
    public static readonly Vector2 Arrival = new(-27.6f, 48.5f), ByLaneZero = new(-3.5f, 63);
}

public enum Livery { Red, Green, Blue, Yellow, White }

/// <summary>A bus standing at the terminus. Story is the folder of the story it leads into, null for the free ride.</summary>
public sealed record Departure(int Lane, string Number, string Destination, string English, Livery Livery, string? Story = null);
