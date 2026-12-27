using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class RoomLifeTests
{
    private static string Assets { get { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!Directory.Exists(Path.Combine(d!.FullName, "assets", "modules"))) d = d.Parent; return Path.Combine(d.FullName, "assets"); } }
    private static RoomLife Life => RoomLife.Read(Path.Combine(Assets, "modules/flat_lane.json"));
    private static void Run(RoomLife l, float seconds) { for (float t = 0; t < seconds; t += .02f) l.Update(.02f); }

    [Fact]
    public void EveryLampHasASwitchAndGoesOutAndOnByItself()
    {
        var l = Life; Assert.Equal(9, l.Tints.Length);
        for (var lamp = RoomLamp.Lantern; lamp <= RoomLamp.Closet; lamp++)
        {
            var f = Assert.Single(l.Fixtures, f => f.Lamp == lamp); float before = l.Lit[(int)lamp]; float[] others = [.. l.Lit];
            Assert.NotEqual("", l.Use(f)); Run(l, 1.5f);
            Assert.Equal(1 - before, l.Lit[(int)lamp]); for (int i = 0; i < 9; i++) if (i != (int)lamp) Assert.Equal(others[i], l.Lit[i]);
            l.Use(f); Run(l, 1.5f); Assert.Equal(before, l.Lit[(int)lamp]);
        }
    }

    [Fact]
    public void EverythingHasWordsASoundAndPiecesInTheModel()
    {
        var l = Life; string model = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(Assets, "modules/flat_lane.glb")).AsSpan(20, 400000));
        foreach (var f in l.Fixtures)
        {
            Assert.All((string[])[f.ToOn.Zh, f.ToOn.En, f.ToOff.Zh, f.ToOff.En], w => Assert.NotEmpty(w)); Assert.True(f.Lo.X < f.Hi.X && f.Lo.Y < f.Hi.Y && f.Lo.Z < f.Hi.Z, f.Id);
            foreach (string s in (string[])[f.SoundOn, f.SoundOff]) if (s != "") Assert.True(File.Exists(Path.Combine(Assets, $"sounds/{s}.ogg")), s);
            foreach (var m in f.Moves) Assert.Contains($"\"name\":\"{m.Part}\"", model);
        }
    }

    [Fact]
    public void ToiletFlushesOnceAndTheDuckSpringsBack()
    {
        var l = Life; var f = l.Find("flush")!; Assert.Equal("flush", l.Use(f)); Run(l, 1); Assert.Equal("", l.Use(f)); Run(l, 7); Assert.False(f.On); Assert.Equal(0, f.At);
        var duck = l.Find("duck")!; l.Use(duck); Run(l, .2f); Assert.NotEqual(Matrix4x4.Identity, l.Poses(0).First(p => p.Part == "duck").Pose); Run(l, 1); Assert.Equal(0, duck.At);
    }

    [Fact]
    public void TheBlindGoesUpAndDownAndItsSlatsNeverCross()
    {
        var l = Life; var seen = new HashSet<float>();
        foreach (int way in (int[])[1, -1])
        {
            for (int i = 0; i < 14; i++) l.Raise(way); 
            for (int k = 0; k < 200; k++)
            {
                l.Update(.02f); var y = l.Poses(0).Where(p => p.Part == "slat").Select(p => Vector3.Transform(new Vector3(0, 1.95f, .855f), p.Pose).Y).ToArray();
                for (int i = 1; i < y.Length; i++) Assert.True(y[i] < y[i - 1], $"slat {i}");
                Assert.InRange(y[^1], 1.0f, 2.32f);
            }
            Assert.Equal(way > 0 ? 0 : 1, l.Lowered);
        }
        for (int i = 0; i < 4; i++) { l.Use(l.Find("blind")!); Run(l, 1.5f); seen.Add(MathF.Round(l.Tilt, 2)); }
        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public void ThingsGoFromTheBagToTheTableAndBack()
    {
        var l = Life; var bag = new Bag(); var with = Assert.Single(l.Spots, s => s.Thing != null); Assert.Equal(Thing.Burger, with.Thing);
        Assert.Equal((Thing.Burger, ""), RoomLife.Lift(with)); bag.Have("burger"); Assert.Equal(Thing.Burger, bag[2]); Assert.Null(RoomLife.Lift(with));
        var eye = with.At + new Vector3(.9f, .7f, .1f); var spot = l.Free(eye, with.At - eye); Assert.NotNull(spot); RoomLife.Put(spot, Thing.Keys, "", eye); Assert.True(spot.Down < 1); Run(l, 1); Assert.Equal(1, spot.Down);
        Assert.Equal(spot, l.Aim(eye, spot.At - eye).Spot); Assert.NotEqual(spot, l.Free(eye, spot.At - eye));
        Assert.All(l.Spots, s => Assert.Equal(11, s.Light.Length)); Assert.True(l.Spots.All(s => s.Light.Sum() > .02f));
    }

    [Fact]
    public void OneLiesDownAndGetsUpWhereOneStood()
    {
        var yard = new Yard(new StreetLayout(8), [0, 1, 2, 3, 4]); var home = yard.Homes[1]; var w = new Stroll(yard, home.Stair.Place(-2.4f, .85f)); var stood = w.Look(0, 0).Eye;
        var p = new Vector3(.4f, 1.1f, -2); Assert.True(Vector3.Distance(p, home.Into(home.OutOf(p))) < 1e-4f);
        var bed = Life.Find("bed")!; w.Rest(home.OutOf(bed.Eye)); for (int i = 0; i < 100; i++) w.Update(.02f, 0, 0, 0, false);
        Assert.True(Vector3.Distance(home.OutOf(bed.Eye), w.Look(0, 0).Eye) < .01f); for (int i = 0; i < 80; i++) w.Update(.02f, 0, i < 3 ? 1 : 0, 0, false);
        Assert.False(w.Resting); Assert.True(Vector3.Distance(stood, w.Look(0, 0).Eye) < .3f);
    }
}
