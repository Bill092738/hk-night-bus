using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class RouteTests
{
    private static readonly Route[] Some = [.. Enumerable.Range(1, 300).AsParallel().AsOrdered().Select(i => RouteMaker.Make((ulong)i))];

    [Fact]
    public void RoutesAreMadeFromTheSeed()
    {
        for (ulong i = 1; i < 20; i++)
        {
            Route a = RouteMaker.Make(i), b = RouteMaker.Make(i);
            Assert.Equal((a.Number, a.Length, a.WalledFrom), (b.Number, b.Length, b.WalledFrom));
            Assert.Equal(a.Stops, b.Stops);
            Assert.Equal(a.Junctions, b.Junctions);
            Assert.Equal(a.Happenings, b.Happenings);
        }
        Assert.True(Some.Count(r => ReferenceEquals(r, Route.Default)) < 6, "too many seeds fall back to the fixed route");
        Assert.True(Some.Select(r => (r.Length, r.Junctions[0].S)).Distinct().Count() > 250);
        Assert.All(Some.Where(r => !ReferenceEquals(r, Route.Default)), r =>
        {
            Assert.InRange(r.Stops.Count, r.Highway == null ? 5 : 3, Route.MaxStops);
            Assert.InRange(r.Junctions.Count(j => j.Turn != Turn.None), 1, 4);
            Assert.True(r.Stops.Select(b => b.Name).Distinct().Count() == r.Stops.Count, "a stop has the name of another");
            Assert.True(r.Happenings.Count >= 2);
        });
        Assert.True(Some.Where(r => r.Highway == null).Average(r => r.Stops.Count) > 7);
        // Expressways are few, as in the city itself: about 8 % of the length of its roads. Trunk roads and what crosses overhead make up for them.
        float all = Some.Sum(r => (float)r.Length);
        float Part(Func<Highway, bool> which) => Some.Where(r => r.Highway is { } h && which(h)).Sum(r => (float)(r.Highway!.To - r.Highway.From)) / all;
        Assert.InRange(Part(h => !h.Level), .04f, .12f);
        Assert.InRange(Part(h => h.Level), .10f, .22f);
        Assert.InRange(Some.Count(r => r.Highway is { Level: true }), 90, 160);
        Assert.True(Some.Count(r => r.Highway == null && r.Footbridges.Count == 0 && !r.Junctions.Any(j => j.Flyover)) < 15, "too many routes with nothing but plain streets");
        Assert.True(Some.Count(r => r.Highway is { Level: true, HasTunnel: true }) > 30 && Some.Count(r => r.Junctions.Any(j => j.Flyover)) > 60);
        Assert.Contains(Some, r => r.Junctions.Any(j => j.Turn == Turn.Right) && r.Junctions.First(j => j.Turn != Turn.None).Turn == Turn.Right);
    }

    [Fact]
    public void TheBusIsBriefAtSmallStopsAndTakesItsTimeAtBigOnes()
    {
        int small = 0, big = 0;
        foreach (var route in Some.Where(r => !ReferenceEquals(r, Route.Default)).Take(60))
        {
            var stood = new float[route.Stops.Count]; var open = new float[route.Stops.Count];
            var ride = new Ride(route) { Brisk = true };
            for (int i = 0; i < 60000 && ride.Ended <= 0; i++) { ride.Update(.05f); if (ride.Phase == RidePhase.DoorsOpen) { stood[ride.NextStop] += .05f; open[ride.NextStop] = Math.Max(open[ride.NextStop], ride.Doors); } }
            Assert.True(ride.Ended > 0);
            for (int k = 1; k < route.Stops.Count; k++)
            {
                bool brief = k < route.Stops.Count - 1 && !route.Stops[k].Major && route.Stops[k].S != route.Highway?.Interchange;
                Assert.InRange(stood[k], (brief ? Ride.BriefSeconds : Ride.DwellSeconds) - .3f, (brief ? Ride.BriefSeconds : Ride.DwellSeconds) + .3f);
                Assert.Equal(1, open[k]);
                if (brief) small++; else big++;
            }
        }
        Assert.True(small > 2 * (big - 60), $"{small} small stops, {big} big ones");
        // A story keeps to the old times.
        var told = new Ride(Some[0]); float first = 0;
        for (int i = 0; i < 20000 && told.NextStop < 2; i++) { told.Update(.05f); if (told.Phase == RidePhase.DoorsOpen && told.NextStop == 1) first += .05f; }
        Assert.InRange(first, Ride.DwellSeconds - .3f, Ride.DwellSeconds + .3f);
    }

    [Fact]
    public void NamesOfOneNeighbourhoodBelongTogether()
    {
        foreach (var t in StreetNames.Themes)
        {
            Assert.All(t.Streets, n => Assert.EndsWith("街", n.Name));
            Assert.All(t.Lanes, n => Assert.True(n.Name.EndsWith('里') || n.Name.EndsWith('巷')));
        }
        // One name, one place; and no two that sound alike in English.
        var all = StreetNames.Themes.SelectMany(t => t.Streets.Concat(t.Lanes)).ToList();
        Assert.Equal(all.Count, all.Select(n => n.Name[..2]).Distinct().Count());
        Assert.Equal(all.Count, all.Select(n => n.English).Distinct().Count());
        Assert.Equal(RouteMaker.StopNames.Length, RouteMaker.StopNames.Select(n => n.Name).Distinct().Count());
        int beside = 0;
        foreach (var r in Some.Where(r => !ReferenceEquals(r, Route.Default)))
        {
            var theme = StreetNames.Themes.Single(t => t.Streets.Concat(t.Lanes).Any(n => n.Name == r.Junctions[0].Name));
            Assert.All(r.Junctions, j => Assert.Contains((j.Name, j.English), theme.Streets.Concat(theme.Lanes)));
            Assert.All(r.Junctions.Where(j => j.Signals), j => Assert.EndsWith("街", j.Name));
            Assert.Equal(r.Junctions.Count, r.Junctions.Select(j => j.Name).Distinct().Count());
            beside += r.Stops.Count(b => r.Junctions.Any(j => j.Name[..2] == b.Name[..2] && Math.Abs(j.S - b.S) < StreetNames.Beside));
        }
        Assert.True(beside > 300, $"only {beside} stops are called after the street beside them");
    }

    [Fact]
    public void StreetsWithTurnsPassEveryCheck()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, Some.Length, i => { foreach (string e in LayoutCheck.Run(new StreetLayout((ulong)i + 1, Some[i])).Take(1)) bad.Add($"{i + 1}: {e}"); });
        Assert.True(bad.IsEmpty, string.Join("\n", bad.Take(5)));
    }

    [Fact]
    public void ATurnIsAQuarterCircleAndTheWallsMeet()
    {
        foreach (var (route, i) in Some.Take(40).Select((r, i) => (r, i)))
        {
            var path = new StreetPath((ulong)i + 1, route);
            foreach (var j in route.Junctions.Where(j => j.Turn != Turn.None))
            {
                Frame a = path.At(j.S - Junction.ArcHalf), b = path.At(j.S + Junction.ArcHalf), c = path.Crossing(j);
                Assert.True(Vector3.Dot(b.Forward, a.Right) * j.Way > .999f);
                // Both ways out of the crossing are equally long.
                Assert.InRange(Vector3.Distance(c.Pos, a.Pos), Junction.ArcRadius - .02f, Junction.ArcRadius + .02f);
                Assert.InRange(Vector3.Distance(c.Pos, b.Pos), Junction.ArcRadius - .02f, Junction.ArcRadius + .02f);
                // On the outside the wall goes on where the bus turns away.
                var w = path.Beside(j.S - Junction.Half, -j.Way);
                Assert.True(Vector3.Dot(w.Forward, a.Forward) > .9999f);
                Assert.True(Vector3.Distance(w.Pos, a.Pos + a.Forward * (Junction.ArcHalf - Junction.Half)) < .01f);
                Assert.Equal(path.At(j.S - 5).Pos, path.Beside(j.S - 5, j.Way).Pos);
            }
        }
    }

    [Fact]
    public void TheBusGetsThroughWithoutRunningARedOrAnybodyOver()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 120, i =>
        {
            var route = Some[i];
            var ride = new Ride(route, i * 7 % 48);
            var served = new HashSet<int>();
            var seen = new HashSet<Happening>();
            float t = 0;
            for (; ride.Ended <= 0 && t < 900; t += .05f)
            {
                float s = ride.S, front = s + Ride.HalfLength;
                ride.Update(.05f);
                if (ride.Phase == RidePhase.DoorsOpen) served.Add(ride.NextStop);
                foreach (var j in route.Junctions)
                {
                    if (j.Signals && front < j.StopLine && ride.S + Ride.HalfLength >= j.StopLine && ride.SignalPhase >= Signals.MainGreen + Signals.Amber) bad.Add($"{i}: red light at {j.S}");
                    if (j.Turn != Turn.None && Math.Abs(ride.S - j.S) < Junction.ArcHalf && ride.Speed > Ride.TurnSpeed + .25f) bad.Add($"{i}: {ride.Speed:F1} m/s round the corner at {j.S}");
                }
                if (ride.Now is not var (h, held) || held <= 0) continue;
                seen.Add(h);
                if (h.Kind == HappeningKind.Crossing && held < Ride.CrossingSeconds && front > h.S - 1.5f) bad.Add($"{i}: people at {h.S} run over");
                if (h.Kind == HappeningKind.Taxi && held < Ride.StalledSeconds && front > h.S - 3) bad.Add($"{i}: into the taxi at {h.S}");
            }
            if (served.Count != route.Stops.Count) bad.Add($"{i}: {served.Count} of {route.Stops.Count} stops");
            if (seen.Count != route.Happenings.Count(h => h.Kind is HappeningKind.Crossing or HappeningKind.Taxi)) bad.Add($"{i}: only {seen.Count} happenings");
        });
        Assert.True(bad.IsEmpty, $"{bad.Count}: {string.Join("\n", bad.Take(6))}");
    }

    [Fact]
    public void NoLightBurnsInAPowerCut()
    {
        int i = Array.FindIndex(Some, r => r.Happenings.Any(h => h.Kind == HappeningKind.Dark));
        var l = new StreetLayout((ulong)i + 1, Some[i]);
        float at = Some[i].Happenings.First(h => h.Kind == HappeningKind.Dark).S;
        Assert.DoesNotContain(l.Lamps, p => p.Side != 0 && p.Lit && Math.Abs(p.S - at) < Happening.DarkHalf);
        Assert.Contains(l.Lamps, p => p.Side != 0 && Math.Abs(p.S - at) < Happening.DarkHalf);
    }

    [Fact]
    public void RoutesThatRunIntoThemselvesAreRefused()
    {
        var r = new Route { WalledFrom = 699, Length = 960, Stops = [Route.Default.Stops[0], new("甲", "A", 860, false)] };
        Junction Turning(float s, Turn t) => new(s, true, true, true, "街", "STREET") { Turn = t };
        Assert.Empty((r with { Junctions = [Turning(300, Turn.Left), Turning(480, Turn.Right)] }).Problems());
        Assert.Contains((r with { Junctions = [Turning(300, Turn.Left), Turning(480, Turn.Left)] }).Problems(), e => e.Contains("run into itself"));
        Assert.Contains((r with { Junctions = [Turning(300, Turn.Left), Turning(390, Turn.Right)] }).Problems(), e => e.Contains("120 m apart"));
        Assert.Contains((r with { Junctions = [new(300, true, false, false, "街", "STREET") { Turn = Turn.Left }] }).Problems(), e => e.Contains("traffic lights"));
        Assert.Contains((r with { Happenings = [new(HappeningKind.Taxi, 855)] }).Problems(), e => e.Contains("too close to a stop"));
    }
}
