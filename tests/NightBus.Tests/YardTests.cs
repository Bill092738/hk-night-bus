using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class YardTests
{
    private static readonly List<Seat> Seats = Seat.Load(Path.Combine(FindRoot(), "assets", "seats.json"));
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static Vector2 Door(int lane) => new(Terminus.Kerb(lane) - .5f, Terminus.Stop(lane) + BusStop.FrontDoor);
    private static readonly int[] All = [0, 1, 2, 3, 4];

    [Fact]
    public void EveryDoorCanBeReachedOnFootOnEveryStreet()
    {
        Parallel.For(1, 60, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i), All);
            foreach (var start in (Vector2[])[Terminus.Arrival, Terminus.ByLaneZero]) Assert.True(yard.Free(start), $"seed {i}: starts inside something at {start}");
            // Flood from the board in steps of a hand's breadth, keeping to pavements and crossings.
            const float D = .12f;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var todo = new Queue<(int X, int Y)>([(0, 0)]);
            var left = All.ToHashSet();
            while (todo.TryDequeue(out var c) && left.Count > 0)
                foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var n = (c.X + dx, c.Y + dy);
                    var p = Terminus.Arrival + new Vector2(n.Item1, n.Item2) * D;
                    bool zebra = All.Any(k => Math.Abs(p.Y - Terminus.Crossing(k)) < Terminus.CrossingHalf && Math.Abs(p.X - Terminus.X(k)) < Terminus.Lane / 2 + .1f);
                    if (!(Terminus.Raised(p) || zebra) || !yard.Free(p) || !seen.Add(n)) continue;
                    left.RemoveWhere(k => Vector2.Distance(p, Door(k)) < .3f);
                    todo.Enqueue(n);
                }
            Assert.True(left.Count == 0, $"seed {i}: no way to bay {string.Join(", ", left.Select(Terminus.Letter))}");
        });
    }

    [Fact]
    public void TheLinesOnTheGroundLeadToTheDoors()
    {
        Parallel.For(1, 40, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i), All);
            foreach (int lane in All)
            {
                var at = Terminus.Arrival;
                foreach (var to in Terminus.Path(lane).Skip(1).Append(Door(lane)))
                    for (int k = 0; Vector2.Distance(at, to) > .3f; k++)
                    {
                        Assert.True(k < 2000, $"seed {i}, bay {Terminus.Letter(lane)}: stuck at {at} on the way to {to}");
                        at = yard.Step(at, Vector2.Normalize(to - at) * .05f);
                    }
            }
        });
    }

    [Fact]
    public void EveryTaxiCanBeReachedAndWalkedRoundOnEveryStreet()
    {
        Parallel.For(1, 40, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i), All);
            const float D = .12f;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var todo = new Queue<(int X, int Y)>([(0, 0)]);
            // Beside its left rear door, and on the far side of it.
            var left = Enumerable.Range(0, Cab.Stand.Length).SelectMany(k => new[] { Cab.Beside, new(1.5f, 0, 0) }.Select(p => Cab.OutOf(k, p)).Select(p => new Vector2(p.X, p.Z))).ToHashSet();
            while (todo.TryDequeue(out var c) && left.Count > 0)
                foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var n = (c.X + dx, c.Y + dy);
                    var p = Terminus.Arrival + new Vector2(n.Item1, n.Item2) * D;
                    if (!yard.Free(p) || !seen.Add(n)) continue;
                    left.RemoveWhere(q => Vector2.Distance(p, q) < .15f);
                    todo.Enqueue(n);
                }
            Assert.True(left.Count == 0, $"seed {i}: no way to {string.Join(", ", left)}");
            // Not onto the way of the buses, whatever one does.
            var at = new Vector2(-8, 100);
            for (int k = 0; k < 400; k++) at = yard.Step(at, new(.06f, k % 90 < 45 ? .04f : -.04f));
            Assert.True(at.X <= Yard.StandTo + .001f && yard.Free(at), $"seed {i}: got to {at}");
        });
    }

    [Fact]
    public void OneGetsIntoATaxiThroughItsDoorAndOutAgain()
    {
        foreach (var from in (Vector3[])[new(-2.6f, 1.76f, -.4f), new(-1.6f, 1.76f, -1.9f), new(-2.0f, 1.76f, .9f)])
            foreach (var w in (Walk[])[Walk.IntoTaxi(from, 1.2f), Walk.OutOfTaxi()])
            {
                var last = w.Look(1).Eye;
                while (!w.Done)
                {
                    w.Update(1 / 60f);
                    var e = w.Look(1).Eye;
                    Assert.True(Vector3.Distance(last, e) < .06f, $"jumps at {e}");
                    if (e.X > -1 && e.X < -.60f) { Assert.InRange(e.Z, -.92f, -.16f); Assert.InRange(e.Y, .95f, 1.40f); }       // between its frames, under the roof
                    last = e;
                }
                Assert.InRange(w.Seconds, 2, 9);
            }
        for (int k = 0; k < Cab.Stand.Length; k++) Assert.True(Vector3.Distance(Cab.Into(k, Cab.OutOf(k, Cab.Eye)), Cab.Eye) < 1e-4f);
    }

    [Fact]
    public void TheNearestBusIsTheOneOnesPlatformBelongsTo()
    {
        int Near(Vector2 p) => All.MinBy(i => Terminus.Walk(p, i));
        Assert.Equal(4, Near(Terminus.Arrival));
        Assert.Equal(0, Near(Terminus.ByLaneZero));
        foreach (int lane in All) Assert.Equal(lane, Near(Door(lane)));
    }

    [Fact]
    public void EveryBusHasRoomOnItsWayOut()
    {
        Parallel.For(1, 40, i =>
        {
            // Nothing but the bus's own way: no other bus, no sign, nobody.
            var yard = new Yard(new StreetLayout((ulong)i), []);
            foreach (int lane in All)
                for (float s = Terminus.Stop(lane) - 24; s < Terminus.Front; s += .5f)
                {
                    // Both axles follow the lane; the corners swing out a little.
                    float a = Terminus.Way(lane, s + 3.6f), b = Terminus.Way(lane, s - 3.6f);
                    var ahead = Vector2.Normalize(new(a - b, 7.2f));
                    var mid = new Vector2((a + b) / 2, s);
                    var across = new Vector2(ahead.Y, -ahead.X);
                    foreach (float z in (float[])[-6.05f, -4, -2, 0, 2, 4, 6.05f])
                        foreach (float x in (float[])[-1.25f, 1.25f])
                        {
                            var p = mid + ahead * z + across * x;
                            if (p.Y > Terminus.Front - 1 || p.Y < StreetLayout.TerminusBack + 3) continue;
                            Assert.True(yard.Free(p), $"seed {i}, bay {Terminus.Letter(lane)}: something at {p}, bus at {s}");
                            Assert.False(Terminus.Raised(p), $"bay {Terminus.Letter(lane)}: over the kerb at {p}, bus at {s}");
                        }
                }
            foreach (int lane in All)
            {
                // Nothing sharper than a bus of twelve metres can turn.
                for (float s = Terminus.Stop(lane); s < Terminus.Merged + 5; s++) Assert.True(Math.Abs(Terminus.Way(lane, s + 1) - 2 * Terminus.Way(lane, s) + Terminus.Way(lane, s - 1)) < 1 / 15f);
                Assert.Equal(0, Terminus.Way(lane, Terminus.Merged), 4);
            }
        });
    }

    [Fact]
    public void ARideFromAnyBayCallsAtTheSameStops()
    {
        foreach (int lane in All)
        {
            var r = new Ride(Route.Default, 0, Terminus.Stop(lane));
            var stops = new List<int>();
            for (int i = 0; i < 20 * 900 && r.Ended <= 0; i++)
            {
                if (r.Phase == RidePhase.DoorsOpen && (stops.Count == 0 || stops[^1] != r.NextStop)) stops.Add(r.NextStop);
                r.Update(.05f);
            }
            Assert.Equal([0, 1, 2, 3], stops);
            // Saved before it has left, and taken up again.
            var q = new Ride(Route.Default, 0, Terminus.Stop(lane));
            var again = new Ride(Route.Default, 0, Terminus.Stop(lane));
            again.Restore(q.State);
            Assert.Equal((q.S, q.Phase, q.NextStop), (again.S, again.Phase, again.NextStop));
        }
    }

    [Fact]
    public void NobodyWalksThroughAnything()
    {
        var yard = new Yard(new StreetLayout(1234), All);
        for (int k = 0; k < 60; k++)
        {
            var r = new Rand((ulong)k);
            var s = new Stroll(yard, k % 3 == 0 ? Terminus.ByLaneZero : Terminus.Arrival);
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
        var yard = new Yard(new StreetLayout(1234), All);
        var s = new Stroll(yard, new(2.5f, 47));
        for (int i = 0; i < 240; i++) s.Update(1 / 60f, -MathF.PI / 4, 1, 0, false);      // into its side at an angle
        Assert.InRange(s.At.X, .77f + Yard.Shoulder - .01f, 1.1f);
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
