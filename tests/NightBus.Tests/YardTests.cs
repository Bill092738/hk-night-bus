using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class YardTests
{
    private static readonly List<Seat> Seats = Seat.Load(Path.Combine(FindRoot(), "assets", "seats.json"));
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static readonly Vector2 Door = new(-1.75f, Yard.BusAt + BusStop.FrontDoor);

    [Fact]
    public void TheDoorCanBeReachedOnFootOnEveryStreet()
    {
        Parallel.For(1, 80, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i));
            Assert.True(yard.Free(Yard.Start), $"seed {i}: starts inside something");
            Assert.True(yard.Free(Door), $"seed {i}: something stands in the door");
            // Flood the platform from the start in steps of a hand's breadth.
            const float D = .12f;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var todo = new Queue<(int X, int Y)>([(0, 0)]);
            bool there = false;
            while (todo.TryDequeue(out var c) && !there)
                foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var n = (c.X + dx, c.Y + dy);
                    var p = Yard.Start + new Vector2(n.Item1, n.Item2) * D;
                    // On the platform or its kerb; walking round over the road would prove little.
                    if (p.X > -1.6f || p.Y < 40 || !yard.Free(p) || !seen.Add(n)) continue;
                    there |= Vector2.Distance(p, Door) < .3f;
                    todo.Enqueue(n);
                }
            Assert.True(there, $"seed {i}: no way to the door");
        });
    }

    [Fact]
    public void NobodyWalksThroughAnything()
    {
        var yard = new Yard(new StreetLayout(1234));
        for (int k = 0; k < 60; k++)
        {
            var r = new Rand((ulong)k);
            var s = new Stroll(yard, Yard.Start);
            float heading = 0;
            var last = s.At;
            for (int i = 0; i < 60 * 60; i++)
            {
                if (i % 40 == 0) heading = r.Range(0, 2 * MathF.PI);
                s.Update(1 / 60f, heading, 1, 0, k % 2 == 0);
                Assert.True(yard.Free(s.At), $"in something at {s.At}");
                Assert.True(Vector2.Distance(s.At, last) < Stroll.Hurry / 60 + .02f, $"jumped to {s.At}");
                last = s.At;
            }
        }
    }

    [Fact]
    public void OneSlidesAlongTheBusInsteadOfSticking()
    {
        var yard = new Yard(new StreetLayout(1234));
        var s = new Stroll(yard, new(3, 47));
        for (int i = 0; i < 240; i++) s.Update(1 / 60f, -MathF.PI / 4, 1, 0, false);      // into its side at an angle
        Assert.InRange(s.At.X, 1.27f + Yard.Shoulder - .01f, 1.6f);
        Assert.True(s.At.Y > 49);
    }

    [Fact]
    public void BoardingEndsInTheAisleAndEverySeatCanBeTakenFromThere()
    {
        var w = Walk.Board(new(-2.6f, .14f + Stroll.Eyes, 5.6f), 2.2f);
        var last = w.Look(1).Eye;
        bool paid = false;
        while (!w.Done)
        {
            w.Update(1 / 60f);
            var e = w.Look(1).Eye;
            Assert.True(Vector3.Distance(last, e) < .06f, $"jumps at {e}");
            if (e.X > -1.15f && e.X < -.9f) Assert.InRange(e.Z, 4.6f, 5.3f);        // through the door, not the wall
            paid |= w.Paid;
            last = e;
        }
        Assert.True(paid);
        Assert.Equal(Walk.LowerStand, last);
        Assert.InRange(w.Seconds, 4, 10);
        foreach (var to in Seats.Where(s => !s.Occupied))
            foreach (var at in (Vector3[])[Walk.LowerStand, Walk.UpperStand])
            {
                var q = Walk.FromAisle(at, 2, to);
                for (int i = 0; i < 60 * 60 && !q.Done; i++) q.Update(1 / 60f);
                Assert.True(q.Done && Vector3.Distance(q.Look(1).Eye, to.Eye) < 1e-3f, to.Id);
            }
        var up = Walk.ToOtherDeck(Walk.LowerStand, MathF.PI);
        while (!up.Done) up.Update(1 / 60f);
        Assert.Equal(Walk.UpperStand, up.Look(1).Eye);
        var down = Walk.ToOtherDeck(Walk.UpperStand, 0);
        while (!down.Done) down.Update(1 / 60f);
        Assert.Equal(Walk.LowerStand, down.Look(1).Eye);
    }

    [Fact]
    public void TheBusWaitsForThePlayerAndThenGoes()
    {
        var r = new Ride(Route.Default);
        r.WaitForPlayer();
        for (int i = 0; i < 20 * 120; i++) r.Update(.05f);
        Assert.Equal((RidePhase.DoorsOpen, 0f, 0f), (r.Phase, r.Doors, r.S - Route.TerminusStop));
        r.Waiting = true;
        for (int i = 0; i < 40; i++) r.Update(.05f);
        Assert.Equal(1, r.Doors);
        r.Waiting = null;
        float shut = 1;
        for (int i = 0; i < 20 * 5; i++) { r.Update(.05f); shut = Math.Min(shut, r.Doors); }
        Assert.Equal(0, shut);
        Assert.Equal((RidePhase.Driving, 1), (r.Phase, r.NextStop));
        Assert.True(r.S > Route.TerminusStop);
    }
}
