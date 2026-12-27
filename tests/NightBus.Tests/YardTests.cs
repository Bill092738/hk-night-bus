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
    public void TheLanesLeadRoundTheBlockAndNowhereElse()
    {
        // Their walls close: nowhere two houses overlap a lane, and no lane ends in the open.
        foreach (var p in StreetLayout.Passages) foreach (var b in StreetLayout.Blocks) Assert.False(p.X0 < b.X1 - .01f && p.X1 > b.X0 + .01f && p.Y0 < b.Y1 - .01f && p.Y1 > b.Y0 + .01f, $"{p} runs into {b}");
        Parallel.For(1, 20, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i), All);
            const float D = .1f;
            Vector2 At((int X, int Y) c) => new Vector2(-29, 50) + new Vector2(c.X, c.Y) * D;
            HashSet<(int, int)> Flood(Func<Vector2, bool> open)
            {
                var seen = new HashSet<(int, int)> { (0, 0) }; var todo = new Queue<(int X, int Y)>([(0, 0)]);
                while (todo.TryDequeue(out var c))
                    foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                    {
                        var n = (c.X + dx, c.Y + dy); var p = At(n);
                        if (p.X < -27.5f && open(p) && yard.Free(p) && seen.Add(n)) todo.Enqueue(n);
                    }
                return seen;
            }
            bool Reaches(HashSet<(int, int)> seen, float x, float y) => seen.Any(c => Vector2.Distance(At(c), new(x, y)) < .3f);
            Assert.True(yard.Free(At((0, 0))));
            var walker = Terminus.Arrival;
            foreach (var to in StreetLayout.LaneTour)
                for (int k = 0; Vector2.Distance(walker, to) > .3f; k++) { Assert.True(k < 1500, $"seed {i}: stuck at {walker} on the way to {to}"); walker = yard.Step(walker, Vector2.Normalize(to - walker) * .05f); }
            // Without the pavement in front: in on the left, all the way round, and out on the right.
            var inside = Flood(p => p.X < -31.2f || p.Y < 52);
            foreach (var (x, y) in ((float, float)[])[(-59.2f, 49.5f), (-41.5f, 60), (-53.5f, 60), (-53.4f, 72), (-47, 73.4f), (-33, 79.5f)]) Assert.True(Reaches(inside, x, y), $"seed {i}: no way to {x}, {y}");
            // The block in the middle can be walked round: shut either side of it and the other still leads to the yard.
            Assert.True(Reaches(Flood(p => !(p.X < -52 && p.Y is > 58 and < 60)), -53.4f, 72) && Reaches(Flood(p => !(p.X is > -43 and < -40 && p.Y is > 58 and < 59) && p.Y < 79), -47, 73.4f), $"seed {i}: not a ring");
            Assert.All(inside.Select(At).Where(p => p.X < StreetLayout.TerminusLeft && yard.Climb(p) == null && Yard.Inside(p) == null), p => Assert.Contains(StreetLayout.Passages, q => p.X > q.X0 - .01f && p.X < q.X1 + .01f && p.Y > q.Y0 - .01f && p.Y < q.Y1 + .01f));
        });
    }

    [Fact]
    public void TheBlockBehindThePlatformsCanBeWalkedThroughAndRound()
    {
        // Its long side is a whole number of shopfronts, and looks the way the platforms are set back.
        Assert.Equal(30, Vector2.Distance(Terminus.BlockWalls[1], Terminus.BlockWalls[2]), 3); Assert.Equal(27, Vector2.Distance(Terminus.BlockWalls[1], Terminus.BlockTip[0]), 3);
        Assert.InRange(Vector2.Dot(Terminus.Slant, Vector2.Normalize(new(Terminus.Lane + Terminus.Platform, Terminus.SetBack))), .999f, 1);
        Parallel.For(1, 20, i =>
        {
            var yard = new Yard(new StreetLayout((ulong)i), All);
            var at = StreetLayout.BlockTour[0]; Assert.True(yard.Free(at), $"starts inside something at {at}");
            foreach (var to in StreetLayout.BlockTour.Append(StreetLayout.BlockTour[0]))
                for (int k = 0; Vector2.Distance(at, to) > .3f; k++) { Assert.True(k < 1500, $"seed {i}: stuck at {at} on the way to {to}"); at = yard.Step(at, Vector2.Normalize(to - at) * .05f); }
            // Nobody gets into a house: everywhere within the walls one can stand, there is a lane.
            for (float x = Terminus.BlockAt.X + .1f; x < Terminus.BlockWalls[2].X; x += .2f)
                for (float y = Terminus.BlockAt.Y + .1f; y < Terminus.BlockWalls[2].Y; y += .2f)
                {
                    var p = new Vector2(x, y);
                    // Only what somebody could have walked to; deep inside nothing is marked.
                    if (Vector2.Dot(p - Terminus.BlockWalls[1], Terminus.SlantOut) > -.4f || !StreetLayout.Passages.Any(q => p.X > q.X0 - .4f && p.X < q.X1 + .4f && p.Y > q.Y0 - .4f && p.Y < q.Y1 + .4f) || !yard.Free(p)) continue;
                    Assert.True(StreetLayout.Passages.Any(q => p.X > q.X0 - .01f && p.X < q.X1 + .01f && p.Y > q.Y0 - .01f && p.Y < q.Y1 + .01f), $"seed {i}: into the wall at {p}");
                }
        });
    }

    [Fact]
    public void EveryBusFindsItsWayInPastTheBlock()
    {
        var yard = new Yard(new StreetLayout(3), []);
        foreach (int lane in All)
        {
            // Straight in, round one bend, along the slanting houses, and round another into the lane. Bay A lies the other way, with room for a wider one.
            float over = Terminus.X(lane) - Terminus.EntryX, end = Terminus.From(lane == 4 ? 3 : lane) + 1, R = lane == 4 ? 25 : 14;
            float most = MathF.Acos(.8f), bend = Math.Min(most, MathF.Acos(1 - Math.Abs(over) / (2 * R))), run = Math.Max(0, (Math.Abs(over) - 2 * R * (1 - MathF.Cos(bend))) / MathF.Max(.01f, MathF.Sin(bend)));
            float from = end - 2 * R * MathF.Sin(bend) - run * MathF.Cos(bend);
            Vector2 Way(float t)
            {
                Vector2 p; float a = R * bend;
                if (t < 0) p = new(0, t);
                else if (t < a) p = new(R * (1 - MathF.Cos(t / R)), R * MathF.Sin(t / R));
                else if (t < a + run) p = new Vector2(R * (1 - MathF.Cos(bend)), R * MathF.Sin(bend)) + new Vector2(MathF.Sin(bend), MathF.Cos(bend)) * (t - a);
                else if (t < 2 * a + run) { float q = (2 * a + run - t) / R; p = new(Math.Abs(over) - R * (1 - MathF.Cos(q)), end - from - R * MathF.Sin(q)); }
                else p = new(Math.Abs(over), end - from + t - 2 * a - run);
                return new(Terminus.EntryX + p.X * MathF.Sign(over), from + p.Y);
            }
            for (float t = -30; t < 60; t += .5f)
            {
                Vector2 front = Way(t + 3.6f), back = Way(t - 3.6f), d = Vector2.Normalize(front - back), side = new(d.Y, -d.X), mid = (front + back) / 2;
                foreach (float z in (float[])[-6, -4, -2, 0, 2, 4, 6])
                    foreach (int e in (int[])[-1, 1])
                    {
                        var p = mid + d * z + side * (e * StreetLayout.BusHalfWidth);
                        if (p.Y < StreetLayout.TerminusBack + 2.1f || p.Y > Terminus.Stop(lane)) continue;
                        Assert.False(Terminus.Raised(p), $"bay {Terminus.Letter(lane)}: over a kerb at {p}"); Assert.True(yard.Free(p), $"bay {Terminus.Letter(lane)}: something at {p}");
                    }
            }
        }
    }

    [Fact]
    public void TheShopsAreAtHomeAtTheTerminus()
    {
        foreach (ulong seed in (ulong[])[1, 28, 1234])
        {
            var l = new StreetLayout(seed); var o = l.Path.At(0);
            foreach (string shop in HomeShop.All.Select(s => new Shop(s.Kind, 0, 0, 0, 0, default, default).Module))
                Assert.Contains(l.Modules, m => m.Module == shop && MathF.Abs(Vector3.Dot(m.Pos - o.Pos, o.Right) - StreetLayout.TerminusLeft) < .1f && Vector3.Dot(m.Pos - o.Pos, o.Forward) is > 40 and < 95);
            // The same every evening.
            var first = new StreetLayout(2); var f = first.Path.At(0);
            string[] Side(StreetLayout q) => [.. q.Modules.Where(m => (m.Module.StartsWith("tl_") || m.Module.StartsWith("wl_")) && Vector3.Dot(m.Pos - q.Path.At(0).Pos, q.Path.At(0).Right) < StreetLayout.TerminusLeft + .5f && Vector3.Dot(m.Pos - q.Path.At(0).Pos, q.Path.At(0).Forward) is > -40 and < 100).Select(m => $"{m.Module} {m.Pos} {m.Seed}")];
            Assert.Equal(Side(first), Side(l));
        }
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
