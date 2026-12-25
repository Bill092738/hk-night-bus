using FontStashSharp;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using XV2 = Microsoft.Xna.Framework.Vector2;

namespace NightBus.Game;

/// <summary>
/// Words and boxes on a coarse grid, about 360 rows whatever the screen, blown up without smoothing: twelve-pixel
/// letters, hard shadows and a slight split of the colours, like a cheap monitor of the time.
/// </summary>
public sealed class PixelLayer(GraphicsDevice gd, FontSystem font) : IDisposable
{
    /// <summary>The font's own size, at which every stroke falls on whole pixels: 12 for the letters, 16 with their line gap.</summary>
    private const int Native = 16;
    public const int Em = 12, Row = 17;

    private readonly SpriteBatch _batch = new(gd);
    private readonly Dictionary<char, float> _widths = [];
    private RenderTarget2D _rt = null!, _half = null!, _blocks = null!;
    private readonly Dictionary<(int, int, int), Texture2D> _panels = [];
    private bool _used;
    private readonly Texture2D _white = White(gd);

    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Scale { get; private set; } = 1;

    private static readonly BlendState IntoShape = new() { ColorSourceBlend = Blend.DestinationAlpha, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };
    private static readonly BlendState Cover = new() { ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.InverseSourceAlpha, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };
    private static readonly BlendState Light = new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };

    private static readonly BlendState Tinted = new() { ColorSourceBlend = Blend.SourceAlpha, ColorDestinationBlend = Blend.InverseSourceAlpha, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };

    private static Texture2D White(GraphicsDevice gd) { var t = new Texture2D(gd, 1, 1); t.SetData([Color.White]); return t; }

    /// <summary>Start a frame. Picture, if given, is what lies behind; panels show it in coarse blocks.</summary>
    public void Begin(int w, int h, Texture2D? picture)
    {
        int scale = Math.Max(1, (int)MathF.Round(h / 360f));
        if (_rt == null || Width != (w + scale - 1) / scale || Height != (h + scale - 1) / scale || Scale != scale)
        {
            foreach (var t in (RenderTarget2D?[])[_rt, _half, _blocks]) t?.Dispose();
            (Scale, Width, Height) = (scale, (w + scale - 1) / scale, (h + scale - 1) / scale);
            RenderTarget2D New(int x, int y) => new(gd, Math.Max(1, x), Math.Max(1, y), false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            (_rt, _half, _blocks) = (New(Width, Height), New(Width, Height), New(Width / 4, Height / 4));
        }
        if (picture != null)
        {
            // In two steps, or thin lights would flicker from block to block.
            foreach (var (from, to) in ((Texture2D, RenderTarget2D)[])[(picture, _half!), (_half!, _blocks!)])
            {
                gd.SetRenderTarget(to);
                _batch.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.LinearClamp);
                _batch.Draw(from, new Rectangle(0, 0, to.Width, to.Height), Color.White);
                _batch.End();
            }
        }
        gd.SetRenderTarget(_rt);
        gd.Clear(Color.Transparent);
        _used = picture != null;
        Open();
    }

    private void Open(BlendState? blend = null) => _batch.Begin(blendState: blend ?? BlendState.AlphaBlend, samplerState: SamplerState.PointClamp);

    /// <summary>Finish and lay it over the target, each colour a hair apart from the next.</summary>
    public void End(RenderTarget2D? target, float split = 1)
    {
        _batch.End();
        gd.SetRenderTarget(target);
        void Lay(Color c, float dx, BlendState b)
        {
            _batch.Begin(blendState: b, samplerState: SamplerState.PointClamp);
            _batch.Draw(_rt, new XV2(dx, 0), null, c, 0, default, Scale, SpriteEffects.None, 0);
            _batch.End();
        }
        float d = split * Scale / 3f;
        Lay(Color.White, 0, Cover);
        Lay(new Color(255, 0, 0), -d, Light); Lay(new Color(0, 255, 0), 0, Light); Lay(new Color(0, 0, 255), d, Light);
    }

    public void Fill(int x, int y, int w, int h, Color c) => _batch.Draw(_white, new Rectangle(x, y, w, h), c);

    private static readonly int[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>A sheet of translucent grey whose ends break up into dots.</summary>
    public void Panel(int x, int y, int w, int h, Color grey, float alpha, int ends = 28)
    {
        if (!_panels.TryGetValue((w, h, ends), out var sheet))
        {
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float edge = ends == 0 ? 1 : Math.Min(i, w - 1 - i) / (float)ends;
                    bool corner = ends == 0 && (i is 0 || i == w - 1) && (j is 0 || j == h - 1);
                    if (!corner && edge * 16 > Bayer[j % 4 * 4 + i % 4]) px[j * w + i] = Color.White;
                }
            _panels[(w, h, ends)] = sheet = new(gd, w, h);
            sheet.SetData(px);
        }
        var at = new Rectangle(x, y, w, h);
        _batch.End();
        Open();
        _batch.Draw(sheet, at, Color.White);
        _batch.End();
        if (_used)
        {
            Open(IntoShape);
            float k = _blocks.Width / (float)Width;
            _batch.Draw(_blocks, at, new Rectangle((int)(x * k), (int)(y * k), (int)(w * k), (int)(h * k)), Color.White);
            _batch.End();
        }
        Open(Tinted);
        _batch.Draw(sheet, at, new Color(grey, alpha));
        for (int j = 0; j < h; j += 2) _batch.Draw(sheet, new Rectangle(x, y + j, w, 1), new Rectangle(0, j, w, 1), new Color(Color.Black, .10f));
        _batch.End();
        Open();
    }

    public float Advance(char c)
    {
        if (!_widths.TryGetValue(c, out float w)) _widths[c] = w = font.GetFont(Native).MeasureString($"{c}|").X - font.GetFont(Native).MeasureString("|").X;
        return w;
    }

    public int Measure(string s, int size = 1) => (int)MathF.Round(s.Sum(Advance)) * size;

    /// <summary>y is the top of the letters.</summary>
    public void Text(string s, int x, int y, Color c, int size = 1, bool shadow = true)
    {
        var f = font.GetFont(Native * size);
        // The font leaves two rows above its letters.
        var at = new XV2(x, y - 2 * size);
        if (shadow) _batch.DrawString(f, s, at + new XV2(size), new Color(0, 0, 0, (int)c.A) * .75f);
        _batch.DrawString(f, s, at, c);
    }

    public void Centred(string s, int y, Color c, int size = 1) => Text(s, (Width - Measure(s, size)) / 2, y, c, size);

    /// <summary>A lozenge around a point, r pixels each way.</summary>
    public void Lozenge(int x, int y, int r, Color c) { for (int j = -r; j <= r; j++) Fill(x - (r - Math.Abs(j)), y + j, 2 * (r - Math.Abs(j)) + 1, 1, c); }

    public void Dispose() { _batch.Dispose(); _white.Dispose(); foreach (var t in _panels.Values) t.Dispose(); foreach (var t in (RenderTarget2D?[])[_rt, _half, _blocks]) t?.Dispose(); }
}
