using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class CoreTests
{
    private static string Assets
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (!Directory.Exists(Path.Combine(d!.FullName, "assets", "modules"))) d = d.Parent;
            return Path.Combine(d.FullName, "assets");
        }
    }

    [Fact]
    public void HashIsPinned()
    {
        // If this changes, every saved seed changes: bump StreetLayout.GeneratorVersion.
        Assert.Equal(16294208416658607535UL, Hash.Mix(0));
        Assert.NotEqual(Hash.Of(1, Layer.Plot, 2, 3), Hash.Of(1, Layer.Plot, 3, 2));
        Assert.NotEqual(Hash.Of(1, Layer.Plot, 2), Hash.Of(1, Layer.Sign, 2));
    }

    [Fact]
    public void ThousandSeedsPassAndDiffer()
    {
        var prints = new System.Collections.Concurrent.ConcurrentBag<ulong>();
        Parallel.For(0, 1000, i =>
        {
            var l = new StreetLayout((ulong)i);
            Assert.Empty(LayoutCheck.Run(l));
            prints.Add(l.Fingerprint());
        });
        Assert.Equal(1000, prints.Distinct().Count());
    }

    [Fact]
    public void SameSeedSameStreet() => Assert.Equal(new StreetLayout(77).Fingerprint(), new StreetLayout(77).Fingerprint());

    // The checker must actually catch faults, or a thousand passes mean nothing.
    [Fact]
    public void CheckerCatchesSignInBusPath()
    {
        var l = new StreetLayout(1);
        l.Signs.Add(l.Signs[0] with { Kind = SignKind.Blade, X = 1, Y = 3.5f, W = 2, H = 1 });
        Assert.Contains(LayoutCheck.Run(l), e => e.Contains("bus envelope"));
    }

    [Fact]
    public void CheckerCatchesFloatingPlotAndHole()
    {
        var l = new StreetLayout(1);
        l.Plots[3] = l.Plots[3] with { BaseY = l.Plots[3].BaseY + 2 };
        l.Plots.RemoveAt(6);
        var e = LayoutCheck.Run(l);
        Assert.Contains(e, x => x.Contains("floats"));
        Assert.Contains(e, x => x.Contains("hole"));
    }

    [Fact]
    public void RideCoversTheStreetAndStops()
    {
        var r = new Ride(Route.Default);
        float last = r.S;
        for (int i = 0; i < 60 * 300 && r.Ended <= 0; i++)
        {
            r.Update(1 / 60f);
            Assert.True(r.S >= last && r.Speed < 7);
            last = r.S;
        }
        Assert.True(r.Ended > 0);
        Assert.Equal(Route.Default.Stops[^1].S, r.S);
        Assert.InRange(r.Clock, 140, 240);
    }

    [Fact]
    public void BusCallsAtEveryStopAndNeverRunsARed()
    {
        int waited = 0;
        for (int offset = 0; offset < (int)Signals.Cycle; offset++)
        {
            var r = new Ride(Route.Default, offset);
            var line = Route.Default.Junctions.Single(j => j.Signals).StopLine;
            var served = new HashSet<int>();
            bool stopped = false;
            float hardest = 0;
            for (int i = 0; i < 60 * 300 && r.Ended <= 0; i++)
            {
                float s = r.S, v = r.Speed;
                r.Update(1 / 60f);
                hardest = Math.Max(hardest, (v - r.Speed) * 60);
                if (r.Phase == RidePhase.AtSignal) stopped = true;
                if (r.Phase == RidePhase.DoorsOpen) { served.Add(r.NextStop); Assert.Equal(Route.Default.Stops[r.NextStop].S, r.S); }
                if (r.Speed > 0) Assert.True(r.Doors == 0, "moving with the doors open");
                var j = Route.Default.Junctions.Single(x => x.Signals);
                if (r.S + Ride.HalfLength > j.NearCrossing && r.S - Ride.HalfLength < j.NearCrossing + Junction.CrossingWidth)
                    for (int w = 0; w < Signals.Walkers; w++)
                        Assert.True(Math.Abs(Signals.WalkerAt(r.Clock, offset, w) - .5f) * Signals.WalkDistance > StreetLayout.BusHalfWidth + .5f, $"walker under the bus, offset {offset}");
                if (s + Ride.HalfLength < line && r.S + Ride.HalfLength >= line)
                    Assert.True(r.SignalPhase < Signals.MainGreen + Signals.Amber, $"crossed on red, offset {offset}");
            }
            Assert.Equal(Route.Default.Stops.Count, served.Count);
            Assert.True(hardest < 4, $"braked at {hardest:F1} m/s2, offset {offset}");
            if (stopped) waited++;
        }
        Assert.InRange(waited, 10, 40);
    }

    [Fact]
    public void SignalsNeverConflict()
    {
        for (float t = 0; t < Signals.Cycle; t += .05f)
        {
            Assert.False(Signals.MainMayGo(t) && (Signals.SideMayGo(t) || Signals.On(Lens.PedGreen, t)));
            Assert.True(Signals.On(Lens.MainRed, t) || Signals.On(Lens.MainAmber, t) || Signals.On(Lens.MainGreen, t));
            Assert.False(Signals.On(Lens.MainRed, t) && Signals.On(Lens.MainGreen, t));
            Assert.True(Signals.On(Lens.SideRed, t) || Signals.On(Lens.SideAmber, t) || Signals.On(Lens.SideGreen, t));
        }
    }

    [Fact]
    public void WalkersOnlyCrossOnGreenAndNeverJump()
    {
        for (int w = 0; w < Signals.Walkers; w++)
            for (float t = 0; t < Signals.Cycle * 3; t += .05f)
            {
                float a = Signals.WalkerAt(t, 7, w), b = Signals.WalkerAt(t + .05f, 7, w);
                Assert.True(Math.Abs(b - a) * Signals.WalkDistance < .08f, "jumped");
                if (a is > .01f and < .99f) Assert.InRange(Signals.Phase(t, 7), Signals.SideFrom, 41);
            }
    }

    [Fact]
    public void WeatherIsHeavySmoothAndRepeatable()
    {
        double sum = 0; int n = 0, bursts = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            Weather a = new(seed), b = new(seed);
            float last = a.Rain, flow = 0;
            for (int i = 0; i < 60 * 240; i++)
            {
                a.Update(1 / 60f, 5); b.Update(1 / 60f, 5);
                Assert.InRange(a.Rain, Weather.Low - .01f, 1);
                Assert.True(Math.Abs(a.Rain - last) < .01f, "rain jumped");
                Assert.True(a.GlassFlow > flow);
                foreach (float x in (float[])[a.Wet, a.Puddles, a.Glass]) Assert.InRange(x, 0, 1);
                (last, flow) = (a.Rain, a.GlassFlow);
                sum += a.Rain; n++;
                if (a.Rain > .95f) bursts++;
            }
            Assert.Equal(a.Rain, b.Rain);
        }
        Assert.InRange(sum / n, .68, .85);
        Assert.InRange(bursts / (double)n, .02, .25);
    }

    [Fact]
    public void StreetStaysWetAfterTheRainStops()
    {
        var w = new Weather(1, WeatherMode.Storm) { Mode = WeatherMode.Clear };
        for (int i = 0; i < 60 * 30; i++) w.Update(1 / 60f, 5);
        Assert.True(w.Rain < .01f && w.Puddles > .7f && w.Wet > .6f && w.Glass is > .05f and < .5f);
        w.Fixed = .4f;
        w.Settle();
        Assert.Equal(.4f, w.Rain);
        w.Mode = WeatherMode.Storm;
        Assert.Equal(1, w.Target);
    }

    [Fact]
    public void CheckerCatchesFurnitureInTheRoad()
    {
        var l = new StreetLayout(1);
        l.Modules.Add(new("stop_pole", l.Path.At(300).At(-1, 0), Vector3.UnitX, Vector3.One, 0, 0, 0));
        Assert.Contains(LayoutCheck.Run(l), x => x.Contains("stop_pole"));
    }

    [Fact]
    public void ShopsAreFewVariedAndNearTheStops()
    {
        foreach (var l in Enumerable.Range(1, 60).Select(i => new StreetLayout((ulong)i)))
        {
            Assert.InRange(l.Shops.Count, 3, 24);
            Assert.Equal(3, l.Shops.Select(x => x.Kind).Where(k => k != ShopKind.Bakery).Distinct().Count());
            Assert.All(l.Shops, x => Assert.Single(l.Modules, m => m.Module == x.Module && m.Pos == x.Floor));
            Assert.All(Route.Default.Stops.Skip(1), b => Assert.Contains(l.Shops, x => Math.Abs(x.S - b.S) < StreetLayout.ShopNearStop));
        }
    }

    [Fact]
    public void CheckerCatchesWallsAndClutterInShops()
    {
        // Without the openings, the bend of the street must push some neighbour's wall into a room.
        int crossed = Enumerable.Range(1, 60).Count(i =>
        {
            var l = new StreetLayout((ulong)i);
            for (int k = 0; k < l.Masses.Count; k++) l.Masses[k] = l.Masses[k] with { OpenA = false, OpenB = false };
            return LayoutCheck.Run(l).Any(e => e.Contains("crosses the room"));
        });
        Assert.True(crossed > 5, $"{crossed}");
        var q = new StreetLayout(1);
        q.Modules.Add(new("ph_trashbag", q.Shops[0].Floor, Vector3.UnitX, Vector3.One, 0, 0, 0));
        Assert.Contains(LayoutCheck.Run(q), e => e.Contains("doorway blocked"));
    }

    [Fact]
    public void SeatsFitTheBus()
    {
        var seats = Seat.Load(Path.Combine(Assets, "seats.json"));
        Assert.Equal(seats.Count, seats.Select(s => s.Id).Distinct().Count());
        Assert.All(seats, s => Assert.True(Math.Abs(s.X) < 1.1f && Math.Abs(s.Z) < 5.8f));
        Assert.All(seats.Where(s => s.Deck == "upper"), s => Assert.Equal(3.6f, s.Eye.Y, 0.01f));
        for (int i = 0; i < seats.Count; i++)
            for (int j = 0; j < i; j++)
                Assert.True(Vector3.Distance(seats[i].Eye, seats[j].Eye) > .4f, $"{seats[i].Id} overlaps {seats[j].Id}");
        foreach (string id in (string[])["U01A", "U01D", "U05A", "L01A", "L09A"]) Assert.False(seats.Single(s => s.Id == id).Occupied);
    }

    [Fact]
    public void EveryModuleTheGeneratorAsksForExists()
    {
        var names = Enumerable.Range(0, 50).SelectMany(i => new StreetLayout((ulong)i).Modules).Select(m => m.Module).Where(m => m is not ("ped" or "ped_umbrella")).Append("umbrella").Distinct();
        Assert.All(names, n => Assert.True(File.Exists(Path.Combine(Assets, "modules", n + ".glb")), n));
    }

    [Fact]
    public void TheCastIsCompleteAndNeighboursDiffer()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Assets, "people/people.json")));
        var rigs = doc.RootElement.GetProperty("rigs");
        var poses = doc.RootElement.GetProperty("poses");
        Assert.All(Cast.Street.Append(Cast.Driver), who =>
        {
            Assert.True(File.Exists(Path.Combine(Assets, $"people/who_{who}.glb")) && File.Exists(Path.Combine(Assets, $"textures/who_{who}.jpg")), who);
            Assert.True(rigs.TryGetProperty(who, out _), who);
            foreach (string pose in (string[])["stand", "wait", "umbrella", "walk", "walk_umbrella", "sit", "table"]) Assert.True(poses.TryGetProperty($"{pose}_{Cast.Sex(who)}", out _), pose);
        });
        foreach (var l in Enumerable.Range(1, 40).Select(i => new StreetLayout((ulong)i)))
        {
            var people = l.Modules.Where(m => m.Module is "ped" or "ped_umbrella").ToList();
            Assert.All(people, m => Assert.InRange(m.Palette, 0, Cast.Street.Length - 1));
            foreach (var a in people) Assert.DoesNotContain(people, b => a != b && a.Palette == b.Palette && Vector3.Distance(a.Pos, b.Pos) < 4);
        }
    }

    [Fact]
    public void BlockersAgreeWithTestingEveryTriangle()
    {
        var r = new Random(5);
        Vector3 At(float size) => new((r.NextSingle() - .5f) * size, (r.NextSingle() - .5f) * size, (r.NextSingle() - .5f) * size);
        var corners = new List<Vector3>();
        for (int i = 0; i < 600; i++) { var c = At(20); corners.AddRange([c, c + At(3), c + At(3)]); }
        for (int i = 0; i < 100; i++) corners.AddRange([Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);      // many in one place must not upset the tree
        var tree = new Blockers(corners);
        int blocked = 0;
        for (int i = 0; i < 1500; i++)
        {
            Vector3 a = At(24), b = At(24), d = Vector3.Normalize(b - a);
            float reach = Vector3.Distance(a, b);
            bool any = corners.Chunk(3).Any(t => new Blockers(t).Between(a, d, reach));
            Assert.Equal(any, tree.Between(a, d, reach));
            if (any) blocked++;
        }
        Assert.InRange(blocked, 150, 1350);
        Assert.False(new Blockers([]).Between(Vector3.Zero, Vector3.UnitX, 5));
    }

    [Fact]
    public void ThePresetsAreCompleteAndTheNightIsClose()
    {
        foreach (string n in (string[])["seafront", "oldtown", "walled", "highway", "room"])
        {
            string file = Path.Combine(Assets, $"presets/{n}.json");
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            Assert.All(typeof(Preset).GetProperties(), p => Assert.True(doc.RootElement.TryGetProperty(char.ToLowerInvariant(p.Name[0]) + p.Name[1..], out _), $"{n} lacks {p.Name}"));
            Assert.InRange(Preset.Load(file).ViewDistance, 40, 200);
        }
    }

    [Fact]
    public void PresetRoundTripsAndBlends()
    {
        string tmp = Path.GetTempFileName();
        try
        {
            new Preset { FogDensity = .05f, FogColor = [1, 2, 3] }.Save(tmp);
            var p = Preset.Load(tmp);
            Assert.Equal(.05f, p.FogDensity);
            var mid = Preset.Lerp(p, new Preset { FogDensity = .01f, FogColor = [3, 2, 1] }, .5f);
            Assert.Equal(.03f, mid.FogDensity, 1e-5f);
            Assert.Equal([2, 2, 2], mid.FogColor);
        }
        finally { File.Delete(tmp); }
    }
}
