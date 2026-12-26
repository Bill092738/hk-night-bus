using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class TransferTests
{
    private static readonly List<Seat> Seats = Seat.Load(Path.Combine(FindRoot(), "assets", "seats.json"));
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static (ulong Seed, Route Route)[] With(int n) => [.. Enumerable.Range(1, 3000).Select(i => ((ulong)i, RouteMaker.Make((ulong)i))).Where(x => Transfer.On(x.Item2) != null).Take(n)];

    /// <summary>The corners of a bus whose axles follow a line, measured from the lane at the platform.</summary>
    private static Vector2[] Corners(Func<float, float> x, float s)
    {
        Vector2 a = new(x(s + Transfer.Axle), s + Transfer.Axle), b = new(x(s - Transfer.Axle), s - Transfer.Axle), d = Vector2.Normalize(a - b), r = new(d.Y, -d.X), m = (a + b) / 2;
        return [m + d * 6.05f + r * 1.25f, m + d * 6.05f - r * 1.25f, m - d * 6.05f - r * 1.25f, m - d * 6.05f + r * 1.25f];
    }
    private static float Gap(Vector2[] a, Vector2[] b)
    {
        // Along the edges of both: the widest gap there is a line through.
        float best = float.MinValue;
        foreach (var q in (Vector2[][])[a, b]) for (int i = 0; i < 4; i++) { var e = q[(i + 1) % 4] - q[i]; var n = Vector2.Normalize(new(-e.Y, e.X)); float A0 = a.Min(p => Vector2.Dot(p, n)), A1 = a.Max(p => Vector2.Dot(p, n)), B0 = b.Min(p => Vector2.Dot(p, n)), B1 = b.Max(p => Vector2.Dot(p, n)); best = Math.Max(best, Math.Max(B0 - A1, A0 - B1)); }
        return best;
    }

    [Fact]
    public void WhoGetsOffSeesTheirBusPassTheOtherAndGoesOnWithIt()
    {
        var routes = With(12);
        Assert.True(routes.Length == 12);
        foreach (var (seed, route) in routes)
        {
            var t = Transfer.On(route)!; var h = route.Highway!;
            var ride = new Ride(route) { Transfers = true };
            ride.Start(t.At - 120);
            for (int i = 0; i < 4000 && !ride.AtTransfer; i++) { t.Update(.05f, ride, _ => 99); ride.Room = t.Room(ride.S); ride.Update(.05f); Assert.True(t.Front is { } f && f.S - ride.S > Transfer.Length + 5, $"seed {seed}: into the bus in front"); }
            Assert.Equal(t.At - Transfer.Behind, ride.S, 2);
            for (int i = 0; i < 60; i++) { ride.Update(.05f); t.Update(.05f, ride, _ => 99); }
            Assert.Equal(1, ride.Doors);
            ride.Waiting = true;
            t.GotOff(ride);
            Assert.Equal((t.At, true, 1f), (ride.S, ride.Waiting, ride.Doors));
            Assert.Null(t.Front);
            var parked = Corners(_ => 0, t.At);
            bool passed = false;
            for (int i = 0; i < 4000 && t.Left is { } l; i++)
            {
                var body = Corners(t.Out, l.S);
                Assert.True(Gap(body, parked) > .3f, $"seed {seed}: {Gap(body, parked):F2} m between them at {l.S - t.At:F1}");
                foreach (var c in body) if (Math.Abs(c.Y - t.At) < Highway.PlatformAfter + 4) Assert.InRange(c.X, -2.2f, Highway.IslandFrom - .15f); else Assert.True(c.X < h.NearLeft(c.Y) + 3.7f, $"seed {seed}: over the lane at {c}");
                passed |= l.S > t.At + 60;
                t.Update(.05f, ride, _ => 99); ride.Update(.05f);
            }
            Assert.True(passed && ride.S == t.At, "one of them did not do its part");
            // And on: seated, it leaves and serves every stop that is left.
            ride.Waiting = null;
            int next = ride.NextStop;
            for (int i = 0; i < 40000 && ride.Ended <= 0; i++) { ride.Update(.05f); if (ride.Phase == RidePhase.DoorsOpen && ride.NextStop == next + 1) next++; }
            Assert.Equal(route.Stops.Count - 1, next);
        }
    }

    [Fact]
    public void TheOtherBusIsThereForWhoeverComesAllTheWay()
    {
        foreach (var (seed, route) in With(4))
        {
            var t = Transfer.On(route)!; var ride = new Ride(route) { Transfers = true };
            for (int i = 0; i < 60000 && !ride.AtTransfer; i++) { ride.Room = t.Room(ride.S); ride.Update(.05f); t.Update(.05f, ride, _ => 99); Assert.True(t.Front is { } f && f.S == t.At, $"seed {seed}: gone when the bus was at {ride.S:F0}"); }
            Assert.True(ride.AtTransfer);
        }
    }

    [Fact]
    public void WhoIsQuickToSitDownStillLetsTheirOldBusPassFirst()
    {
        foreach (var (seed, route) in With(6))
        {
            var t = Transfer.On(route)!; var ride = new Ride(route) { Transfers = true };
            ride.Start(t.At - Transfer.Behind); t.Update(.05f, ride, _ => 99);
            t.GotOff(ride); ride.Waiting = null;        // in the seat at once
            for (int i = 0; i < 4000 && ride.S < t.At + 150; i++)
            {
                ride.Room = t.Room(ride.S); ride.Update(.05f); t.Update(.05f, ride, _ => 99);
                if (t.Left is { } l) Assert.True(Gap(Corners(t.Out, l.S), Corners(_ => 0, ride.S)) > .3f, $"seed {seed}: into each other, {l.S - t.At:F1} and {ride.S - t.At:F1}");
            }
            Assert.True(ride.S >= t.At + 150, $"seed {seed}: never left");
        }
    }

    [Fact]
    public void WhoStaysSeatedFollowsTheOtherBus()
    {
        foreach (var (seed, route) in With(12))
        {
            var t = Transfer.On(route)!;
            var ride = new Ride(route) { Transfers = true };
            ride.Start(t.At - 100);
            float least = 99, stood = 0;
            for (int i = 0; i < 6000 && ride.S < t.At + 150; i++)
            {
                ride.Room = t.Room(ride.S); ride.Update(.05f); t.Update(.05f, ride, _ => 99);
                if (ride.AtTransfer) stood += .05f;
                if (t.Front is { } f) least = Math.Min(least, f.S - ride.S - Transfer.Length);
            }
            Assert.True(ride.S >= t.At + 150, $"seed {seed}: never left");
            Assert.InRange(least, 4, 12); Assert.InRange(stood, Transfer.StaySeconds - 1, Transfer.StaySeconds + 1);
            // A ride that is taken up again behind the interchange finds nobody there.
            var later = new Ride(route) { Transfers = true }; later.Restore(ride.State);
            var u = Transfer.On(route)!; u.Update(.05f, later, _ => 99);
            Assert.Null(u.Front);
        }
    }

    [Fact]
    public void ThePlatformLeadsFromDoorToDoorAndNowhereElse()
    {
        foreach (var (seed, route) in With(12))
        {
            var l = new StreetLayout(seed, route); var h = route.Highway!;
            var yard = new Yard(l, h);
            Vector2 off = new(Walk.Off.X, -Transfer.Behind), door = new(Walk.Off.X, BusStop.FrontDoor);
            Assert.True(yard.Free(off), $"seed {seed}: gets off into something");
            const float D = .12f;
            var seen = new HashSet<(int, int)> { (0, 0) }; var todo = new Queue<(int X, int Y)>([(0, 0)]);
            Vector2 At((int X, int Y) c) => off + new Vector2(c.X, c.Y) * D;
            while (todo.TryDequeue(out var c)) foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) { var n = (c.X + dx, c.Y + dy); if (yard.Free(At(n)) && seen.Add(n)) todo.Enqueue(n); }
            Assert.Contains(seen, c => Vector2.Distance(At(c), door) < .3f);
            Assert.All(seen.Select(At), p => { Assert.InRange(p.X, h.DeckLeft(h.Interchange), -2.25f); Assert.InRange(p.Y, -Highway.PlatformBefore, Highway.PlatformAfter); });
            Assert.True(seen.Count > 2000, $"seed {seed}: hardly any room, {seen.Count}");
        }
    }

    [Fact]
    public void EverybodyFindsTheWayOutOfTheBus()
    {
        foreach (var seat in Seats.Where(s => !s.Occupied))
        {
            var w = Walk.GetOff(seat);
            var last = w.Look(1).Eye;
            for (int i = 0; i < 60 * 60 && !w.Done; i++)
            {
                w.Update(1 / 60f);
                var e = w.Look(1).Eye;
                Assert.True(Vector3.Distance(last, e) < .06f, $"{seat.Id}: jumps at {e}");
                if (e.X is < -.95f and > -1.4f && e.Y < 2.4f) Assert.InRange(e.Z, -.45f, .45f);
                last = e;
            }
            Assert.True(w.Done && Vector3.Distance(last, Walk.Off) < 1e-3f, seat.Id);
        }
    }

    [Fact]
    public void OneCanWalkIntoTheRamenShopButNotThroughTheCounter()
    {
        var yard = new Yard(new StreetLayout(8), [0, 1, 2, 3, 4]);
        Vector2 In(float x, float z) => new(StreetLayout.TerminusLeft + z, StreetLayout.RamenAt + x);
        var at = In(-.62f, 1.4f);
        foreach (var to in (Vector2[])[In(-.62f, .3f), In(-.72f, -.4f), In(-.90f, -1.2f), In(-1.10f, -3.4f), In(-1.10f, -5.1f), In(-.10f, -5.3f), In(-1.10f, -5.1f), In(-1.08f, -1.7f), In(-.72f, -.4f), In(-.62f, 1.4f)])
        {
            for (int k = 0; Vector2.Distance(at, to) > .12f; k++) { Assert.True(k < 900, $"stuck at {at - In(0, 0)} on the way to {to - In(0, 0)}"); at = yard.Step(at, Vector2.Normalize(to - at) * .03f); }
            Assert.True(yard.Free(at));
        }
        foreach (var (x, z) in ((float, float)[])[(.6f, -3), (-.52f, -2.52f), (0, -1), (-1.25f, -.8f), (.8f, 0), (-1.0f, -5.6f)]) Assert.False(yard.Free(In(x, z)), $"nothing at {x}, {z}");
        // Leaning on everything in turn never gets one behind the counter or through a wall.
        for (int k = 0; k < 40; k++)
        {
            var r = new Rand((ulong)k); at = In(-1.0f, -1.6f); float a = 0;
            for (int i = 0; i < 3000; i++) { if (i % 60 == 0) a = r.Range(0, 6.28f); at = yard.Step(at, new Vector2(MathF.Cos(a), MathF.Sin(a)) * .03f); var p = at - In(0, 0); if (p.X < -.1f) Assert.True(p.Y < 1.5f && p.Y > -1.5f && !(p.Y > -.1f && p.X is < -.7f and > -5.0f), $"at {p}"); }
        }
    }
}
