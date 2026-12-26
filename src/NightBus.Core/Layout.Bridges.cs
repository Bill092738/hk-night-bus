using System.Numerics;

namespace NightBus.Core;

/// <summary>A footbridge at S. Its floor lies at Y above the road there and reaches from Left to Right of the way of the bus.</summary>
/// <param name="Stairs">A flight at each end, down along the pavement; without them it leads from house to house.</param>
/// <param name="Way">Which way along the street the stairs lead down.</param>
public readonly record struct Footbridge(float S, float Left, float Right, float Y, bool Stairs, int Way, int Seed);

/// <summary>What crosses over ordinary streets, and the trunk roads: trees, people and footbridges beside their lanes.</summary>
public sealed partial class StreetLayout
{
    public List<Footbridge> Footbridges { get; } = [];
    /// <summary>A flyover over a crossroads: the top of its deck and its underside above the street, half its width, and how far it can be seen each way.</summary>
    public const float FlyoverTop = 7.1f, FlyoverLow = 6.0f, FlyoverHalf = 3.7f, FlyoverFar = 82;
    /// <summary>The stairs of a footbridge: how wide, how steep, and how far from the houses their middle is.</summary>
    public const float StairWidth = 1.7f, StairRun = 1.75f, StairOut = 1.25f;

    /// <summary>Last of all that stands in the street: it takes away what would hang or stand in its way.</summary>
    private void BuildBridges()
    {
        for (int i = 0; i < Route.Footbridges.Count; i++)
        {
            float s = Route.Footbridges[i];
            var r = Rand.For(Seed, Layer.Bridge, 100, (int)s);
            bool stairs = Route.Highway?.Has(s) == true;
            var h = Route.Highway;
            float left = stairs ? h!.Wall(-1, s) + StairOut - StairWidth / 2 : -FacadeX(District.OldTown) - .3f, right = stairs ? h!.Wall(1, s) - StairOut + StairWidth / 2 : FacadeX(District.OldTown) + .3f;
            var bridge = new Footbridge(s, left, right, Route.BridgeFloor, stairs, r.Percent(50) ? 1 : -1, r.Int(0, 9999));
            Footbridges.Add(bridge);
            var f = Path.At(s);
            // Somebody on the way home, somebody leaning on the rail.
            for (int k = 0; k < (stairs ? 4 : 2); k++)
            {
                if (!r.Percent(60)) continue;
                float x = r.Range(left + 1, right - 1); int to = r.Percent(50) ? 1 : -1;
                Modules.Add(new("ped", f.At(x, Route.BridgeFloor, r.Range(-.7f, .7f)), Vector3.Normalize(f.Right * to + f.Forward * r.Range(-.5f, .5f)), Vector3.One, Someone(700 + i, k), 0, r.Int(0, 9999)));
            }
            // Nothing runs into it, and nothing hangs over the road right in front of it.
            Signs.RemoveAll(g => g.Kind != SignKind.Fascia && Vector3.Distance(g.Centre, f.Pos) < 24 && Vector3.Dot(g.Centre - f.Pos, f.Forward) is var ahead
                && (MathF.Abs(ahead) < Route.BridgeHalf + 1 || ahead > -16 && ahead < 0 && MathF.Abs(Vector3.Dot(g.Centre - f.Pos, f.Right)) - g.W / 2 < 1.6f));
        }
        foreach (var j in Junctions.Where(j => j.Flyover))
        {
            var f = Path.At(j.S);
            Signs.RemoveAll(g => MathF.Abs(Vector3.Dot(g.Centre - f.Pos, f.Forward)) < FlyoverHalf + 2.6f && MathF.Abs(Vector3.Dot(g.Centre - f.Pos, f.Right)) < FlyoverFar && g.Centre.Y - f.Pos.Y > 4.2f && g.Kind != SignKind.Fascia);
        }
    }

    /// <summary>Lamps on the underside of a flyover: X along the side streets.</summary>
    public static readonly float[] FlyoverLamps = [-43, -26, -10, -2.9f, 2.9f, 10, 26, 43];

    /// <summary>Pavements of a trunk road: trees along the kerb, people, railings by the footbridges.</summary>
    private void Avenue(Highway h)
    {
        bool Houses(float s) => h.OnLand(s) == 0 && s > h.From + h.Mouth(true) + 3 && s < h.To - h.Mouth(false) - 3;
        bool Stairs(float s) => Route.Footbridges.Any(b => Math.Abs(s - b) < Route.BridgeFloor * StairRun + 6);
        foreach (int side in (int[])[-1, 1])
        {
            float Kerb(float s) => side < 0 ? h.DeckLeft(s) : h.DeckRight(s);
            for (float s = h.From + 22; s < h.To - 20; s += 13)
            {
                var r = Rand.For(Seed, Layer.Bridge, 200 + (int)s, side);
                if (!Houses(s) || Route.Bridged(s, 5) || !r.Percent(80)) continue;
                float big = r.Range(.85f, 1.05f), turn = r.Range(0, 6.28f);
                Modules.Add(new("st_tree", Path.At(s).At(Kerb(s) + side * 1.35f, KerbHeight), new(MathF.Sin(turn), 0, MathF.Cos(turn)), new(big, big * r.Range(1, 1.2f), big), 0, 0, r.Int(0, 9999)));
            }
            for (float s = h.From + 16; s < h.To - 16; s += 6)
            {
                var r = Rand.For(Seed, Layer.Bridge, 400 + (int)s, side);
                if (!Houses(s) || !r.Percent(45)) continue;
                // Between the trees and whatever leads up to a bridge.
                float x = Kerb(s) + side * (Stairs(s) ? 2.1f : r.Range(2.2f, 3.7f)); var f = Path.At(s); int to = r.Percent(50) ? 1 : -1;
                Modules.Add(new(r.Percent(60) ? "ped_umbrella" : "ped", f.At(x, KerbHeight), Vector3.Normalize(f.Forward * to + f.Right * r.Range(-.3f, .3f)), Vector3.One, Someone(500 + side, (int)s / 6), 0, r.Int(0, 9999)));
            }
            foreach (float b in Route.Footbridges.Where(h.Has))
                for (float s = b - 15; s < b + 15; s += 2) if (Houses(s)) { var f = Path.At(s); Modules.Add(new("kerb_rail", f.At(Kerb(s) + side * .25f, KerbHeight), f.Right * -side, Vector3.One, 0, 0, 0)); }
        }
    }
}
