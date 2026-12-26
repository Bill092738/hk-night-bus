using FontStashSharp;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using XV2 = Microsoft.Xna.Framework.Vector2;

namespace NightBus.Game;

/// <summary>Everything that names a route: stop flags, street plates, blinds, the display inside, and the signs of the terminus. Drawn when a route is loaded.</summary>
public static class RouteSigns
{
    private static readonly Color Ink = new(20, 20, 24), Cream = new(255, 240, 210);

    /// <param name="hand">The outline font of the painted signs.</param>
    /// <param name="dots">The pixel font of the lamp displays; size 16 puts it on whole dots.</param>
    /// <param name="depot">The buses at the terminus, with what the board says about each.</param>
    public static void Draw(GraphicsDevice gd, Assets a, Route route, FontSystem hand, FontSystem dots, IReadOnlyList<(Departure Bus, string About)> depot)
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
                int y0 = i * 128, yc = y0 + 64;
                // Pointed arrow ends (H2206D pattern) with black border, white ground, fictional house numbers.
                for (int dy = -58; dy <= 58; dy++)
                {
                    int inset = Math.Abs(dy);
                    Fill(4 + inset, yc + dy, 504 - 2 * inset, 1, new(16, 16, 16));
                }
                for (int dy = -52; dy <= 52; dy++)
                {
                    int inset = Math.Abs(dy) + 9;
                    Fill(4 + inset, yc + dy, 504 - 2 * inset, 1, new(240, 240, 236));
                }
                // Subtle dividing ticks between street name and arrow-end number ranges.
                Fill(104, y0 + 22, 2, 84, new(160, 160, 156));
                Fill(406, y0 + 22, 2, 84, new(160, 160, 156));
                int lo = 1 + i * 20;
                Text($"{lo}", 26, 76, yc - 20, 48, Ink); Text($"{lo + 17}", 26, 76, yc + 20, 48, Ink);
                Text($"{lo + 19}", 26, 436, yc - 20, 48, Ink); Text($"{lo + 39}", 26, 436, yc + 20, 48, Ink);
                Text(route.Junctions[i].English.ToUpperInvariant(), 38, 256, y0 + 38, 290, Ink); Text(route.Junctions[i].Name, 56, 256, y0 + 86, 290, Ink);
            }
        }));

        // The terminus: a lightbox at every bay, the name on the regulator's hut, and the board with a map.
        static Color Of(int lane) { var c = Terminus.Colours[lane]; return new(MathF.Sqrt(c.X), MathF.Sqrt(c.Y), MathF.Sqrt(c.Z)); }
        Color pale = new(240, 238, 228), night = new(12, 24, 44), amber = new(255, 206, 70), soft = new(150, 162, 180);
        (Departure Bus, string About)? At(int lane) => depot.Where(d => d.Bus.Lane == lane).Select(d => ((Departure, string)?)d).FirstOrDefault();
        Keep("bays", Sheet(512 * Terminus.Bays, 384, () =>
        {
            for (int i = 0; i < Terminus.Bays; i++)
            {
                float x = i * 512;
                Fill(x, 0, 512, 384, night); Fill(x, 0, 176, 384, Of(i));
                Text(Terminus.Letter(i).ToString(), 210, x + 88, 178, 160, pale); Text("月台 Bay", 30, x + 88, 330, 160, pale);
                if (At(i) is { } d) { Text(d.Bus.Number, 128, x + 344, 104, 300, amber); Text(d.Bus.Destination, 66, x + 344, 232, 310, pale); Text(d.Bus.English, 34, x + 344, 310, 310, pale); }
                else { Text("暫停服務", 62, x + 344, 160, 310, soft); Text("Not in Service", 36, x + 344, 240, 310, soft); }
            }
        }));
        Keep("kiosk", Sheet(512, 100, () => { Fill(0, 0, 512, 100, new(16, 78, 60)); Text("站長室", 62, 150, 50, 260, pale); Text("Regulator", 44, 386, 52, 230, pale); }));
        Keep("board", Sheet(1536, 870, () =>
        {
            void Left(string s, float size, float x, float y, float room, Color c) { var f = hand.GetFont(size); var m = f.MeasureString(s); float k = Math.Min(1, room / m.X); batch.DrawString(f, s, new XV2(x, y - m.Y / 2), c, 0, default, new XV2(k, 1)); }
            Fill(0, 0, 1536, 870, night); Fill(0, 0, 1536, 112, new(24, 62, 104));
            Left("海旁總站", 66, 30, 56, 330, pale); Left("Hoi Pong Terminus", 38, 330, 60, 420, pale); Left("今晚開出　Tonight", 40, 1090, 58, 420, amber);
            for (int i = 0; i < Terminus.Bays; i++)
            {
                // From A down: the order in which one comes to them.
                int lane = Terminus.Bays - 1 - i;
                float y = 136 + i * 146;
                Fill(24, y, 868, 132, i % 2 == 0 ? new(20, 36, 62) : new(16, 30, 52)); Fill(24, y, 112, 132, Of(lane)); Text(Terminus.Letter(lane).ToString(), 92, 80, y + 64, 90, pale);
                if (At(lane) is not { } d) { Left("暫停服務　Not in Service", 40, 170, y + 66, 700, soft); continue; }
                Left(d.Bus.Number, 78, 160, y + 64, 176, amber); Left(d.Bus.Destination, 50, 360, y + 42, 300, pale); Left(d.Bus.English, 28, 362, y + 96, 300, soft); Left(d.About, 38, 672, y + 66, 208, pale);
            }
            // The map, harbour on the right, drawn from the same numbers as the ground.
            // Wider than it is, or the lanes would be too thin to read.
            const float KX = 10, KY = 4.6f;
            float MX(float x) => 948 + (x + 31) * KX; float MY(float s) => 138 + (105 - s) * KY;
            void Area(float x, float s0, float x1, float s1, Color c) => Fill(MX(x), MY(s1), (x1 - x) * KX + 1, (s1 - s0) * KY + 1, c);
            Color ground = new(42, 52, 68), kerb = new(112, 120, 130);
            Area(-31, -42, 9, 105, ground); Area(9, -42, 13, 97, kerb); Area(13, -42, 22, 97, new(20, 62, 92)); Area(Terminus.EntryX - 3.6f, -50, Terminus.EntryX + 3.6f, -42, ground);
            for (float s = Terminus.To(Terminus.Bays - 1); s < Terminus.Front; s++) Area(-31, s, Terminus.Forecourt(s), s + 1, kerb);
            for (int i = 0; i < Terminus.Bays; i++)
            {
                Area(Terminus.Rear(i), Terminus.From(i), Terminus.Kerb(i), Terminus.To(i), kerb); Area(Terminus.Kerb(i) - .9f, Terminus.From(i), Terminus.Kerb(i), Terminus.To(i), Of(i));
                float x = Terminus.X(i), s = Terminus.Stop(i);
                Area(x - 1.3f, s - 6, x + 1.3f, s + 6, At(i) != null ? pale : ground);
                for (float z = 0; z < 5; z += 1.4f) Area(Terminus.Kerb(i) + .4f + z * .6f, Terminus.Crossing(i) - 1.5f, Terminus.Kerb(i) + .8f + z * .6f, Terminus.Crossing(i) + 1.5f, pale);
                Text(Terminus.Letter(i).ToString(), 40, MX(x), MY(s - 13), 40, amber);
            }
            var here = Terminus.Board;
            Fill(MX(here.X) - 4, MY(here.Y) - 11, 22, 22, new(230, 40, 30)); Fill(1180, 821, 22, 22, new(230, 40, 30)); Left("你在這裡 You are here", 28, 1214, 832, 280, pale);
            Text("的士 Taxi", 28, MX(-21), MY(99.8f), 170, amber); Text("出口 Out", 28, MX(1), MY(99.8f), 140, amber); Text("入口 In", 24, MX(Terminus.EntryX), MY(-46), 72, amber); Text("渡輪", 34, MX(17.5f), MY(40), 84, pale); Text("Ferry", 26, MX(17.5f), MY(31), 84, pale);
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
            // Smaller pictures for far away, or the eye falls between the lamps and letters come and go. Averaged as light, not as colour.
            var t2 = new Texture2D(gd, pw, ph, true, SurfaceFormat.Color);
            var light = Array.ConvertAll(px, c => { var v = c.ToVector3(); return v * v; });
            for (int level = 0; ; level++)
            {
                t2.SetData(level, null, Array.ConvertAll(light, v => new Color(MathF.Sqrt(v.X), MathF.Sqrt(v.Y), MathF.Sqrt(v.Z))), 0, light.Length);
                if (level == t2.LevelCount - 1) return t2;
                int w2 = Math.Max(1, pw / 2), h2 = Math.Max(1, ph / 2);
                var half = new Microsoft.Xna.Framework.Vector3[w2 * h2];
                for (int i = 0; i < half.Length; i++)
                {
                    int x = i % w2 * 2, y = i / w2 * 2, x1 = Math.Min(x + 1, pw - 1), y1 = Math.Min(y + 1, ph - 1);
                    half[i] = (light[y * pw + x] + light[y * pw + x1] + light[y1 * pw + x] + light[y1 * pw + x1]) / 4;
                }
                (light, pw, ph) = (half, w2, h2);
            }
        }
        int Wide(string s) => (int)font.MeasureString(s).X;
        void Blind(string name, string line, string destination)
        {
            // The number twice as large when both fit.
            int number = Wide(line), to = Wide(destination), size = number * 2 + to + 5 <= 95 ? 2 : 1, x0 = Math.Max(0, (95 - number * size - to - 5) / 2);
            Keep(name, Lamps(95, 22, 10, new(255, 150, 30), (line, x0, size == 2 ? 0 : 5, size), (destination, x0 + number * size + 5, 5, 1)));
        }
        Blind("dest", route.Number, route.Destination);
        Blind("dest_none", "", "不載客");
        foreach (var (bus, _) in depot) Blind($"dest_{bus.Lane}", bus.Number, bus.Destination);
        // Inside: one row for each stop, below each other.
        const int RowW = 96, RowH = 16;
        Keep("led", Lamps(RowW, RowH * route.Stops.Count, 8, new(255, 140, 26), [.. route.Stops.Select((b, i) =>
        {
            string s = Wide("下一站 " + b.Name) <= RowW ? "下一站 " + b.Name : b.Name;
            return (s, Math.Max(0, (RowW - Wide(s)) / 2), i * RowH + 2, 1);
        })]));
    }
}
