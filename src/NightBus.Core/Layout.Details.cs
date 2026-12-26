using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// Small things along the street that nothing else depends on: hydrants, bins, posts, signs. Runs after everything else and
/// draws from Layer.Detail only, so a new detail never moves what is already there. Modules are named dt_*.
/// </summary>
public sealed partial class StreetLayout
{
    /// <summary>Metres from the kerb edge to the middle of kerbside furniture.</summary>
    private const float Kerbside = .42f;

    private void BuildDetails()
    {
        Along(40, 1, (s, side, r) => Kerbed("dt_hydrant", s, side, .5f, seed: r.Int(0, 9999)));
    }

    /// <summary>Tries about every so many metres on either side of the street. Give every kind its own key.</summary>
    private void Along(int every, int key, Action<float, int, Rand> put)
    {
        for (int i = 0; SeafrontTo + 6 + (i + 1) * every < Length - 12; i++)
            foreach (int side in (int[])[-1, 1])
            {
                var r = Rand.For(Seed, Layer.Detail, key * 10000 + i, side);
                put(SeafrontTo + 6 + i * every + r.Int(0, every - 1), side, r);
            }
    }

    /// <summary>Stands something by the kerb, facing the houses' side of the pavement or the road. Does nothing and returns false if there is no room.</summary>
    private bool Kerbed(string module, float s, int side, float room, bool toRoad = false, int palette = 0, int seed = 0)
    {
        var f = Path.At(s);
        var at = f.At((RoadHalf(s) + Kerbside) * side, KerbHeight);
        if (!Room(s, side, at, room)) return false;
        Modules.Add(new(module, at, f.Right * (toRoad ? -side : side), Vector3.One, palette, 100, seed));
        return true;
    }

    /// <summary>Stands something against the houses, facing the road.</summary>
    private bool AtWall(string module, float s, int side, float depth, float room, int palette = 0, int seed = 0)
    {
        var f = Path.At(s);
        var at = f.At((FacadeX(DistrictAt(s)) - depth) * side, KerbHeight);
        if (!Room(s, side, at, room)) return false;
        Modules.Add(new(module, at, f.Right * -side, Vector3.One, palette, 100, seed));
        return true;
    }

    /// <summary>Not in an opening, a bend, a stop, a crossing, road works or a shop's door, and nothing else within reach.</summary>
    private bool Room(float s, int side, Vector3 at, float room)
        => !Opening(s, side, 1.5f) && !Reserved(s, side) && !Route.Bends(s, 2) && !Works(s, side) && !ByShop(s, side, .4f)
        && !Alleys.Any(a => a.Side == side && Math.Abs(a.S - s) < a.Width / 2 + room)
        && !Modules.Any(m => OnGround(m.Module) && (m.Pos.X - at.X) * (m.Pos.X - at.X) + (m.Pos.Z - at.Z) * (m.Pos.Z - at.Z) < (room + .45f) * (room + .45f));

    private static bool OnGround(string m) => m.StartsWith("ph_") || m.StartsWith("dt_") || m.StartsWith("ped") || m is "lamp" or "stop_pole" or "shelter" or "queue_rail" or "kerb_rail" || m.StartsWith("signal") || m.StartsWith("works");
}
