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

    /// <summary>Signs of the expressway share one sheet.</summary>
    public const int PanelColumns = 4, PanelRows = 4, PanelWide = 512, PanelHigh = 307;
    public static List<(PanelKind Kind, string Name, string English, string Tag)> PanelCells(StreetLayout l) => [.. l.Panels.Where(p => p.Kind != PanelKind.Back).Select(p => p.Face).Distinct().Take(PanelColumns * PanelRows)];

    /// <summary>White on green, English above Chinese, as the Transport Department has it for expressways; on blue for trunk roads.</summary>
    private static void Overhead(StreetLayout l, Action<float, float, float, float, Color> fill, Action<string, float, float, float, float, Color> text)
    {
        Color green = l.Route.Highway is { Level: true } ? new(14, 62, 140) : new(0, 92, 62), white = new(238, 240, 236), black = new(14, 14, 14), yellow = new(246, 196, 30);
        int i = 0;
        foreach (var (kind, name, english, tag) in PanelCells(l))
        {
            float x = i % PanelColumns * PanelWide, y = i / PanelColumns * PanelHigh; i++;
            // An arrow of rows: dx is how far it leans for every row it goes up.
            void Arrow(float cx, float top, float high, bool down)
            {
                fill(cx - 9, y + top + (down ? 0 : high * .4f), 18, high * .6f, white);
                for (int r = 0; r < high * .5f; r++) { float half = down ? high * .5f - r : r; fill(cx - half, y + top + (down ? high * .5f + r : r), 2 * half, 1, white); }
            }
            void Slant(float cx, float cy)      // up and to the left: off the road here
            {
                for (int r = 0; r < 74; r++) fill(cx - 34 + r, y + cy - 34 + r, 20, 1, white);
                for (int r = 0; r < 52; r++) fill(cx - 44, y + cy - 44 + r, 52 - r, 1, white);
            }
            if (kind is PanelKind.Count1 or PanelKind.Count2 or PanelKind.Count3)
            {
                // Narrow signs use the middle of their cell: white bars rising to the right, one for each hundred metres.
                float wide = PanelHigh * .8f / 1.3f, x0 = x + (PanelWide - wide) / 2;
                int bars = kind == PanelKind.Count3 ? 3 : kind == PanelKind.Count2 ? 2 : 1;
                fill(x0, y, wide, PanelHigh, white); fill(x0 + 8, y + 8, wide - 16, PanelHigh - 16, green);
                for (int b = 0; b < bars; b++) for (int c = 0; c < (int)wide - 60; c++) fill(x0 + 30 + c, y + 188 + b * 70 - (bars - 1) * 35 - c * .55f, 1, 30, white);
                continue;
            }
            if (kind is PanelKind.Start or PanelKind.End)
            {
                float wide = PanelHigh * 1.3f / 1.7f, x0 = x + (PanelWide - wide) / 2, mid = x + PanelWide / 2f;
                fill(x0, y, wide, PanelHigh, white); fill(x0 + 7, y + 7, wide - 14, PanelHigh - 14, green);
                // Two carriageways running away under a bridge.
                foreach (int side in (int[])[-1, 1]) for (int r = 0; r < 120; r++) { float half = 8 + r * .19f, c = mid + side * (12 + r * .30f); fill(c - half, y + 34 + r, 2 * half, 1, white); }
                fill(mid - 74, y + 66, 148, 18, green); fill(mid - 74, y + 70, 148, 10, white);
                if (kind == PanelKind.End) for (int r = 0; r < 150; r++) fill(mid + 76 - r, y + 22 + r * .95f, 16, 2, new(196, 24, 24));
                if (kind == PanelKind.Start)
                {
                    text(english, 24, mid, y + 184, wide - 34, white); text(name, 36, mid, y + 214, wide - 34, white);
                    fill(mid - 34, y + 240, 68, 50, black); fill(mid - 31, y + 243, 62, 44, yellow); text(tag, 40, mid, y + 265, 56, black);
                }
                else { text("End", 28, mid, y + 200, wide - 40, white); text("終止", 50, mid, y + 246, wide - 40, white); }
                continue;
            }
            if (kind == PanelKind.Open)
            {
                // A green arrow of light: this lane is open.
                fill(x, y, PanelWide, PanelHigh, black);
                float mid = x + PanelWide / 2f; Color lit = new(60, 255, 120);
                fill(mid - 20, y + 50, 40, 110, lit); for (int r = 0; r < 96; r++) fill(mid - 96 + r, y + 160 + r, 2 * (96 - r), 1, lit);
                continue;
            }
            if (kind == PanelKind.Tunnel)
            {
                // Letters on the wall over the mouth: four times as wide as high, so they use a band of their cell.
                fill(x, y, PanelWide, PanelHigh, new(94, 88, 70));
                text(name, 104, x + PanelWide / 2f, y + 112, 470, white); text(english.ToUpperInvariant(), 44, x + PanelWide / 2f, y + 222, 470, white);
                continue;
            }
            fill(x, y, PanelWide, PanelHigh, white); fill(x + 8, y + 8, PanelWide - 16, PanelHigh - 16, green);
            float cxm = x + PanelWide / 2f;
            switch (kind)
            {
                case PanelKind.Ahead:
                    bool shield = tag != "";
                    text(english, 50, cxm + (shield ? 44 : 0), y + 52, shield ? 370 : 450, white); text(name, 92, cxm + (shield ? 44 : 0), y + 128, shield ? 370 : 450, white);
                    if (shield) { fill(x + 24, y + 48, 76, 88, black); fill(x + 28, y + 52, 68, 80, yellow); text(tag, 56, x + 62, y + 92, 60, black); }
                    Arrow(cxm, 196, 84, true);
                    break;
                case PanelKind.Exit:
                    fill(x + 24, y + 24, 178, 66, white); fill(x + 28, y + 28, 170, 58, black); text("出口 " + tag, 46, x + 113, y + 57, 160, white);
                    text(english, 46, cxm, y + 124, 450, white); text(name, 88, cxm - 30, y + 204, 370, white);
                    Slant(x + 446, 214);
                    break;
                case PanelKind.Interchange:
                    text(english, 40, cxm, y + 48, 460, white); text(name, 76, cxm, y + 118, 460, white);
                    // A bus from the side.
                    fill(x + 36, y + 184, 150, 78, white); for (int w = 0; w < 4; w++) { fill(x + 46 + w * 34, y + 192, 27, 20, green); fill(x + 46 + w * 34, y + 220, 27, 18, green); }
                    foreach (float w in (float[])[66, 150]) for (int r = -13; r <= 13; r++) { float half = MathF.Sqrt(13 * 13 - r * r); fill(x + w - half, y + 262 + r, 2 * half, 1, r * r + 0 < 200 ? white : green); }
                    if (tag == "exit") Slant(x + 400, 232); else text(tag, 74, x + 350, y + 228, 250, white);
                    break;
            }
        }
    }

    /// <param name="hand">The outline font of the painted signs.</param>
    /// <param name="dots">The pixel font of the lamp displays; size 16 puts it on whole dots.</param>
    /// <param name="depot">The buses at the terminus, with what the board says about each.</param>
    public static void Draw(GraphicsDevice gd, Assets a, StreetLayout layout, FontSystem hand, FontSystem dots, IReadOnlyList<(Departure Bus, string About)> depot)
    {
        var route = layout.Route;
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
        // Dust and runs of rain over a sign that hangs outside.
        void Wear(float x, float y, float w, float h, float much = 1) => batch.Draw(a.Textures["sign_wear"], new Rectangle((int)x, (int)y, (int)w, (int)h), new Color(1f, 1f, 1f, 1f) * much);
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
                Wear(x + 4, 4, 248, 504, .8f);
            }
        }));
        (string Name, string English)[] plates = [.. route.Junctions.Select(j => (j.Name, j.English)), .. StreetLayout.LaneNames];
        Keep("plates", Sheet(512, 128 * plates.Length, () =>
        {
            for (int i = 0; i < plates.Length; i++)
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
                Text(plates[i].English.ToUpperInvariant(), 38, 256, y0 + 38, 290, Ink); Text(plates[i].Name, 56, 256, y0 + 86, 290, Ink);
            }
        }));

        if (layout.Panels.Count > 0) Keep("panels", Sheet(PanelColumns * PanelWide, PanelRows * PanelHigh, () => Overhead(layout, Fill, Text)));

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
                Wear(x, 0, 512, 384);
            }
        }));
        Keep("kiosk", Sheet(512, 100, () => { Fill(0, 0, 512, 100, new(16, 78, 60)); Text("站長室", 62, 150, 50, 260, pale); Text("查詢 Enquiries", 40, 376, 52, 250, pale); Wear(0, 0, 512, 100); }));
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
            foreach (var p in StreetLayout.Passages.Where(p => p.X1 == StreetLayout.TerminusLeft)) Area(-35, p.Y0, -31, p.Y1, kerb);
            // The block behind the platforms: pavement, then its houses, cut into slices for the slanting side.
            for (float x = -15.7f; x < 4.9f; x += .5f) Area(x, -36.7f, x + .5f, Math.Min(9.5f, -16.4f + (x + 15.7f) * 4 / 3), kerb);
            for (float x = Terminus.BlockAt.X; x < Terminus.BlockWalls[2].X; x += .5f) Area(x, Terminus.BlockAt.Y, x + .5f, Terminus.BlockWalls[1].Y + (x - Terminus.BlockAt.X) * 4 / 3, new(74, 70, 72));
            foreach (var p in StreetLayout.Passages.Where(p => p.X0 >= Terminus.BlockAt.X && p.Y1 < 0)) Area(p.X0, p.Y0, p.X1, p.Y1, kerb);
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
            Wear(0, 0, 1536, 870, .7f);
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
