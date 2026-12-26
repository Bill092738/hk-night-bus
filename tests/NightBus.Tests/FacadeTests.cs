using NightBus.Core;

namespace NightBus.Tests;

public class FacadeTests
{
    [Fact]
    public void FrontsAreVariedAndKeepToTheRules()
    {
        var kinds = new Dictionary<Facade.Kind, int>();
        for (int i = 0; i < 4000; i++)
        {
            var r = new Rand((ulong)i);
            int bays = 2 + i % 3, floors = 4 + i % 14;
            bool flank = i % 5 == 0;
            var f = Facade.Of(ref r, bays, floors, flank);
            kinds[f.Style] = kinds.GetValueOrDefault(f.Style) + 1;
            Assert.Equal((bays, bays), (f.Column.Length, f.Out.Length));
            Assert.InRange(f.StepFrom, floors - 2, floors);
            Assert.All(f.Out, d => Assert.InRange(d, flank ? 0 : -2, 1));
            Assert.All(Enumerable.Range(0, bays), b => Assert.InRange(f.Reach(b), .3f, 2));
            if (f.Escape >= 0) Assert.Equal(0, f.Out[f.Escape]);
        }
        Assert.Equal(Enum.GetValues<Facade.Kind>().Length, kinds.Count);
        Assert.All(kinds.Values, n => Assert.InRange(n, 150, 1400));
    }

    [Fact]
    public void AStreetHasNarrowTowersAndFewFlatFronts()
    {
        int tall = 0, plots = 0, raised = 0;
        for (ulong s = 1; s <= 20; s++)
        {
            var l = new StreetLayout(s);
            var old = l.Plots.Where(p => p.District == District.OldTown).ToList();
            (plots, tall, raised) = (plots + old.Count, tall + old.Count(p => p.Floors > 10), raised + l.Masses.Count(m => m.Raised));
            Assert.All(old.Where(p => p.Floors > 10), p => Assert.Equal(2, p.Bays));
        }
        Assert.InRange(tall / (float)plots, .08f, .40f);
        Assert.True(raised > plots * 2);
    }

    [Fact]
    public void SmallShopsSellWhatTheirSignSays()
    {
        foreach (var l in new[] { new StreetLayout(28), new StreetLayout(1234, RouteMaker.Make(1234)) })
        {
            int seen = 0;
            foreach (var m in l.Modules.Where(m => m.Goods > 0))
            {
                var above = l.Signs.Where(g => g.Kind == SignKind.Fascia).MinBy(g => System.Numerics.Vector3.Distance(g.Centre, m.Pos + System.Numerics.Vector3.UnitY * 3.18f));
                Assert.Equal(m.Goods - 1, above!.Cell);
                seen++;
            }
            Assert.True(seen > 20);
        }
    }
}
