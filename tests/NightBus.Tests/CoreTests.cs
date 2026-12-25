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
        var r = new Ride();
        float last = r.S;
        for (int i = 0; i < 60 * 180 && r.Ended <= 0; i++)
        {
            r.Update(1 / 60f);
            Assert.True(r.S >= last && r.Speed < 7);
            last = r.S;
        }
        Assert.True(r.Ended > 0);
        Assert.Equal(StreetLayout.RideTo, r.S);
        Assert.InRange(r.Clock, 45, 100);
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
        var names = Enumerable.Range(0, 50).SelectMany(i => new StreetLayout((ulong)i).Modules).Select(m => m.Module).Distinct();
        Assert.All(names, n => Assert.True(File.Exists(Path.Combine(Assets, "modules", n + ".glb")), n));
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
