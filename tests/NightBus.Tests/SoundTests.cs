using NightBus.Core;

namespace NightBus.Tests;

public class SoundTests
{
    private static Clip Tone(float seconds, float hertz = 440) => new([.. Enumerable.Range(0, (int)(seconds * Mixer.Rate)).Select(i => .5f * MathF.Sin(i * hertz * 2 * MathF.PI / Mixer.Rate))]);
    private static float[] Run(Mixer m, float seconds) { var x = new float[(int)(seconds * Mixer.Rate) * 2]; m.Render(x); return x; }
    private static float Loud(float[] x) => MathF.Sqrt(x.Average(v => v * v));

    [Fact]
    public void ShortSoundsEndAndLoopsGoOn()
    {
        var m = new Mixer();
        var once = m.Play(new Track { Clip = Tone(.5f) });
        var loop = m.Play(new Track { Clip = Tone(.3f), Loop = true });
        Run(m, 1);
        Assert.True(once.Done);
        Assert.Equal([loop], m.Tracks);
        loop.Stop();
        Run(m, .3f);
        Assert.Empty(m.Tracks);
        Assert.Equal(0, Loud(Run(m, .1f)));
    }

    [Fact]
    public void NothingJumpsWhenLoudnessPlaceOrPitchChange()
    {
        var m = new Mixer();
        var t = m.Play(new Track { Clip = Tone(10, 100), Loop = true });
        Run(m, .5f);
        var all = new List<float>();
        foreach (var (g, p, s, c) in ((float, float, float, float)[])[(1, 0, 1, 20000), (0, .8f, 1.4f, 500), (.7f, -1, .8f, 20000), (0, 0, 1, 900)])
        {
            (t.Gain, t.Pan, t.Speed, t.Cut) = (g, p, s, c);
            all.AddRange(Run(m, .2f).Where((_, i) => i % 2 == 0));
        }
        // A 140 Hz tone at half scale moves by at most .01 from one sample to the next.
        Assert.True(all.Zip(all.Skip(1), (a, b) => Math.Abs(a - b)).Max() < .02f);
    }

    [Fact]
    public void ManySoundsAtOnceDoNotClip()
    {
        var m = new Mixer();
        for (int i = 0; i < 12; i++) m.Play(new Track { Clip = Tone(1, 200 + i) });
        Assert.InRange(Run(m, 1).Max(Math.Abs), .5f, .95f);
    }

    [Fact]
    public void AHeldVoiceGoesOnWhereItStopped()
    {
        var m = new Mixer();
        var t = m.Play(new Track { Clip = Tone(1) });
        Run(m, .5f);
        t.Held = true;
        Run(m, .2f);
        Assert.True(Loud(Run(m, 3)) < .001f);
        Assert.False(t.Done);
        t.Held = false;
        Assert.True(Loud(Run(m, .3f)) > .1f);
        Run(m, .5f);
        Assert.True(t.Done);
    }

    [Fact]
    public void GlassMufflesAndPanningMoves()
    {
        float Level(float hertz, float cut) { var m = new Mixer(); m.Play(new Track { Clip = Tone(1, hertz), Cut = cut }); return Loud(Run(m, .8f)); }
        Assert.True(Level(5000, 700) < .1f * Level(5000, 20000));
        Assert.True(Level(100, 700) > .9f * Level(100, 20000));
        var m = new Mixer();
        m.Play(new Track { Clip = Tone(1), Pan = 1 });
        var x = Run(m, .5f);
        Assert.Equal(0, x.Where((_, i) => i % 2 == 0).Max(Math.Abs));
        Assert.True(x.Where((_, i) => i % 2 == 1).Max() > .4f);
    }

    [Fact]
    public void TheSoundscapeFollowsTheRide()
    {
        var up = new Hearing(true, true, .8f, 1, 0, 0, false);
        Assert.True(Soundscape.Roof(up).Gain > 2 * Soundscape.Roof(up with { UpperDeck = false }).Gain);
        Assert.True(Soundscape.Street(up with { UpperDeck = false, Doors = 1 }).Cut > 10 * Soundscape.Street(up with { UpperDeck = false }).Cut);
        Assert.Equal(0, Soundscape.Street(up with { Rain = 0 }).Gain);
        // In a room the rain is still there, but far below that in the street, with the door open too.
        var room = new Hearing(true, false, 1, 1, 0, 1, false) { Muffled = 1 };
        Assert.InRange(Soundscape.Street(room).Gain, .01f, .08f * Soundscape.Street(room.Outdoors).Gain);
        Assert.Equal(0, Soundscape.Roof(room).Gain);
        // On the way up it fades without a jump, from what one hears in the street.
        float last = Soundscape.Street(room.Outdoors).Gain;
        for (int i = 1; i <= 50; i++) { float now = Soundscape.Street(room with { Muffled = i / 50f }).Gain; Assert.InRange(now / last, .90f, 1); last = now; }
        Assert.Equal(0, Soundscape.Engine(up with { Inside = false }).Gain);
        Assert.True(Soundscape.EngineOutside(up with { Inside = false }, 5).Gain > Soundscape.EngineOutside(up with { Inside = false }, 30).Gain);
        // The engine climbs through its gears and never races.
        var revs = Enumerable.Range(0, 80).Select(i => Soundscape.Revs(i / 10f)).ToList();
        Assert.InRange(revs.Max(), 1.3f, 1.5f);
        Assert.Equal(1, revs[0]);
        Assert.Equal(3, revs.Zip(revs.Skip(1), (a, b) => b < a - .1f).Count(x => x));
        Assert.Equal(Soundscape.Knock.Green, Soundscape.Knocks(Signals.SideFrom + 1));
        Assert.Equal(Soundscape.Knock.Flashing, Soundscape.Knocks(Signals.PedFlashFrom + 1));
        Assert.Equal(Soundscape.Knock.Red, Soundscape.Knocks(5));
    }

    [Fact]
    public void RecordingsAreNamedAfterTheirWords()
    {
        var a = new Spoken("司機", "尾班車。");
        Assert.Matches("^yue/[0-9a-f]{16}\\.ogg$", a.File(VoiceLanguage.Cantonese));
        Assert.NotEqual(a.Key, (a with { Text = "尾班車！" }).Key);
        Assert.NotEqual(a.Key, (a with { Speaker = "旁白" }).Key);
        var stops = Spoken.Announcements(Route.Default).ToList();
        Assert.Equal(3 * (Route.Default.Stops.Count - 1), stops.Count);
        Assert.Contains(stops, s => s.Language == VoiceLanguage.English && s.Line.Text == "Next stop, Ping Lan Street.");
    }

    [Fact]
    public void EveryStopNameHasBeenRecorded()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(d!.FullName, "stories"))) d = d.Parent;
        var names = RouteMaker.StopNames.Concat(RouteMaker.LastNames).ToList();
        Assert.Equal(names.Count, names.Select(n => n.Name).Distinct().Count());
        foreach (var (l, line) in Spoken.Announcements(new() { Stops = [default, .. names.Select(n => new BusStop(n.Name, n.English, 0, false))] }))
            Assert.True(File.Exists(Path.Combine(d.FullName, "assets", "voice", line.File(l))), $"no recording of {line.Text}");
    }
}
