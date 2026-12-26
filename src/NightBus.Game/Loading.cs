using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XV2 = Microsoft.Xna.Framework.Vector2;
using XV3 = Microsoft.Xna.Framework.Vector3;

namespace NightBus.Game;

/// <summary>Slow work on other threads. Only the main thread may talk to the graphics card, so that part comes back in slices between frames.</summary>
public sealed class Loader
{
    private readonly ConcurrentQueue<Action> _gpu = new();
    private readonly Task _work;

    public Loader(Action<Loader> work) => _work = Task.Factory.StartNew(() => work(this), TaskCreationOptions.LongRunning);

    /// <summary>Queue something for the graphics card. Jobs run in order.</summary>
    public void Gpu(Action job) => _gpu.Enqueue(job);

    /// <summary>Queue something and wait for it; for work that needs its result.</summary>
    public void GpuNow(Action job)
    {
        var done = new TaskCompletionSource();
        _gpu.Enqueue(() => { try { job(); done.SetResult(); } catch (Exception e) { done.SetException(e); } });
        done.Task.GetAwaiter().GetResult();
    }

    /// <summary>Main thread: run queued jobs for about this long. True when everything is finished.</summary>
    public bool Pump(double milliseconds)
    {
        bool complete = _work.IsCompleted;      // before looking at the queue, or a last job could be missed
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalMilliseconds < milliseconds && _gpu.TryDequeue(out var job)) job();
        if (!complete || !_gpu.IsEmpty) return false;
        _work.GetAwaiter().GetResult();         // passes on whatever went wrong
        return true;
    }

    /// <summary>Gives memory back to the computer after a large piece of work; loading leaves gigabytes behind that nobody needs again.</summary>
    public static void Tidy()
    {
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
    }

    public void Finish() { while (!Pump(double.MaxValue)) Thread.Sleep(1); }
}

/// <summary>Antialiased lines and dots, as triangles whose outermost pixel fades to nothing. Sharp at any size.</summary>
public sealed class Pen(GraphicsDevice gd) : IDisposable
{
    private readonly BasicEffect _fx = new(gd) { VertexColorEnabled = true };
    private readonly List<VertexPositionColor> _v = [];

    private void Tri(XV2 a, Color ca, XV2 b, Color cb, XV2 c, Color cc)
    {
        _v.Add(new(new(a, 0), ca)); _v.Add(new(new(b, 0), cb)); _v.Add(new(new(c, 0), cc));
    }

    public void Dot(XV2 c, float r, Color col)
    {
        const int N = 28;
        for (int i = 0; i < N; i++)
        {
            XV2 A(int k) => new(MathF.Cos(k * MathF.Tau / N), MathF.Sin(k * MathF.Tau / N));
            XV2 a = A(i), b = A(i + 1);
            float inner = Math.Max(0, r - .5f), outer = r + .5f;
            Tri(c, col, c + a * inner, col, c + b * inner, col);
            Tri(c + a * inner, col, c + a * outer, default, c + b * inner, col);
            Tri(c + b * inner, col, c + a * outer, default, c + b * outer, default);
        }
    }

    /// <summary>A joined-up line. Drawn is how much of its length to show, for lines that draw themselves.</summary>
    public void Line(IReadOnlyList<XV2> points, float width, Color col, bool closed = false, float drawn = 1)
    {
        if (drawn <= 0) return;
        var p = closed ? [.. points, points[0]] : points.ToList();
        if (drawn < 1)
        {
            closed = false;
            float left = drawn * Enumerable.Range(1, p.Count - 1).Sum(i => XV2.Distance(p[i - 1], p[i]));
            for (int i = 1; i < p.Count; i++)
            {
                float d = XV2.Distance(p[i - 1], p[i]);
                if (left > d) { left -= d; continue; }
                p[i] = XV2.Lerp(p[i - 1], p[i], d > 0 ? left / d : 0);
                p.RemoveRange(i + 1, p.Count - i - 1);
                break;
            }
        }
        XV2 Side(int i) { var d = p[i + 1] - p[i]; d = d == default ? XV2.UnitX : XV2.Normalize(d); return new(-d.Y, d.X); }
        int last = p.Count - 1;
        XV2 Join(int i)
        {
            XV2 a = i > 0 ? Side(i - 1) : closed ? Side(last - 1) : Side(0), b = i < last ? Side(i) : closed ? Side(0) : Side(last - 1);
            var m = a + b;
            m = m.LengthSquared() < 1e-3f ? a : XV2.Normalize(m);
            return m / Math.Max(.4f, XV2.Dot(m, a));
        }
        // Thinner than a pixel means fainter, not narrower.
        if (width < 1) { col *= width; width = 1; }
        float inner = (width - 1) / 2, outer = (width + 1) / 2;
        for (int i = 0; i < last; i++)
        {
            XV2 a = p[i], b = p[i + 1], ja = Join(i), jb = Join(i + 1);
            foreach (var (u, v, cu, cv) in ((float, float, Color, Color)[])[(-outer, -inner, default, col), (-inner, inner, col, col), (inner, outer, col, default)])
            {
                Tri(a + ja * u, cu, b + jb * u, cu, a + ja * v, cv);
                Tri(a + ja * v, cv, b + jb * u, cu, b + jb * v, cv);
            }
        }
    }

    public static XV2[] Ring(XV2 c, float r, int n = 40) => [.. Enumerable.Range(0, n).Select(i => c + new XV2(MathF.Cos(i * MathF.Tau / n), MathF.Sin(i * MathF.Tau / n)) * r)];

    public static XV2[] Box(float x0, float y0, float x1, float y1, float r)
    {
        IEnumerable<XV2> Corner(float x, float y, int q) => Enumerable.Range(0, 6).Select(i => (q + i / 5f) * MathF.PI / 2).Select(a => new XV2(x + MathF.Cos(a) * r, y + MathF.Sin(a) * r));
        return [.. Corner(x1 - r, y1 - r, 0), .. Corner(x0 + r, y1 - r, 1), .. Corner(x0 + r, y0 + r, 2), .. Corner(x1 - r, y0 + r, 3)];
    }

    public void Flush(int w, int h)
    {
        if (_v.Count == 0) return;
        _fx.Projection = XMatrix.CreateOrthographicOffCenter(0, w, h, 0, -1, 1);
        (gd.BlendState, gd.DepthStencilState, gd.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
        _fx.CurrentTechnique.Passes[0].Apply();
        gd.DrawUserPrimitives(PrimitiveType.TriangleList, _v.ToArray(), 0, _v.Count / 3);
        _v.Clear();
    }

    public void Dispose() => _fx.Dispose();
}

/// <summary>A night bus drawn in lines, driving on the spot through the rain, over a ring of chasing dots.</summary>
public sealed class LoadingScreen(GraphicsDevice gd) : IDisposable
{
    private readonly Pen _pen = new(gd);
    private static readonly Color Amber = new(226, 160, 84), Dim = new(120, 92, 62), Rain = new(74, 84, 100);

    /// <param name="t">Seconds since it appeared.</param>
    /// <param name="alpha">For fading the whole picture.</param>
    public void Draw(int w, int h, float t, float alpha)
    {
        float u = h / 100f, line = Math.Max(1, h / 540f);
        var mid = new XV2(w / 2f, h * .42f);
        float bounce = (MathF.Sin(t * 7.3f) * .5f + MathF.Sin(t * 11.9f)) * .09f;
        // Unit: a hundredth of the height. The bus faces right.
        XV2 P(float x, float y) => mid + new XV2(x, y) * u;
        XV2 B(float x, float y) => P(x, y + bounce);
        float Draws(float from, float seconds) { float k = Math.Clamp((t - from) / seconds, 0, 1); return k * k * (3 - 2 * k); }
        void Box(float x0, float y0, float x1, float y1, float r, Color c, float from, float width = 1) => _pen.Line([.. Pen.Box(x0, y0, x1, y1, r).Select(p => B(p.X, p.Y))], line * width, c * alpha, true, Draws(from, .7f));

        for (int i = 0; i < 46; i++)
        {
            // Each drop keeps its own column and speed; the slant is the bus's own movement.
            float a = i * .618034f % 1, b = i * .754878f % 1, y = (b + t * (.55f + a * .5f)) % 1, x = (a * 1.3f - y * .16f + 5) % 1.3f - .65f;
            float len = 1.6f + b * 1.8f, fade = MathF.Sin(y * MathF.PI) * Math.Clamp(t * 1.5f, 0, 1);
            var p = P(x * 92, -27 + y * 40);
            _pen.Line([p, p + new XV2(-.20f, 1) * len * u], line * .8f, Rain * (alpha * fade * (.35f + a * .5f)));
        }

        const float L = -17, R = 17, Top = -12, Floor = 9.4f;
        Box(L, Top, R, Floor, 1.6f, Amber, 0, 1.5f);
        _pen.Line([B(L, -.6f), B(R, -.6f)], line, Dim * alpha, false, Draws(.35f, .5f));
        for (int i = 0; i < 6; i++) Box(L + 1.6f + i * 5.2f, -9.4f, L + 6 + i * 5.2f, -3.2f, .5f, Dim, .3f + i * .05f);
        for (int i = 0; i < 5; i++) Box(L + 1.6f + i * 5.2f, 1.2f, L + 6 + i * 5.2f, 5.4f, .5f, Dim, .45f + i * .05f);
        Box(R - 6.4f, 1.2f, R - 1.6f, 9.4f, .4f, Dim, .7f);
        _pen.Line([B(R - 4, 1.2f), B(R - 4, 9.4f)], line, Dim * alpha, false, Draws(.8f, .4f));
        float lit = Draws(1.0f, .25f) * (MathF.Sin(t * 31) * MathF.Sin(t * 17) > .93f ? .5f : 1);
        _pen.Dot(B(R - .3f, 7.6f), .5f * u, Amber * (alpha * lit));
        foreach (float a in (float[])[.02f, .10f, .18f]) _pen.Line([B(R + 1.2f, 7.6f + a * 4), B(R + 12 - a * 14, 7.6f + a * 22)], line, Amber * (alpha * lit * (.30f - a)));
        foreach (float x in (float[])[-10.5f, 7])
        {
            var c = P(x, 9.6f);
            _pen.Dot(c, 2.7f * u, new Color(8, 8, 10) * alpha);
            _pen.Line(Pen.Ring(c, 2.4f * u), line * 1.4f, Amber * alpha, true, Draws(.2f, .5f));
            for (int k = 0; k < 5; k++)
            {
                var d = new XV2(MathF.Cos(t * 5 + k * MathF.Tau / 5), MathF.Sin(t * 5 + k * MathF.Tau / 5)) * u;
                _pen.Line([c + d * .6f, c + d * 1.5f], line, Dim * (alpha * Draws(.6f, .4f)));
            }
        }
        // The road slips by under the wheels, and fades out at both ends.
        for (int i = -7; i <= 7; i++)
        {
            float x = i * 6 - t * 16 % 6, f = Math.Clamp(1.1f - Math.Abs(x) / 38, 0, 1);
            _pen.Line([P(x, 13), P(x + 3.2f, 13)], line, Dim * (alpha * f * Draws(.5f, .5f)));
        }

        // The ring: every dot takes the same way round, slow at the bottom and quick over the top, one after the other.
        var ring = new XV2(w / 2f, h * .70f);
        const float Period = 4.4f;
        for (int i = 0; i < 6; i++)
        {
            float s = (t - .4f - i * .17f) / Period;
            if (s < 0) continue;
            s %= 1;
            float turn = s * 2 * MathF.Tau, angle = turn - .62f * MathF.Sin(turn), show = Math.Clamp(Math.Min(s, 1 - s) * 22, 0, 1);
            _pen.Dot(ring + new XV2(-MathF.Sin(angle), MathF.Cos(angle)) * 3.1f * u, .42f * u, new Color(236, 214, 176) * (alpha * show));
        }
        _pen.Flush(w, h);
    }

    public void Dispose() => _pen.Dispose();
}
