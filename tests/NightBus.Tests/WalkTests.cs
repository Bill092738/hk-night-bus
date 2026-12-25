using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class WalkTests
{
    private static readonly List<Seat> Seats = Seat.Load(Path.Combine(FindRoot(), "assets", "seats.json"));
    private static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent; return d.FullName; }
    private static Seat At(string id) => Seats.Find(s => s.Id == id)!;

    private static List<Vector3> Go(Walk w, float dt = 1 / 60f, float bobbing = 0)
    {
        var way = new List<Vector3> { w.Look(bobbing).Eye };
        for (int i = 0; i < 60 / dt && !w.Done; i++) { w.Update(dt); way.Add(w.Look(bobbing).Eye); }
        Assert.True(w.Done);
        return way;
    }

    [Fact]
    public void EveryFreeSeatCanBeReachedFromEveryOther()
    {
        var free = Seats.Where(s => !s.Occupied).ToList();
        Parallel.ForEach(free, a =>
        {
            foreach (var b in free.Where(b => b != a))
            {
                var w = new Walk(a, b);
                var way = Go(w, 1 / 30f, 1);
                string who = $"{a.Id} to {b.Id}";
                Assert.True(Vector3.Distance(way[^1], b.Eye) < 1e-3f, who);
                Assert.Equal((0, 0), (w.Heading, w.Pitch));
                for (int i = 1; i < way.Count; i++) Assert.True(Vector3.Distance(way[i - 1], way[i]) < .06f, $"{who} jumps at {way[i]}");
                foreach (var p in way) Assert.True(Clear(p), $"{who} is in the way of something at {p}");
            }
        });
    }

    /// <summary>Room for a head and shoulders: under the ceilings, not through seats, the stairwell's walls or the floor between the decks.</summary>
    private static bool Clear(Vector3 p)
    {
        bool well = p.X > .33f && p.X < 1.15f && p.Z is > 1.0f and < 3.2f;
        if (Math.Abs(p.X) > 1.1f) return false;
        if (well) return p.Y > .35f + 1.2f && p.Y < 4.2f;
        if (p.Y > 2.42f ? p.Y > 4.18f || p.Y < 3.4f : p.Y > 2.22f || p.Y < 1.4f) return false;
        // Over the backs of the seats, which are 1.07 m high.
        foreach (var s in Seats)
            if (Math.Abs(p.Y - s.Y - 1.2f) < .7f && Math.Abs(p.X - s.X) < .24f && p.Z > s.Z - .40f && p.Z < s.Z - .20f) return false;
        return true;
    }

    [Fact]
    public void ItTakesAsLongAsWalkingTakes()
    {
        Assert.InRange(new Walk(At("U01A"), At("U01B")).Seconds, 2.5f, 5);
        Assert.InRange(new Walk(At("U05A"), At("U12A")).Seconds, 9, 16);
        Assert.InRange(new Walk(At("U01A"), At("L09A")).Seconds, 18, 32);
    }

    [Fact]
    public void TheWayIsTheSameAtAnyFrameRate()
    {
        foreach (float dt in (float[])[1 / 144f, 1 / 24f])
        {
            var (a, b) = (new Walk(At("U01A"), At("L09A")), new Walk(At("U01A"), At("L09A")));
            for (int i = 0; i < 48; i++) { for (int k = 0; k < 5; k++) a.Update(.05f); for (float t = 0; t < .25f - dt / 2; t += dt) b.Update(dt); }
            Assert.True(Vector3.Distance(a.Look(1).Eye, b.Look(1).Eye) < .03f);
        }
    }

    [Fact]
    public void StepsAreCountedAndStairsTakeOneEach()
    {
        var w = new Walk(At("L04C"), At("U05B"));
        int before = -1, after = 0;
        while (!w.Done) { w.Update(1 / 60f); if (w.OnStairs) { if (before < 0) before = w.Footfalls; after = w.Footfalls; } }
        Assert.InRange(after - before, 8, 11);
    }

    [Fact]
    public void BobbingSwaysAndCanBeTurnedOff()
    {
        float Rough(float bobbing)
        {
            var w = new Walk(At("U05A"), At("U12A"));
            float sum = 0, roll = 0;
            var last = w.Look(bobbing).Eye;
            float lastRise = 0;
            while (!w.Done) { w.Update(1 / 60f); var (e, r, _) = w.Look(bobbing); float rise = e.Y - last.Y; sum += Math.Abs(rise - lastRise); (last, lastRise) = (e, rise); roll = Math.Max(roll, Math.Abs(r)); }
            Assert.InRange(roll, bobbing > 0 ? .008f : 0, bobbing > 0 ? .02f : 0);
            return sum;
        }
        Assert.True(Rough(1) > 5 * Rough(0));
    }

    [Fact]
    public void DownstairsTheEyesAreOnTheSteps()
    {
        var w = new Walk(At("U02A"), At("L04C"));
        float low = 0;
        while (!w.Done) { w.Update(1 / 60f); if (w.OnStairs) low = Math.Min(low, w.Pitch); }
        Assert.InRange(low, -.80f, -.6f);
        var s = new Walk(At("U02A"), At("L04C"));
        s.Update(3);
        s.Skip();
        Assert.True(s.Done && s.Look(1).Eye == At("L04C").Eye);
    }

    [Fact]
    public void TheDotPicksTheSeatItIsOn()
    {
        var own = At("U10B");
        Ray To(Vector3 p) { var d = p - own.Eye; return Ray.Looking(own.Eye, MathF.Atan2(d.X, d.Z), MathF.Atan2(d.Y, new Vector2(d.X, d.Z).Length())); }
        Seat? Pick(string id, float y) { var s = At(id); return To(new(s.X, s.Y + y, s.Z)).Seat(Seats.Where(x => x.Deck == own.Deck), own); }
        Assert.Equal("U09C", Pick("U09C", .8f)?.Id);
        Assert.Equal("U11B", Pick("U11B", .5f)?.Id);         // looking back
        Assert.Null(Pick("U09B", .8f));                      // somebody sits there
        Assert.Null(Ray.Looking(own.Eye, 0, 1).Seat(Seats, own));
        Assert.Equal(0, new Ray(Vector3.Zero, Vector3.UnitX).Box(-Vector3.One, Vector3.One));
        Assert.Null(new Ray(Vector3.Zero, Vector3.UnitX).Box(new(-3, -1, -1), new(-2, 1, 1)));
    }
}
