using System.Numerics;
using NightBus.Core;
using Xunit;

namespace NightBus.Tests;

public class HighwayTests
{
    private static IEnumerable<(ulong Seed, Route Route)> Trunk(int n) => Enumerable.Range(1, 4000).Select(i => ((ulong)i, RouteMaker.Make((ulong)i, trunk: true))).Where(x => x.Item2.Highway != null).Take(n);
    private static IEnumerable<(ulong Seed, Route Route)> Fast(int n) => Enumerable.Range(1, 4000).Select(i => ((ulong)i, RouteMaker.Make((ulong)i, true))).Where(x => x.Item2.Highway != null).Take(n);

    [Fact]
    public void RampsAreGentleAndMeetTheStreets()
    {
        foreach (var (seed, r) in Fast(40))
        {
            var h = r.Highway!; var path = new StreetPath(seed, r);
            Assert.Equal(0, h.Lift(h.From + 5)); Assert.Equal(0, h.Lift(h.To - 5)); Assert.Equal(Highway.Height, h.Lift((h.MainFrom + h.MainTo) / 2), 2);
            for (float s = h.From; s < h.To; s++) Assert.InRange(path.At(s).Grade, -.065f, .065f);
            Assert.InRange(path.At(h.MainTo - 1).Pos.Y - path.At(h.To - 1).Pos.Y, Highway.Height - .15f, Highway.Height + .15f);
        }
    }

    [Fact]
    public void WidthsNeverCross()
    {
        foreach (var (_, r) in Fast(60).Concat(Trunk(60)))
        {
            var h = r.Highway!;
            for (float s = h.From; s < h.To; s += 1)
            {
                Assert.True(h.Wall(-1, s) < h.DeckLeft(s) && h.DeckLeft(s) < -StreetLayout.BusHalfWidth - .5f && h.NearLeft(s) >= -Highway.LaneWidth / 2 - .01f && h.NearRight(s) < h.FarLeft(s) && h.DeckRight(s) < h.Wall(1, s));
                Assert.InRange(h.Under(s), 0, h.Lift(s) + .001f);
            }
        }
    }

    [Fact]
    public void NothingHangsInTheWayOfABus()
    {
        foreach (var (seed, r) in Fast(12))
        {
            var l = new StreetLayout(seed, r);
            Assert.NotEmpty(l.Gantries); Assert.NotEmpty(l.HighwayLamps);
            foreach (var p in l.Panels)
                if (p.Y < (p.Kind == PanelKind.Open ? StreetLayout.BusHeight + .6f : StreetLayout.SignClearance)) Assert.True(p.X + p.W / 2 < -StreetLayout.BusHalfWidth - .8f, $"seed {seed}: {p.Kind} at {p.S} reaches to {p.X + p.W / 2}");
            foreach (var g in l.Gantries) Assert.True(Math.Min(Math.Abs(g.X0), Math.Abs(g.X1)) > 2.3f);
        }
    }

    [Fact]
    public void TrafficKeepsApartAndPassesTheBus()
    {
        int passed = 0;
        foreach (var (seed, r) in Fast(16).Concat(Trunk(24)))
        {
            var l = new StreetLayout(seed, r); var h = r.Highway!;
            var ride = new Ride(r); ride.Start(h.From - 60);
            var cars = new Traffic(l); cars.CatchUp(ride.S, ride.Speed);
            HashSet<int> behind = [];
            for (float t = 0; ride.S < h.To + 60 && t < 400; t += .1f)
            {
                ride.Room = cars.Allows(ride.S); ride.Update(.1f); cars.Update(.1f, ride.S, ride.Speed);
                var bus = l.Path.At(ride.S);
                var all = cars.Cars.ToList();
                Assert.True(all.Count < 90);
                foreach (var c in all) Assert.False(Touch(c.Pos, c.Forward, c.Length, bus.Pos, bus.Forward, Traffic.BusLength, 2.35f), $"seed {seed}, bus at {ride.S:F0}: {c.Model} at {c.S:F0} (far {c.Far}, {c.Speed:F1} m/s) runs into it");
                for (int i = 0; i < all.Count; i++)
                    for (int k = i + 1; k < all.Count; k++)
                        Assert.False(Touch(all[i].Pos, all[i].Forward, all[i].Length, all[k].Pos, all[k].Forward, all[k].Length, 1.7f), $"seed {seed}, bus at {ride.S:F0}: {all[i].Model} at {all[i].S:F0} and {all[k].Model} at {all[k].S:F0} (far {all[k].Far}) in the same place");
                if (ride.S > h.MainTo) passed += all.Count(c => !c.Far && c.S > ride.S + 5) > 0 ? 1 : 0;
            }
        }
        Assert.True(passed > 0, "nobody ever overtakes the bus");
    }

    private static (ulong Seed, Route Route)[] Rings(int n) => [.. Fast(120).Concat(Trunk(120)).Where(x => x.Route.Highway is { RoundFrom: true } or { RoundTo: true }).Take(n)];

    [Fact]
    public void TheBusGoesRoundTheBedAndBackIntoItsLane()
    {
        var some = Rings(60);
        Assert.Contains(some, x => x.Route.Highway!.RoundFrom); Assert.Contains(some, x => x.Route.Highway!.RoundTo); Assert.Contains(some, x => x.Route.Highway!.Lanes == 3);
        foreach (var (seed, r) in some)
        {
            var h = r.Highway!; var path = new StreetPath(seed, r);
            foreach (bool start in (bool[])[true, false])
            {
                if (!(start ? h.RoundFrom : h.RoundTo)) continue;
                int from = start ? h.From : h.To - Roundabout.Span;
                Frame a = path.At(from), b = path.At(from + Roundabout.Span - .01f), mid = path.Ring(start);
                Assert.True(Vector3.Dot(a.Forward, b.Forward) > .9999f, "comes out in another direction");
                Assert.InRange(Vector3.Dot(b.Pos - a.Pos, a.Right), -.05f, .05f);
                Assert.InRange(Vector3.Dot(b.Pos - a.Pos, a.Forward), 2 * Roundabout.Reach - .1f, 2 * Roundabout.Reach + .1f);
                var plan = Roundabout.Of(h, path, r, start);
                // Twelve metres of bus: its sides at every metre of its length, against the bed's rim and the outer kerb.
                for (float s = from; s < from + Roundabout.Span; s += .5f)
                {
                    Vector3 front = path.At(s + 3.6f).Pos, back = path.At(s - 3.6f).Pos, d = Vector3.Normalize(front - back), side = Vector3.Cross(d, Vector3.UnitY), c = (front + back) / 2;
                    for (float q = -6; q <= 6; q++)
                        foreach (int e in (int[])[-1, 1])
                        {
                            var p = c + d * q + side * (e * StreetLayout.BusHalfWidth) - mid.Pos; p.Y = 0;
                            Assert.True(p.Length() > Roundabout.Rim, $"seed {seed}: over the stones at {s}");
                            Vector2 at = new(Vector3.Dot(p, mid.Right), Vector3.Dot(p, mid.Forward) * plan.Out);
                            if (Math.Abs(at.Y) > Roundabout.Reach) continue;
                            foreach (int away in (int[])[-1, 1])
                                foreach (int hand in (int[])[-1, 1]) Assert.False(Inside(at, [.. plan.Kerb(hand, away), .. plan.Walls(hand, away).Reverse()]), $"seed {seed}: on the pavement at {s} ({at})");
                        }
                }
            }
        }
    }

    private static bool Inside(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, k = poly.Length - 1; i < poly.Length; k = i++)
            if (poly[i].Y > p.Y != poly[k].Y > p.Y && p.X < (poly[k].X - poly[i].X) * (p.Y - poly[i].Y) / (poly[k].Y - poly[i].Y) + poly[i].X) inside = !inside;
        return inside;
    }

    [Fact]
    public void NobodyIsHeldUpForLongInARoundabout()
    {
        foreach (var (seed, r) in Rings(24))
        {
            var l = new StreetLayout(seed, r); var h = r.Highway!;
            var ride = new Ride(r); ride.Start(h.From - 60);
            var cars = new Traffic(l); cars.CatchUp(ride.S, ride.Speed);
            float stood = 0;
            for (float t = 0; ride.S < h.To + 5 && t < 500; t += .1f)
            {
                ride.Room = cars.Allows(ride.S); ride.Update(.1f); cars.Update(.1f, ride.S, ride.Speed);
                stood = ride.Speed < .3f && ride.Phase == RidePhase.Driving ? stood + .1f : 0;
                Assert.True(stood < 12, $"seed {seed}: the bus stands still at {ride.S:F0}, the road is {h.From} to {h.To}");
            }
            Assert.True(ride.S >= h.To, $"seed {seed}: never got past {ride.S:F0}");
        }
    }

    [Fact]
    public void ATrunkRoadStaysOnTheGround()
    {
        foreach (var (seed, r) in Trunk(30))
        {
            var h = r.Highway!; var l = new StreetLayout(seed, r);
            Assert.True(h.Level && l.Screens.Count == 0);
            for (float s = h.From; s < h.To; s += 5) { Assert.Equal(0, h.Lift(s)); Assert.Equal(0, h.Under(s)); }
            foreach (var b in l.Footbridges.Where(b => b.Stairs)) Assert.True(b.Left > h.Wall(-1, b.S) && b.Left < h.DeckLeft(b.S) && b.Right < h.Wall(1, b.S) && b.Right > h.DeckRight(b.S), $"seed {seed}: the stairs of the footbridge at {b.S} miss the pavement");
            // Trees leave room for the bus, and nobody stands in the road.
            foreach (var m in l.Modules.Where(m => m.Module is "st_tree" or "ped" or "ped_umbrella"))
                for (int s = h.From + (int)h.Mouth(true); s < h.To - h.Mouth(false); s += 1)
                {
                    var d = m.Pos - l.Path.At(s).Pos; float x = Vector3.Dot(d, l.Path.At(s).Right);
                    if (MathF.Abs(Vector3.Dot(d, l.Path.At(s).Forward)) > .6f || MathF.Abs(x) > 60 || d.Y > 3) continue;
                    Assert.True(x < h.DeckLeft(s) - .2f || x > h.DeckRight(s) + .2f || h.HasInterchange && x < 0, $"seed {seed}: {m.Module} on the road at {s}, {x}");
                }
        }
    }

    [Fact]
    public void TheBusPassesUnderEverythingThatCrossesOverhead()
    {
        Assert.True(Route.BridgeFloor - .8f > StreetLayout.SignClearance && StreetLayout.FlyoverLow - .2f > StreetLayout.SignClearance);
        int bridges = 0, flyovers = 0;
        for (ulong seed = 1; seed < 40; seed++)
        {
            var l = new StreetLayout(seed, RouteMaker.Make(seed));
            bridges += l.Footbridges.Count; flyovers += l.Route.Junctions.Count(j => j.Flyover);
            foreach (var b in l.Footbridges)
            {
                var f = l.Path.At(b.S);
                Assert.DoesNotContain(l.Signs, g => g.Kind != SignKind.Fascia && MathF.Abs(Vector3.Dot(g.Centre - f.Pos, f.Forward)) < 2 && Vector3.Distance(g.Centre, f.Pos) < 20);
                Assert.DoesNotContain(l.Lamps, p => p.Pos.Y - f.Pos.Y > 5.5f && MathF.Abs(Vector3.Dot(p.Pos - f.Pos, f.Forward)) < 1.8f && Vector3.Distance(p.Pos, f.Pos) < 20);
            }
        }
        Assert.True(bridges > 40 && flyovers > 8);
        // The fixed route has neither, and stories only what they ask for.
        Assert.Empty(new StreetLayout(28).Footbridges);
        Assert.Contains((Route.Default with { Footbridges = [214.5f] }).Problems(), e => e.Contains("too close to a side street"));
        Assert.Empty((Route.Default with { Footbridges = [298.5f] }).Problems());
    }

    [Fact]
    public void AStoryCanHaveOneToo()
    {
        const string Written = """
            { "length": 1860, "walledFrom": 1596, "junctions": [],
              "highway": { "from": 360, "to": 1596, "lanes": 2, "number": 12, "name": "望月", "english": "Mong Yuet", "interchange": 840, "tunnelFrom": 981, "tunnelTo": 1161 },
              "stops": [ { "at": 46, "name": "甲", "english": "A", "shelter": true }, { "at": 200, "name": "乙", "english": "B", "shelter": true },
                         { "at": 840, "name": "丙", "english": "C", "shelter": true }, { "at": 1750, "name": "丁", "english": "D", "shelter": false } ] }
            """;
        var route = System.Text.Json.JsonSerializer.Deserialize<Route>(Written, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })!;
        Assert.Empty(route.Problems());
        Assert.Empty(LayoutCheck.Run(new StreetLayout(5, route)));
        Assert.True(route.Highway!.HasToll);
        Assert.Contains((route with { WalledFrom = 1560 }).Problems(), e => e.Contains("must end where the walled block begins"));
        Assert.Contains((route with { Highway = route.Highway with { TunnelFrom = 861, TunnelTo = 1161 } }).Problems(), e => e.Contains("must not lie in the tunnel"));
        Assert.Contains((route with { Highway = route.Highway with { Interchange = 600 } }).Problems(), e => e.Contains("between the ramps"));
    }

    /// <summary>Do two boxes on the road overlap? Along a car's own direction and across it.</summary>
    private static bool Touch(Vector3 p, Vector3 d, float l, Vector3 q, Vector3 e, float m, float wide)
    {
        var v = q - p; if (v.LengthSquared() > 150) return false;
        for (float a = -m / 2 + .8f; a <= m / 2 - .7f; a += .8f)
        {
            var w = v + e * a; float along = Vector3.Dot(w, d), across = (w - d * along).Length();
            if (Math.Abs(along) < l / 2 && across < wide) return true;
        }
        return false;
    }
}
