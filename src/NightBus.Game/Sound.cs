using Microsoft.Xna.Framework.Audio;
using NightBus.Core;
using NVorbis;

namespace NightBus.Game;

/// <summary>
/// Plays what Soundscape asks for. Everything is added up by the Core's mixer; the result goes to the sound card in short
/// pieces, or, in a run without a window, into the recording.
/// </summary>
public sealed class Sound : IDisposable
{
    private readonly Mixer _mixer = new();
    private readonly string _folder, _voices;
    private readonly bool _silent;
    private readonly Dictionary<string, Clip?> _clips = [];
    private readonly Dictionary<string, Track> _loops = [];
    private DynamicSoundEffectInstance? _out;
    private readonly List<short> _tape = [];
    private float[] _mix = [];
    private byte[] _bytes = [];
    private double _owed;

    private Track? _voice, _announcer;
    private Ride? _ride;
    private float _doors, _ahead, _thunder = 12, _loud = 1;
    private int _announced;
    private uint _claps;
    private readonly HashSet<string> _missing = [];

    public Sound(string folder, string voices, bool silent)
    {
        (_folder, _voices, _silent) = (folder, voices, silent);
        if (silent) return;
        try { _out = new(Mixer.Rate, AudioChannels.Stereo); _out.Play(); }
        catch (Exception e) when (e is NoAudioHardwareException or InvalidOperationException or DllNotFoundException) { Console.Error.WriteLine($"no sound: {e.Message}"); _out = null; }
    }

    public bool Speaking => _voice is { Done: false };

    /// <summary>Speak a recorded line. Returns its length, 0 if there is no such recording.</summary>
    public float Say(string file)
    {
        Hush();
        if (_loud <= 0 || !File.Exists(file) || Load(file) is not { } clip) return 0;      // not recorded yet: read in silence
        if (_announcer != null) _announcer.Gain *= .25f;
        _voice = _mixer.Play(new Track { Clip = clip, Gain = _loud });
        return clip.Seconds;
    }

    public void Hush() { _voice?.Stop(); _voice = null; }

    /// <summary>A few words to judge the volume by, unless somebody is speaking anyway.</summary>
    public void Sample(Settings s)
    {
        if (s.Voice == VoiceLanguage.Off || Load(Path.Combine(_voices, Spoken.NextStop(Route.Default.Stops[1], s.Voice).File(s.Voice))) is not { } clip) return;
        _announcer?.Stop();
        _announcer = _mixer.Play(new Track { Clip = clip, Gain = Loudness(s.VoiceVolume) });
    }

    /// <summary>Steps of the setting that sound even.</summary>
    private static float Loudness(int step) => MathF.Pow(step / 10f, 1.7f) * 1.5f;

    private Clip? Load(string file)
    {
        if (_clips.TryGetValue(file, out var c)) return c;
        try
        {
            using var r = new VorbisReader(file);
            var x = new float[r.TotalSamples * r.Channels];
            int n = 0;
            for (int k; n < x.Length && (k = r.ReadSamples(x, n, x.Length - n)) > 0; n += k) { }
            if (r.SampleRate != Mixer.Rate) throw new InvalidDataException($"{r.SampleRate} Hz instead of {Mixer.Rate}");
            float[] Side(int s) { var y = new float[n / r.Channels]; for (int i = 0; i < y.Length; i++) y[i] = x[i * r.Channels + s]; return y; }
            c = r.Channels == 1 ? new(Side(0)) : new(Side(0), Side(1));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { if (_missing.Add(file)) Console.Error.WriteLine($"no sound {file}: {e.Message}"); }
        return _clips[file] = c;
    }

    private Clip? Effect(string name) => Load(Path.Combine(_folder, name + ".ogg"));

    private void Loop(string name, float gain, float cut = 20000, float speed = 1)
    {
        if (!_loops.TryGetValue(name, out var t))
        {
            if (gain <= 0 || Effect(name) is not { } clip) return;
            _loops[name] = t = _mixer.Play(new Track { Clip = clip, Loop = true, Glide = .5f });
        }
        (t.Gain, t.Cut, t.Speed) = (gain, cut, speed);
    }

    private void Loop(string name, Soundscape.Level l, float volume) => Loop(name, l.Gain * volume, l.Cut, l.Speed);

    /// <summary>A shoe on the vinyl floor, or on the hollow stairs.</summary>
    public void Footstep(Settings s, bool stairs)
    {
        var r = Rand.For(7, Layer.Weather, _foot++);
        if (Effect($"step{r.Int(1, 4)}") is { } c) _mixer.Play(new Track { Clip = c, Gain = Loudness(s.SoundVolume) * r.Range(.30f, .42f) * (stairs ? 1.25f : 1), Speed = r.Range(.93f, 1.07f) * (stairs ? .88f : 1), Cut = stairs ? 5000 : 7000, Pan = _foot % 2 == 0 ? -.08f : .08f });
    }
    private int _foot;

    public void CarDoor(Settings s, bool open) => Once(open ? "car_open" : "car_shut", Loudness(s.SoundVolume) * (open ? .35f : .55f));

    /// <summary>The door of the convenience store, with its bell on opening.</summary>
    public void ShopDoor(Settings s, bool open) { Once(open ? "slide_open" : "slide_shut", Loudness(s.SoundVolume) * (open ? .34f : .24f)); if (open) Once("chime", Loudness(s.SoundVolume) * .20f); }

    /// <summary>A wooden door in a house: the latch of a car door, played slower and duller.</summary>
    public void HouseDoor(Settings s, bool open)
    {
        if (Effect(open ? "car_open" : "car_shut") is { } c) _mixer.Play(new Track { Clip = c, Gain = Loudness(s.SoundVolume) * (open ? .26f : .34f), Speed = open ? .82f : .74f, Cut = 2600 });
    }

    public void Key(Settings s) => Once("key_turn", Loudness(s.SoundVolume) * .34f);

    /// <summary>Something in the furnished room, by the name of its file.</summary>
    public void Home(Settings s, string name, float gain) { if (name != "") Once(name, Loudness(s.SoundVolume) * gain); }

    /// <summary>What goes on for as long as it is on there: water, the shower, the machine that cools, slats that move.</summary>
    public void Water(Settings s, float tap, float shower, float cold, float slats, float dt)
    {
        float v = Loudness(s.SoundVolume); Loop("water", tap * .55f * v); Loop("shower", shower * .60f * v); Loop("ac_hum", cold * .55f * v); Loop("blind_move", slats * .45f * v);
    }

    public void Zip(Settings s, bool open) => Once(open ? "zip_open" : "zip_shut", Loudness(s.SoundVolume) * .28f);

    /// <summary>Something moves in the bag, or the bag itself.</summary>
    public void Rustle(Settings s) => Once("rustle", Loudness(s.SoundVolume) * .16f);

    /// <summary>The card reader by the driver.</summary>
    public void Tap(Settings s) => Once("tap", Loudness(s.SoundVolume) * .5f);

    private void Once(string name, float gain, float cut = 20000, float pan = 0) { if (gain > .001f && Effect(name) is { } c) _mixer.Play(new Track { Clip = c, Gain = gain, Cut = cut, Pan = pan }); }

    /// <param name="near">Null while a street is loading.</param>
    /// <param name="metres">From the ears to the bus, when they are outside.</param>
    /// <param name="at">Where along the street the ears are.</param>
    /// <param name="talk">People are in the middle of a conversation.</param>
    /// <param name="shown">1 with the picture there, 0 with the screen black.</param>
    public void Update(Settings s, float dt, Hearing? near, Ride ride, Route route, ulong seed, float metres, float at, bool paused, bool talk, float shown)
    {
        _loud = Loudness(s.VoiceVolume);
        // Everything steps back while somebody speaks, as it does for a listener who wants to understand.
        float volume = Loudness(s.SoundVolume) * shown * (paused ? .35f : Speaking || _announcer is { Done: false } ? .5f : 1);
        if (_voice != null) (_voice.Gain, _voice.Held) = (_loud, paused);
        if (near is { } h)
        {
            if (ride != _ride) (_ride, _doors, _ahead, _announced) = (ride, ride.Doors, float.MaxValue, 0);
            Loop("rain_street", Soundscape.Street(h), volume);
            Loop("rain_roof", Soundscape.Roof(h), volume);
            Loop("city", Soundscape.City(h), volume);
            Loop("engine_inside", Soundscape.Engine(h), volume);
            Loop("engine_outside", Soundscape.EngineOutside(h, metres), volume);
            Crossing(h, ride, route, at, volume);
            if (!paused) { Moments(h, ride, seed, route, volume, dt, metres); Announce(s, h, ride, route, talk); }
        }
        else foreach (var t in _loops.Values) t.Gain = 0;
        Send(dt);
    }

    private void Crossing(Hearing h, Ride ride, Route route, float at, float volume)
    {
        float far = route.Junctions.Where(j => j.Signals).Select(j => Math.Abs(j.NearCrossing - at)).DefaultIfEmpty(999).Min();
        float gain = .5f * MathF.Pow(Math.Clamp(1 - far / 38, 0, 1), 1.6f) * (h.Muffled > 0 ? Soundscape.Muffle(h, 1, .06f) : h.Inside ? .55f : 1) * volume, cut = h.Inside ? 2600 : 20000;
        var now = Soundscape.Knocks(ride.SignalPhase);
        foreach (var (k, name) in ((Soundscape.Knock, string)[])[(Soundscape.Knock.Green, "knock_green"), (Soundscape.Knock.Flashing, "knock_flash"), (Soundscape.Knock.Red, "knock_red")])
        {
            Loop(name, k == now ? gain : 0, cut);
            if (_loops.TryGetValue(name, out var t)) t.Glide = .05f;
        }
    }

    /// <summary>Things that happen once: doors, the bell, thunder.</summary>
    private void Moments(Hearing h, Ride ride, ulong seed, Route route, float volume, float dt, float metres)
    {
        float close = h.Muffled > 0 ? Soundscape.Muffle(h, 3 / (3 + metres), .06f) : h.Inside ? h.UpperDeck ? .30f : .85f : 3 / (3 + metres), cut = h.Inside && h.UpperDeck ? 1800 : 20000;
        if (_doors < .001f && ride.Doors >= .001f) Once("door_open", close * volume, cut, h.Inside ? -.25f : 0);
        if (_doors > .999f && ride.Doors <= .999f) Once("door_close", close * volume, cut, h.Inside ? -.25f : 0);
        _doors = ride.Doors;
        float ahead = route.Stops[Math.Min(ride.NextStop, route.Stops.Count - 1)].S - ride.S;
        if (h.Inside && _ahead > Soundscape.BellDistance && ahead <= Soundscape.BellDistance && _ahead < 9999 && Soundscape.Rings(seed, ride.NextStop)) Once("bell", .5f * volume, 9000);
        _ahead = ahead;
        if (!h.Storm) { _thunder = Math.Max(_thunder, 8); return; }
        if ((_thunder -= dt) > 0) return;
        var r = Rand.For(seed, Layer.Weather, (int)_claps++, 99);
        Once("thunder", r.Range(.35f, .8f) * (h.Muffled > 0 ? Soundscape.Muffle(h, 1, .4f) : 1) * volume, h.Inside ? 900 : 20000, r.Range(-.5f, .5f));
        _thunder = r.Range(24, 60);
    }

    /// <summary>The bus names the next stop once it has left the last, and waits for a gap in the conversation to do so.</summary>
    private void Announce(Settings s, Hearing h, Ride ride, Route route, bool talk)
    {
        if (_announcer is { Done: true }) _announcer = null;
        if (ride.Phase == RidePhase.DoorsOpen || ride.NextStop == 0 || ride.NextStop <= _announced || !h.Inside) return;
        float since = ride.S - route.Stops[ride.NextStop - 1].S;
        if (route.Stops[ride.NextStop].S - ride.S < 25) { _announced = ride.NextStop; return; }
        if (since < 4 || talk || Speaking || s.Voice == VoiceLanguage.Off) return;
        _announced = ride.NextStop;
        var line = Spoken.NextStop(route.Stops[ride.NextStop], s.Voice);
        string file = new[] { StoryVoices, _voices }.Where(f => f != null).Select(f => Path.Combine(f!, line.File(s.Voice))).FirstOrDefault(File.Exists) ?? "";
        // From a small loudspeaker in the ceiling.
        if (file != "" && Load(file) is { } clip) _announcer = _mixer.Play(new Track { Clip = clip, Gain = _loud * .6f, Cut = 3400 });
    }

    /// <summary>A story brings the announcements of its own route.</summary>
    public string? StoryVoices { get; set; }

    private void Send(float dt)
    {
        if (_silent)
        {
            _owed += dt * Mixer.Rate;
            int n = (int)_owed;
            _owed -= n;
            Mix(n);
            for (int i = 0; i < 2 * n; i++) _tape.Add((short)(Math.Clamp(_mix[i], -1, 1) * 32767));
            return;
        }
        // Enough in hand for the next frames even if they are slow, but not so much that a voice comes late.
        const int Piece = 1024;
        int want = (int)Math.Ceiling(Math.Clamp(dt * 3, .08f, .4f) * Mixer.Rate / Piece);
        if (_out == null) { Mix(Math.Min((int)(dt * Mixer.Rate), Mixer.Rate)); return; }       // time passes all the same
        for (int have = _out.PendingBufferCount; have < want; have++)
        {
            Mix(Piece);
            if (_bytes.Length != Piece * 4) _bytes = new byte[Piece * 4];
            for (int i = 0; i < 2 * Piece; i++) BitConverter.TryWriteBytes(_bytes.AsSpan(2 * i), (short)(Math.Clamp(_mix[i], -1, 1) * 32767));
            _out.SubmitBuffer(_bytes);
        }
    }

    private void Mix(int frames)
    {
        if (_mix.Length < 2 * frames) _mix = new float[2 * frames];
        _mixer.Render(_mix.AsSpan(0, 2 * frames));
    }

    /// <summary>Everything heard in a run without a window, as a WAV file.</summary>
    public void Save(string file)
    {
        using var w = new BinaryWriter(File.Create(file));
        int bytes = _tape.Count * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2);
        w.Write(Mixer.Rate); w.Write(Mixer.Rate * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        foreach (short x in _tape) w.Write(x);
    }

    public void Dispose() => _out?.Dispose();
}
