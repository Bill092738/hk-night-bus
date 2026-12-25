namespace NightBus.Core;

/// <summary>A sound in memory: one or two channels at the mixer's rate.</summary>
public sealed class Clip(float[] left, float[]? right = null)
{
    public float[] Left { get; } = left;
    public float[] Right { get; } = right ?? left;
    public float Seconds => Left.Length / (float)Mixer.Rate;
}

/// <summary>A clip being played. Change the targets at any time; the mixer glides there so that nothing clicks.</summary>
public sealed class Track
{
    public required Clip Clip { get; init; }
    public bool Loop { get; init; }
    /// <summary>Loudness wanted, 1 as recorded.</summary>
    public float Gain { get; set; } = 1;
    /// <summary>-1 left, 1 right.</summary>
    public float Pan { get; set; }
    /// <summary>1 as recorded, 2 an octave up.</summary>
    public float Speed { get; set; } = 1;
    /// <summary>Hertz above which the sound fades, as through a wall. 20000 leaves it alone.</summary>
    public float Cut { get; set; } = 20000;
    /// <summary>Seconds a change of gain takes.</summary>
    public float Glide { get; set; } = .15f;
    /// <summary>Stand still, in silence, until this is taken back.</summary>
    public bool Held { get; set; }
    public bool Done { get; internal set; }
    /// <summary>Fade out and go.</summary>
    public void Stop(float seconds = .06f) => (Gain, Glide, Stopping) = (0, seconds, true);

    internal bool Stopping;
    internal double Pos;
    internal float NowGain, NowPan, NowSpeed = 1, NowCut = 20000, L1, L2, R1, R2;
    internal bool Started;
}

/// <summary>
/// Adds all sounds up into stereo. It knows nothing of sound cards: the game sends the result to one, a recording to a
/// file, and a test looks at the numbers.
/// </summary>
public sealed class Mixer
{
    public const int Rate = 44100;
    private const int Block = 64;
    private readonly List<Track> _tracks = [];
    private float _limit = 1;

    public IReadOnlyList<Track> Tracks => _tracks;

    public Track Play(Track t) { _tracks.Add(t); return t; }

    /// <summary>Fill the span, left and right in turn, and move on by that much time.</summary>
    public void Render(Span<float> to)
    {
        to.Clear();
        for (int from = 0; from < to.Length; from += Block * 2)
        {
            var part = to.Slice(from, Math.Min(Block * 2, to.Length - from));
            foreach (var t in _tracks) if (!t.Done) Add(t, part);
        }
        _tracks.RemoveAll(t => t.Done);
        // Many sounds at once are turned down together rather than cut off.
        for (int i = 0; i + 1 < to.Length; i += 2)
        {
            float peak = Math.Max(Math.Abs(to[i]), Math.Abs(to[i + 1]));
            float want = peak > .9f ? .9f / peak : 1;
            _limit = want < _limit ? want : Math.Min(1, _limit + (want - _limit) * .00012f);
            to[i] *= _limit; to[i + 1] *= _limit;
        }
    }

    private static void Add(Track t, Span<float> to)
    {
        int n = to.Length / 2;
        float dt = n / (float)Rate;
        // Something short starts at once; a loop swells up from nothing.
        if (!t.Started) (t.Started, t.NowGain, t.NowPan, t.NowSpeed, t.NowCut) = (true, t.Loop ? 0 : t.Gain, t.Pan, t.Speed, t.Cut);
        float g0 = t.NowGain, p0 = t.NowPan;
        t.NowGain = Toward(t.NowGain, t.Held ? 0 : t.Gain, dt, t.Held ? .06f : t.Glide); t.NowPan = Toward(t.NowPan, t.Pan, dt, .15f);
        t.NowSpeed = Toward(t.NowSpeed, t.Speed, dt, .15f); t.NowCut = Toward(t.NowCut, t.Cut, dt, .15f);
        if (t.Stopping && t.NowGain < .001f) { t.Done = true; return; }
        if (t.Held && t.NowGain < .001f) return;
        if (t.Loop && g0 < 1e-4f && t.NowGain < 1e-4f) return;      // silent loops cost nothing
        float a = t.NowCut >= 19000 ? 1 : 1 - MathF.Exp(-2 * MathF.PI * t.NowCut / Rate);
        float[] l = t.Clip.Left, r = t.Clip.Right;
        for (int i = 0; i < n; i++)
        {
            int k = (int)t.Pos;
            if (k >= l.Length - 1)
            {
                if (!t.Loop) { t.Done = true; return; }
                t.Pos -= l.Length - 1; k = (int)t.Pos;
            }
            float f = (float)(t.Pos - k), x = l[k] + (l[k + 1] - l[k]) * f, y = r[k] + (r[k + 1] - r[k]) * f;
            t.Pos += t.NowSpeed;
            // Two poles in a row: gentle, and steep enough to sound like a pane of glass.
            t.L1 += a * (x - t.L1); t.L2 += a * (t.L1 - t.L2); t.R1 += a * (y - t.R1); t.R2 += a * (t.R1 - t.R2);
            float u = i / (float)n, g = g0 + (t.NowGain - g0) * u, p = p0 + (t.NowPan - p0) * u;
            to[2 * i] += t.L2 * g * Math.Min(1, 1 - p); to[2 * i + 1] += t.R2 * g * Math.Min(1, 1 + p);
        }
    }

    private static float Toward(float now, float to, float dt, float seconds) => seconds <= 0 ? to : to + (now - to) * MathF.Exp(-dt * 3 / seconds);
}
