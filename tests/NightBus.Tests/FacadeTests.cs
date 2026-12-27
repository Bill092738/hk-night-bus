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

public class CornerTests
{
    /// <summary>Two shop windows half a metre deep have no room at one corner, and a bare wall must not stand before a window.</summary>
    [Fact]
    public void NoTwoDeepFrontsMeetAtACorner()
    {
        static bool Deep(string m) => m is "tl_ground_shop" or "tl_ground_stair" or "wl_ground_b";
        for (ulong seed = 1; seed < 30; seed++)
        {
            var l = new StreetLayout(seed, RouteMaker.Make(seed));
            var ground = l.Modules.Where(m => Deep(m.Module) || m.Module is "tl_ground_shutter" or "wl_ground_a").ToList();
            foreach (var a in ground.Where(m => Deep(m.Module)))
                foreach (var b in ground)
                {
                    if (System.Numerics.Vector3.DistanceSquared(a.Pos, b.Pos) > 9 || Math.Abs(System.Numerics.Vector3.Dot(a.Facing, b.Facing)) > .95f) continue;
                    if (System.Numerics.Vector3.Dot(b.Pos - a.Pos, a.Facing) > -.1f || System.Numerics.Vector3.Dot(a.Pos - b.Pos, b.Facing) > -.1f) continue;
                    var u = System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY, a.Facing) * 1.5f; var v = System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY, b.Facing) * 1.5f;
                    float gap = new[] { a.Pos + u - b.Pos - v, a.Pos + u - b.Pos + v, a.Pos - u - b.Pos - v, a.Pos - u - b.Pos + v }.Min(d => MathF.Sqrt(d.X * d.X + d.Z * d.Z));
                    if (gap < .25f) Assert.True(!Deep(b.Module) && b.Scale.Z < .7f, $"seed {seed}: {a.Module} and {b.Module} meet at {a.Pos}");
                }
        }
    }
}
