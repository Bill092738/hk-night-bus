using System.Numerics;
using NightBus.Core;
using Xunit;

namespace NightBus.Tests;

public class HighwayTests
{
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
        foreach (var (_, r) in Fast(60))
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
        foreach (var (seed, r) in Fast(24))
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
