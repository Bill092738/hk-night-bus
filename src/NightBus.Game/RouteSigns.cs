using FontStashSharp;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using XV2 = Microsoft.Xna.Framework.Vector2;

namespace NightBus.Game;

/// <summary>Everything that names the route: stop flags, street plates, the blind on the bus and the display inside. Drawn when a route is loaded.</summary>
public static class RouteSigns
{
    private static readonly Color Ink = new(20, 20, 24), Cream = new(255, 240, 210);

    /// <param name="hand">The outline font of the painted signs.</param>
    /// <param name="dots">The pixel font of the lamp displays; size 16 puts it on whole dots.</param>
    public static void Draw(GraphicsDevice gd, Assets a, Route route, FontSystem hand, FontSystem dots)
    {
        using var batch = new SpriteBatch(gd);
        using var white = new Texture2D(gd, 1, 1); white.SetData([Color.White]);
        void Fill(float x, float y, float w, float h, Color c) => batch.Draw(white, new Rectangle((int)x, (int)y, (int)w, (int)h), c);
        // Centred, and squeezed to the room there is.
        void Text(string s, float size, float x, float y, float room, Color c)
        {
            var f = hand.GetFont(size);
            var m = f.MeasureString(s);
            float k = Math.Min(1, room / m.X);
            batch.DrawString(f, s, new XV2(x, y), c, 0, m / 2, new XV2(k, 1));
        }
        void Keep(string name, Texture2D t) { if (a.Textures.Remove(name, out var old)) old.Dispose(); a.Textures[name] = t; }
        Texture2D Sheet(int w, int h, Action draw)
        {
            var rt = new RenderTarget2D(gd, w, h, true, SurfaceFormat.Color, DepthFormat.None);
            gd.SetRenderTarget(rt); gd.Clear(new Color(10, 10, 12));
            batch.Begin(); draw(); batch.End();
            gd.SetRenderTarget(null);
            return rt;
        }

        Keep("flags", Sheet(256 * route.Stops.Count, 512, () =>
        {
            for (int i = 0; i < route.Stops.Count; i++)
            {
                float x = i * 256;
                Fill(x + 4, 4, 248, 504, new(236, 232, 218)); Fill(x + 4, 4, 248, 117, new(158, 28, 24));
                Fill(x + 24, 26, 72, 72, Cream); Fill(x + 31, 33, 58, 58, new(158, 28, 24));
                Text("巴", 50, x + 60, 62, 60, Cream); Text("巴士站", 44, x + 172, 62, 130, Cream);
                Text(route.Stops[i].Name, 62, x + 128, 162, 226, Ink); Text(route.Stops[i].English.ToUpperInvariant(), 21, x + 128, 206, 226, new(40, 40, 44));
                Fill(x + 22, 232, 213, 87, new(18, 34, 84));
                Text(route.Number, 54, x + 76, 275, 96, new(255, 214, 60)); Text(route.Destination, 28, x + 181, 275, 100, Color.White);
                for (int k = 0; k < 7; k++) Fill(x + 24, 338 + k * 22, 46 + (k * 53 + i * 31) % 150, 9, new(120, 120, 124));
            }
        }));
        Keep("plates", Sheet(512, 128 * Math.Max(1, route.Junctions.Count), () =>
        {
            for (int i = 0; i < route.Junctions.Count; i++)
            {
                Fill(4, i * 128 + 4, 504, 120, new(16, 16, 16)); Fill(10, i * 128 + 10, 492, 108, new(240, 240, 236));
                Text(route.Junctions[i].English.ToUpperInvariant(), 42, 256, i * 128 + 37, 470, Ink); Text(route.Junctions[i].Name, 60, 256, i * 128 + 87, 470, Ink);
            }
        }));

        // Lamps: write the words on a tiny grid, then put a round lamp in every cell.
        var font = dots.GetFont(16);
        Texture2D Lamps(int w, int h, int cell, Color lit, params (string Text, int X, int Y, int Size)[] words)
        {
            using var grid = new RenderTarget2D(gd, w, h);
            gd.SetRenderTarget(grid); gd.Clear(Color.Black);
            batch.Begin(samplerState: SamplerState.PointClamp);
            foreach (var t in words) batch.DrawString(dots.GetFont(16 * t.Size), t.Text, new XV2(t.X, t.Y - 2 * t.Size), Color.White);
            batch.End();
            gd.SetRenderTarget(null);
            var on = new Color[w * h]; grid.GetData(on);
            int pw = w * cell, ph = h * cell;
            float mid = (cell - 1) / 2f, r2 = MathF.Pow(cell * .42f, 2);
            var px = new Color[pw * ph];
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    float dx = x % cell - mid, dy = y % cell - mid;
                    px[y * pw + x] = dx * dx + dy * dy < r2 ? new Color(lit.ToVector3() * (on[y / cell * w + x / cell].R > 128 ? 1 : .045f)) : Color.Black;
                }
            var t2 = new Texture2D(gd, pw, ph); t2.SetData(px);
            return t2;
        }
        int Wide(string s) => (int)font.MeasureString(s).X;
        // The blind: the number twice as large when both fit.
        int number = Wide(route.Number), to = Wide(route.Destination), size = number * 2 + to + 5 <= 95 ? 2 : 1, x0 = Math.Max(0, (95 - number * size - to - 5) / 2);
        Keep("dest", Lamps(95, 22, 10, new(255, 150, 30), (route.Number, x0, size == 2 ? 0 : 5, size), (route.Destination, x0 + number * size + 5, 5, 1)));
        // Inside: one row for each stop, below each other.
        const int RowW = 96, RowH = 16;
        Keep("led", Lamps(RowW, RowH * route.Stops.Count, 8, new(255, 140, 26), [.. route.Stops.Select((b, i) =>
        {
            string s = Wide("下一站 " + b.Name) <= RowW ? "下一站 " + b.Name : b.Name;
            return (s, Math.Max(0, (RowW - Wide(s)) / 2), i * RowH + 2, 1);
        })]));
    }
}
